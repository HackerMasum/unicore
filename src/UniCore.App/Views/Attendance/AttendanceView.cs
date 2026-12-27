using System.Globalization;
using UniCore.App.Models.Attendance;
using UniCore.App.Services.Attendance;

namespace UniCore.App.Views.Attendance;

public sealed class AttendanceView : ContentView
{
    private readonly AttendanceApi _api;
    private static readonly string[] Statuses = ["Present", "Absent", "Late", "Excused"];
    private List<AttendanceCourseOption> _options = [];
    private List<AttendanceSessionSummary> _sessions = [];
    private bool _busy;
    private bool _detail;
    private string _search = "";
    private int _page;
    private Label _message = new();
    private Label _pager = new();
    private VerticalStackLayout _rows = new();
    private Button _previous = new();
    private Button _next = new();
    private const int PageSize = 20;

    public AttendanceView(AttendanceApi api)
    {
        _api = api;
        RenderHistory();
    }

    public async Task RefreshAsync()
    {
        if (_detail || _busy) return;
        await RunAsync(async () =>
        {
            _options = await _api.GetOptionsAsync();
            _sessions = await _api.GetSessionsAsync();
            RenderHistory();
        });
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        IsEnabled = false;
        try { await action(); }
        catch (Exception ex) { _message.Text = ex.Message; _message.IsVisible = true; }
        finally { _busy = false; IsEnabled = true; }
    }

    private void RenderHistory(string? notice = null)
    {
        _detail = false;
        var root = GridWithRows(GridLength.Auto, GridLength.Auto, GridLength.Star, GridLength.Auto);
        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        for (int i = 0; i < 3; i++) top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var stats = new HorizontalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center };
        stats.Children.Add(Stat("Sessions", _sessions.Count));
        stats.Children.Add(Stat("Present", _sessions.Sum(x => x.Present)));
        stats.Children.Add(Stat("Absent", _sessions.Sum(x => x.Absent)));
        stats.Children.Add(Stat("Late", _sessions.Sum(x => x.Late)));
        stats.Children.Add(Stat("Excused", _sessions.Sum(x => x.Excused)));
        top.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = stats }, 0, 0);
        top.Add(CompactButton("Refresh", RefreshAsync), 1, 0);
        top.Add(CompactButton("Reports", () => { RenderReports(); return Task.CompletedTask; }), 2, 0);
        top.Add(CompactButton("+ Take attendance", () => { RenderSetup(); return Task.CompletedTask; }, true), 3, 0);
        root.Add(top, 0, 0);

        var search = new Entry { Text = _search, Placeholder = "Search course, teacher, or class date (yyyy-MM-dd)…", HeightRequest = 40, MinimumHeightRequest = 0, FontSize = 13 };
        search.SetAppThemeColor(Entry.PlaceholderColorProperty, Color.FromArgb("#64748B"), Color.FromArgb("#94A3B8"));
        search.TextChanged += (_, e) => { _search = e.NewTextValue ?? ""; _page = 0; RenderHistoryRows(); };
        root.Add(Card(search, 5), 0, 1);

        var table = GridWithRows(GridLength.Auto, GridLength.Star);
        table.RowSpacing = 0;
        var header = HistoryRow();
        SetHeader(header);
        var columns = new[] { "Class date", "Course", "Teacher", "Period", "P / A / L / E", "Action" };
        for (var i = 0; i < columns.Length; i++) header.Add(Line(columns[i], 11, true, true), i, 0);
        table.Add(header, 0, 0);
        _rows = new VerticalStackLayout { Spacing = 0 };
        table.Add(new ScrollView { Content = _rows }, 0, 1);
        root.Add(Card(table, 0), 0, 2);

        var footer = GridWithRows(GridLength.Auto, GridLength.Auto);
        footer.RowSpacing = 3; footer.ColumnSpacing = 6;
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _pager = Text("", 12, muted: true);
        footer.Add(_pager, 0, 0);
        _previous = CompactButton("Previous", () => { _page--; RenderHistoryRows(); return Task.CompletedTask; });
        _next = CompactButton("Next", () => { _page++; RenderHistoryRows(); return Task.CompletedTask; });
        footer.Add(_previous, 1, 0); footer.Add(_next, 2, 0);
        _message = ErrorLabel();
        _message.Text = notice ?? ""; _message.IsVisible = notice is not null;
        Grid.SetColumnSpan(_message, 3); footer.Add(_message, 0, 1);
        root.Add(footer, 0, 3);
        Content = root;
        RenderHistoryRows();
    }

    private void RenderHistoryRows()
    {
        var q = _search.Trim();
        var rows = _sessions.Where(x => q.Length == 0 || x.CourseCode.Contains(q, StringComparison.OrdinalIgnoreCase)
            || x.CourseName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.TeacherName.Contains(q, StringComparison.OrdinalIgnoreCase)
            || x.ClassDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture).Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.ClassDate).ThenByDescending(x => x.Period).ToList();
        _page = Math.Clamp(_page, 0, Math.Max(0, (rows.Count - 1) / PageSize));
        _rows.Children.Clear();
        foreach (var session in rows.Skip(_page * PageSize).Take(PageSize))
        {
            var line = HistoryRow();
            line.Add(Line(session.ClassDate.ToString("yyyy-MM-dd"), 12), 0, 0);
            var course = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
            course.Children.Add(Line(session.CourseCode, 12, true));
            course.Children.Add(Line(session.CourseName, 11, muted: true));
            line.Add(course, 1, 0);
            line.Add(Line(session.TeacherName, 12), 2, 0);
            line.Add(Line(session.Period.ToString(), 12), 3, 0);
            line.Add(Line($"{session.Present} / {session.Absent} / {session.Late} / {session.Excused}", 12, true), 4, 0);
            line.Add(CompactButton("View / edit", () => RunAsync(async () =>
            {
                var record = await _api.GetAsync(session.Id);
                RenderRegister(record, null, null, record.Session.ClassDate, record.Session.Period);
            })), 5, 0);
            _rows.Children.Add(line); _rows.Children.Add(Divider());
        }
        if (rows.Count == 0) _rows.Children.Add(Empty(_sessions.Count == 0 ? "No attendance sessions yet. Take attendance to begin." : "No sessions match your search."));
        _pager.Text = rows.Count == 0 ? "0 sessions" : $"Showing {_page * PageSize + 1}–{Math.Min((_page + 1) * PageSize, rows.Count)} of {rows.Count}";
        _previous.IsEnabled = _page > 0; _next.IsEnabled = (_page + 1) * PageSize < rows.Count;
    }

    private void RenderSetup()
    {
        _detail = true;
        var root = GridWithRows(GridLength.Auto, GridLength.Star, GridLength.Auto);
        root.Add(Text("New attendance session", 20, true), 0, 0);
        var fields = new VerticalStackLayout { Spacing = 12 };
        var department = Choice("Select department"); var program = Choice("Select program");
        var semester = Choice("Select semester"); var course = Choice("Select course");
        var teacher = Choice("Select assigned teacher");
        var departments = _options.GroupBy(x => x.DepartmentId).Select(x => x.First()).OrderBy(x => x.Department).ToList();
        List<AttendanceCourseOption> programs = [], semesters = [], courses = [];
        IReadOnlyList<AttendanceTeacherOption> teachers = [];
        department.ItemsSource = departments.Select(x => x.Department).ToList();
        department.SelectedIndexChanged += (_, _) =>
        {
            programs = department.SelectedIndex >= 0
                ? _options.Where(x => x.DepartmentId == departments[department.SelectedIndex].DepartmentId)
                    .GroupBy(x => x.ProgramId).Select(x => x.First()).OrderBy(x => x.Program).ToList() : [];
            Reset(program, programs.Select(x => x.Program));
            semesters = []; Reset(semester, []); courses = []; Reset(course, []); teachers = []; Reset(teacher, []);
        };
        program.SelectedIndexChanged += (_, _) =>
        {
            semesters = program.SelectedIndex >= 0
                ? _options.Where(x => x.ProgramId == programs[program.SelectedIndex].ProgramId)
                    .GroupBy(x => x.SemesterId).Select(x => x.First()).OrderBy(x => x.SemesterNumber).ToList() : [];
            Reset(semester, semesters.Select(x => $"Semester {x.SemesterNumber}"));
            courses = []; Reset(course, []); teachers = []; Reset(teacher, []);
        };
        semester.SelectedIndexChanged += (_, _) =>
        {
            courses = semester.SelectedIndex >= 0
                ? _options.Where(x => x.SemesterId == semesters[semester.SelectedIndex].SemesterId).OrderBy(x => x.Code).ToList() : [];
            Reset(course, courses.Select(x => $"{x.Code} · {x.Name}"));
            teachers = []; Reset(teacher, []);
        };
        course.SelectedIndexChanged += (_, _) =>
        {
            teachers = course.SelectedIndex >= 0 ? courses[course.SelectedIndex].Teachers : [];
            Reset(teacher, teachers.Select(x => $"{x.Name} · {x.EmployeeNumber}"));
            if (teachers.Count == 1) teacher.SelectedIndex = 0;
        };
        var date = new DatePicker { Date = DateTime.Today, MinimumDate = new DateTime(2000, 1, 1), MaximumDate = DateTime.Today };
        var period = Choice("Select period");
        period.ItemsSource = Enumerable.Range(1, 12).Select(x => $"Period {x}").ToList(); period.SelectedIndex = 0;
        fields.Children.Add(Pair(Field("Department", department), Field("Program", program)));
        fields.Children.Add(Pair(Field("Semester", semester), Field("Course", course)));
        fields.Children.Add(Field("Assigned active teacher", teacher));
        fields.Children.Add(Pair(Field("Class date", date), Field("Class period", period)));
        fields.Children.Add(Text("One register per course, date and period. The preview includes eligible active students for the full program and semester.", 12, muted: true));
        root.Add(new ScrollView { Content = Card(fields, 14) }, 0, 1);
        _message = ErrorLabel();
        var footer = new VerticalStackLayout { Spacing = 4 };
        footer.Children.Add(_message);
        var actions = new HorizontalStackLayout { Spacing = 8, HorizontalOptions = LayoutOptions.End };
        actions.Children.Add(CompactButton("Back", () => { RenderHistory(); return Task.CompletedTask; }));
        actions.Children.Add(CompactButton("Load class roster", () => RunAsync(async () =>
        {
            if (course.SelectedIndex < 0 || teacher.SelectedIndex < 0 || period.SelectedIndex < 0 || date.Date is not DateTime selectedDate)
                throw new ArgumentException("Select course, assigned teacher, date and period.");
            var selected = courses[course.SelectedIndex]; var instructor = teachers[teacher.SelectedIndex];
            var roster = await _api.GetRosterAsync(selected.Id);
            if (roster.Students.Count == 0) throw new ArgumentException("No matching active students. Check their department, program and semester in Student Management.");
            RenderRegister(null, selected, instructor, DateOnly.FromDateTime(selectedDate), period.SelectedIndex + 1, roster);
        }), true));
        footer.Children.Add(actions); root.Add(footer, 0, 2);
        Content = root;
    }

    private sealed record EditRow(Guid Id, string Number, string Name, string Detail, string? Initial);

    private void RenderRegister(AttendanceSessionDetail? saved, AttendanceCourseOption? course, AttendanceTeacherOption? teacher,
        DateOnly date, int period, AttendanceRoster? roster = null)
    {
        _detail = true;
        var rows = saved is not null
            ? saved.Marks.Select(x => new EditRow(x.StudentId, x.StudentNumber, x.FullName, "", x.Status)).ToList()
            : roster!.Students.Select(x => new EditRow(x.Id, x.StudentNumber, x.FullName,
                string.Join(" · ", new[] { x.Batch, x.Section, x.LegacyProgramLabel ? "Legacy program label" : null }.Where(s => !string.IsNullOrWhiteSpace(s))), null)).ToList();
        var root = GridWithRows(GridLength.Auto, GridLength.Auto, GridLength.Star, GridLength.Auto);
        var courseLabel = saved is not null ? saved.Session.CourseCode + " · " + saved.Session.CourseName : course!.Code + " · " + course.Name;
        var teacherLabel = saved?.Session.TeacherName ?? teacher!.Name;
        var heading = new VerticalStackLayout { Spacing = 3 };
        heading.Children.Add(Text(courseLabel, 19, true));
        heading.Children.Add(Text($"{teacherLabel} · {date:yyyy-MM-dd} · Period {period}", 12, muted: true));
        if (roster is not null && (roster.LegacyProgramCount > 0 || roster.ExcludedProgramCount > 0))
            heading.Children.Add(Text($"Roster notice: {roster.LegacyProgramCount} legacy program labels included (single-program department); {roster.ExcludedProgramCount} mismatched labels excluded. Review before saving.", 12, muted: true));
        root.Add(heading, 0, 0);
        var choices = new Dictionary<Guid, Picker>();
        // Index zero is the unmarked option. Never send it to the API.
        var markOptions = new[] { "Not marked" }.Concat(Statuses).ToList();
        var count = Text("", 12, true);
        void Count() => count.Text = $"{choices.Values.Count(x => x.SelectedIndex > 0)} / {rows.Count} marked";
        var bulk = new Grid { ColumnSpacing = 6 };
        bulk.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        bulk.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bulk.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bulk.Add(count, 0, 0);
        bulk.Add(CompactButton("All present", () => { foreach (var p in choices.Values) p.SelectedIndex = markOptions.IndexOf("Present"); Count(); return Task.CompletedTask; }), 1, 0);
        bulk.Add(CompactButton("All absent", () => { foreach (var p in choices.Values) p.SelectedIndex = markOptions.IndexOf("Absent"); Count(); return Task.CompletedTask; }), 2, 0);
        root.Add(bulk, 0, 1);

        Grid Row()
        {
            var g = new Grid { Padding = new Thickness(9, 4), ColumnSpacing = 8, MinimumHeightRequest = 40 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(115) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            return g;
        }
        var table = GridWithRows(GridLength.Auto, GridLength.Star); table.RowSpacing = 0;
        var header = Row(); SetHeader(header);
        header.Add(Line("Student ID", 11, true, true), 0, 0);
        header.Add(Line("Student", 11, true, true), 1, 0);
        header.Add(Line("Attendance status", 11, true, true), 2, 0);
        table.Add(header, 0, 0);
        var list = new VerticalStackLayout { Spacing = 0 };
        foreach (var item in rows)
        {
            var line = Row();
            line.Add(Line(item.Number, 12, true), 0, 0);
            var name = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
            name.Children.Add(Line(item.Name, 13, true));
            if (item.Detail.Length > 0) name.Children.Add(Line(item.Detail, 11, muted: true));
            line.Add(name, 1, 0);
            var choice = new Picker
            {
                ItemsSource = markOptions,
                FontSize = 13,
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.Fill
            };
            SemanticProperties.SetDescription(choice, $"Attendance for {item.Name}, {item.Number}");
            choice.SelectedIndex = item.Initial is null ? 0 : Math.Max(0, markOptions.IndexOf(item.Initial));
            choice.MinimumHeightRequest = 36;
            choices.Add(item.Id, choice); choice.SelectedIndexChanged += (_, _) => Count();
            line.Add(choice, 2, 0);
            list.Children.Add(line); list.Children.Add(Divider());
        }
        table.Add(new ScrollView { Content = list }, 0, 1);
        root.Add(Card(table, 0), 0, 2); Count();
        var notes = new Entry { Text = saved?.Session.Notes ?? "", Placeholder = "Class notes (optional)", MaxLength = 500, FontSize = 13 };
        _message = ErrorLabel();
        var footer = new VerticalStackLayout { Spacing = 4 };
        footer.Children.Add(notes); footer.Children.Add(_message);
        var actions = new HorizontalStackLayout { Spacing = 7, HorizontalOptions = LayoutOptions.End };
        actions.Children.Add(CompactButton("Cancel", async () =>
        {
            if (FindPage() is Page page && !await page.DisplayAlertAsync("Discard changes?", "Unsaved attendance marks will be lost.", "Discard", "Keep editing")) return;
            RenderHistory();
        }));
        actions.Children.Add(CompactButton(saved is null ? "Save attendance" : "Save corrections", () => RunAsync(async () =>
        {
            if (choices.Values.Any(x => x.SelectedIndex <= 0)) throw new ArgumentException("Mark every student before saving.");
            var marks = rows.Select(x => new AttendanceMarkRequest(x.Id, markOptions[choices[x.Id].SelectedIndex])).ToArray();
            if (saved is null)
                await _api.CreateAsync(new(course!.Id, teacher!.Id, date, period, notes.Text, marks));
            else
                await _api.UpdateAsync(saved.Session.Id, new(saved.Session.Revision, notes.Text, marks));
            // Saving already succeeded; refresh separately so refresh failure is not mistaken for a failed write.
            RenderHistory("Attendance saved. Refreshing history…");
            try { _sessions = await _api.GetSessionsAsync(); RenderHistory("Attendance saved successfully."); }
            catch (Exception ex) { _message.Text = "Attendance saved. Refresh history manually: " + ex.Message; }
        }), true));
        footer.Children.Add(actions); root.Add(footer, 0, 3); Content = root;
    }

    private sealed record ReportCourse(Guid Id, string Label);
    private void RenderReports()
    {
        _detail = true;
        var root = GridWithRows(GridLength.Auto, GridLength.Auto, GridLength.Star, GridLength.Auto);
        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.Add(Text("Attendance reports", 20, true), 0, 0);
        top.Add(CompactButton("Back to sessions", () => { RenderHistory(); return Task.CompletedTask; }), 1, 0);
        root.Add(top, 0, 0);
        // Include historical courses even if they have subsequently been archived.
        var reportCourses = _options.Select(x => new ReportCourse(x.Id, x.Code + " · " + x.Name))
            .Concat(_sessions.Select(x => new ReportCourse(x.CourseId, x.CourseCode + " · " + x.CourseName)))
            .DistinctBy(x => x.Id).OrderBy(x => x.Label).ToList();
        var choose = Choice("Select a course"); choose.ItemsSource = reportCourses.Select(x => x.Label).ToList();
        var tools = new Grid { ColumnSpacing = 8 };
        tools.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        tools.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        tools.Add(choose, 0, 0);
        var table = GridWithRows(GridLength.Auto, GridLength.Star); table.RowSpacing = 0;
        var header = ReportRow(); SetHeader(header);
        string[] labels = ["Student ID", "Name", "P", "A", "L", "E", "Attendance"];
        for (var i = 0; i < labels.Length; i++) header.Add(Line(labels[i], 11, true, true), i, 0);
        table.Add(header, 0, 0);
        var list = new VerticalStackLayout { Spacing = 0 };
        list.Children.Add(Empty("Select a course and load its attendance report."));
        table.Add(new ScrollView { Content = list }, 0, 1);
        var total = Text("Late counts as attended; excused sessions are excluded from the percentage.", 12, muted: true);
        _message = ErrorLabel();
        tools.Add(CompactButton("Load report", () => RunAsync(async () =>
        {
            if (choose.SelectedIndex < 0) throw new ArgumentException("Select a course.");
            var id = reportCourses[choose.SelectedIndex].Id;
            var data = await _api.GetReportAsync(id);
            list.Children.Clear();
            foreach (var item in data)
            {
                var line = ReportRow();
                var values = new[] { item.StudentNumber, item.FullName, item.Present.ToString(), item.Absent.ToString(), item.Late.ToString(), item.Excused.ToString(), item.Percentage is decimal rate ? $"{rate:0.##}%" : "N/A" };
                for (var i = 0; i < values.Length; i++) line.Add(Line(values[i], 12, i == 6), i, 0);
                list.Children.Add(line); list.Children.Add(Divider());
            }
            if (data.Count == 0) list.Children.Add(Empty("No saved attendance for this course."));
            var p = data.Sum(x => x.Present); var a = data.Sum(x => x.Absent); var l = data.Sum(x => x.Late); var e = data.Sum(x => x.Excused);
            var percentage = p + a + l == 0 ? "N/A" : $"{100m * (p + l) / (p + a + l):0.##}%";
            total.Text = $"{data.Count} students · P {p} · A {a} · L {l} · E {e} · Course attendance {percentage}. Excused excluded.";
            _message.Text = "";
        }), true), 1, 0);
        root.Add(Card(tools, 6), 0, 1); root.Add(Card(table, 0), 0, 2);
        root.Add(new VerticalStackLayout { Spacing = 3, Children = { total, _message } }, 0, 3);
        Content = root;
    }

    private static Picker Choice(string title) => new() { Title = title, FontSize = 13 };
    private static void Reset(Picker picker, IEnumerable<string> items)
    {
        picker.SelectedIndex = -1;
        picker.ItemsSource = items.ToList();
    }
    private static Label Empty(string message)
    {
        var label = Text(message, 13, muted: true); label.Margin = new Thickness(12, 14); return label;
    }
    private static Grid HistoryRow()
    {
        var g = new Grid { ColumnSpacing = 7, Padding = new Thickness(8, 3), MinimumHeightRequest = 44 };
        foreach (var width in new[] { new GridLength(92), GridLength.Star, new GridLength(125), new GridLength(48), new GridLength(95), new GridLength(90) })
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        return g;
    }
    private static Grid ReportRow()
    {
        var g = new Grid { ColumnSpacing = 6, Padding = new Thickness(8, 4), MinimumHeightRequest = 36 };
        foreach (var width in new[] { new GridLength(110), GridLength.Star, new GridLength(34), new GridLength(34), new GridLength(34), new GridLength(34), new GridLength(94) })
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        return g;
    }

    private Page? FindPage()
    {
        Element? element = this;
        while (element is not null)
        {
            if (element is Page page) return page;
            element = element.Parent;
        }
        return null;
    }


    private static Grid Pair(View left, View right)
    {
        var g = new Grid { ColumnSpacing = 14 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        g.Add(left, 0, 0);
        g.Add(right, 1, 0);
        return g;
    }

    private static Grid GridWithRows(params GridLength[] heights)
    {
        var grid = new Grid { RowSpacing = 8 };
        foreach (var height in heights) grid.RowDefinitions.Add(new RowDefinition { Height = height });
        return grid;
    }


    private static View Stat(string label, int number)
    {
        var content = new HorizontalStackLayout { Spacing = 5, Children = { Text(label, 12, muted: true), Text(number.ToString("N0"), 15, true) } };
        return Card(content, 8);
    }


    private static Label Line(string value, double size, bool bold = false, bool muted = false)
    {
        var line = Text(value, size, bold, muted);
        line.MaxLines = 1;
        line.LineBreakMode = LineBreakMode.TailTruncation;
        return line;
    }

    private static BoxView Divider()
    {
        var divider = new BoxView { HeightRequest = 1 };
        divider.SetAppThemeColor(BoxView.ColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
        return divider;
    }
    private static void SetHeader(Grid header)
        => header.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb("#F1F5F9"), Color.FromArgb("#1E293B"));
    private static Label ErrorLabel()
    {
        var error = Text("", 13);
        error.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#B91C1C"), Color.FromArgb("#FCA5A5"));
        return error;
    }

    private static Button CompactButton(string label, Func<Task> action, bool primary = false)
    {
        var button = ButtonFor(label, action, primary);
        button.HeightRequest = 36;
        button.MinimumHeightRequest = 0;
        button.Padding = new Thickness(8, 3);
        button.FontSize = 12;
        return button;
    }

    private static Label Text(string content, double size, bool bold = false, bool muted = false)
    {
        var label = new Label { Text = content, FontSize = size, FontFamily = bold ? "OpenSansSemibold" : "OpenSansRegular",
            VerticalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.WordWrap };
        label.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb(muted ? "#64748B" : "#0F172A"),
            Color.FromArgb(muted ? "#94A3B8" : "#F8FAFC"));
        return label;
    }

    private static Border Card(View content, double padding)
    {
        var border = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) },
            Padding = new Thickness(padding), Content = content
        };
        border.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb("#FFFFFF"), Color.FromArgb("#0F172A"));
        border.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(Color.FromArgb("#E2E8F0")),
            new SolidColorBrush(Color.FromArgb("#334155")));
        return border;
    }

    private static VerticalStackLayout Field(string name, View input, string? hint = null)
    {
        var field = new VerticalStackLayout { Spacing = 5 };
        field.Children.Add(Text(name, 13, true));
        field.Children.Add(input);
        if (hint is not null) field.Children.Add(Text(hint, 12, muted: true));
        return field;
    }

    private static Button ButtonFor(string caption, Func<Task> action, bool primary = false)
    {
        var button = new Button { Text = caption, FontSize = 13, FontFamily = "OpenSansSemibold",
            Padding = new Thickness(13, 7), CornerRadius = 8, MinimumHeightRequest = 36 };
        if (primary)
        {
            button.BackgroundColor = Color.FromArgb("#2563EB");
            button.TextColor = Colors.White;
        }
        else
        {
            button.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
            button.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F8FAFC"));
        }
        button.Clicked += async (_, _) => await action();
        return button;
    }
}
