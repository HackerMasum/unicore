using UniCore.App.Services.Users;

namespace UniCore.App.Views.Students;

public sealed class StudentHomeView : ContentView
{
    private readonly UserAdministrationApi _api;
    private readonly VerticalStackLayout _body = new() { Spacing = 12, Padding = 6 };
    private readonly VerticalStackLayout _panel = new() { Spacing = 8 };
    private static Button RefreshButton() => new() { Text = "Refresh", CornerRadius = 8, TextColor = Colors.White,
        BackgroundColor = Color.FromArgb("#2563EB"), HorizontalOptions = LayoutOptions.End };
    private readonly string[] _sections = ["Profile", "Courses", "Attendance", "Results", "GPA", "Fees"];
    private readonly List<Button> _tabs = [];
    private StudentHomeData? _home;
    private StudentPublishedData? _published;
    private bool _busy;
    private int _section;

    public StudentHomeView(UserAdministrationApi api)
    {
        _api = api;
        Content = new ScrollView { Content = _body };
        Loaded += async (_, _) => await RefreshAsync();
    }

    private static Label Caption(string value, double size, bool bold = false)
    {
        var label = new Label { Text = value, FontSize = size, FontFamily = bold ? "OpenSansSemibold" : "OpenSansRegular",
            LineBreakMode = LineBreakMode.WordWrap, VerticalOptions = LayoutOptions.Center };
        label.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#E2E8F0"));
        return label;
    }

    private static Border Card(View content)
    {
        var box = new Border { Content = content, Padding = 14, StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 } };
        box.SetAppThemeColor(VisualElement.BackgroundColorProperty, Colors.White, Color.FromArgb("#1E293B"));
        box.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(Color.FromArgb("#E2E8F0")),
            new SolidColorBrush(Color.FromArgb("#334155")));
        return box;
    }

    private static string Show(string? s) => string.IsNullOrWhiteSpace(s) ? "Not recorded" : s;
    private static string Percent(StudentCounts c) => c.Percentage is decimal p ? $"{p:0.##}%" : "N/A";

    public async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        var refresh = RefreshButton();
        refresh.Clicked += async (_, _) => await RefreshAsync();
        refresh.IsEnabled = false;
        _home = null;
        _published = null;
        _body.Children.Clear();
        _panel.Children.Clear();
        _tabs.Clear();
        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.Add(Caption("Student dashboard", 21, true), 0, 0);
        top.Add(refresh, 1, 0);
        _body.Children.Add(top);
        var status = Caption("Loading academic records...", 14);
        _body.Children.Add(status);
        try
        {
            var data = await _api.StudentHomeAsync();
            _home = data;
            try
            {
                var results = await _api.StudentResultsAsync();
                if (results.StudentNumber == data.StudentNumber) _published = results;
            }
            catch (Exception) { _published = null; }
            _body.Children.Remove(status);
            var banner = new VerticalStackLayout { Spacing = 5 };
            banner.Children.Add(new Label { Text = $"{data.StudentNumber}     |     Semester {Show(data.Semester)}",
                FontSize = 13, TextColor = Color.FromArgb("#DBEAFE") });
            banner.Children.Add(new Label { Text = data.Name, FontSize = 23, TextColor = Colors.White, FontFamily = "OpenSansSemibold" });
            banner.Children.Add(new Label { Text = Show(data.Program), FontSize = 14, TextColor = Colors.White });
            _body.Children.Add(new Border { Padding = 18, StrokeThickness = 0, BackgroundColor = Color.FromArgb("#1E40AF"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 }, Content = banner });
            var strip = new Grid { ColumnSpacing = 7 };
            void Metric(int column, string title, string value)
            {
                strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
                strip.Add(Card(new VerticalStackLayout { Spacing = 5, Children = { Caption(title, 12), Caption(value, 19, true) }}), column, 0);
            }
            Metric(0, "Term credits", data.TermMatched ? $"{data.Courses.Sum(c => c.Credits):0.##}" : "N/A");
            Metric(1, "Attendance", Percent(data.Overall));
            Metric(2, "Results", _published?.Results.Count.ToString() ?? "N/A");
            _body.Children.Add(strip);
            var tabs = new HorizontalStackLayout { Spacing = 6 };
            foreach (var title in _sections)
            {
                var index = _tabs.Count;
                var tab = new Button { Text = title, FontSize = 13, CornerRadius = 8, Padding = new Thickness(12, 6) };
                tab.Clicked += (_, _) => { _section = index; RenderSection(); };
                tabs.Children.Add(tab);
                _tabs.Add(tab);
            }
            _body.Children.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = tabs });
            _body.Children.Add(_panel);
            RenderSection();
        }
        catch (Exception)
        {
            _body.Children.Clear();
            _body.Children.Add(top);
            _body.Children.Add(Caption("Unable to load the dashboard. Check the API connection and your active student account link.", 14));
        }
        finally { refresh.IsEnabled = true; _busy = false; }
    }

    private async Task ShowFeesAsync(StudentHomeData home, VerticalStackLayout panel)
    {
        panel.Add(Caption("Loading your statement...", 14));
        try
        {
            var data = await _api.MyFeesAsync();
            if (data.Student.StudentNumber != home.StudentNumber) throw new InvalidOperationException();
            panel.Children.Clear();
            static string Money(decimal n) => "BDT " + n.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);
            var totals = new Grid { ColumnSpacing = 8 };
            void Metric(int col, string label, decimal value)
            {
                totals.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
                totals.Add(Card(new VerticalStackLayout { Spacing = 4, Children =
                    { Caption(label, 12), Caption(Money(value), 16, true) } }), col, 0);
            }
            Metric(0, "Billed", data.Billed);
            Metric(1, "Paid", data.Paid);
            Metric(2, "Outstanding", data.Outstanding);
            panel.Add(totals);
            panel.Add(Caption("My invoices", 17, true));
            if (data.Invoices.Count == 0) panel.Add(Caption("No invoices issued yet.", 14));
            foreach (var item in data.Invoices)
            {
                var due = item.Amount - item.Paid;
                panel.Add(Card(new VerticalStackLayout { Spacing = 5, Children = {
                    Caption($"{item.Reference}   ·   {item.Description}", 15, true),
                    Caption($"{item.CreatedUtc.ToLocalTime():dd MMM yyyy}   |   Billed {Money(item.Amount)}   |   Paid {Money(item.Paid)}", 13),
                    Caption(due == 0 ? "Paid in full" : $"Due {Money(due)}", 14, true) } }));
            }
            panel.Add(Caption("Payment history", 17, true));
            if (data.Payments.Count == 0) panel.Add(Caption("No payments recorded.", 14));
            foreach (var payment in data.Payments)
                panel.Add(Card(new VerticalStackLayout { Spacing = 5, Children = {
                    Caption($"Receipt {payment.Receipt}   ·   {Money(payment.Amount)}", 15, true),
                    Caption($"Invoice {data.Invoices.Single(i => i.Id == payment.InvoiceId).Reference}   |   {payment.RecordedUtc.ToLocalTime():dd MMM yyyy HH:mm}", 13),
                    UniCore.App.Views.Accounts.ReceiptPreview.CreateButton(data, payment) } }));
        }
        catch (Exception)
        {
            panel.Children.Clear();
            panel.Add(Caption("Statement unavailable. Refresh the dashboard or check your student account link.", 14));
        }
    }

    private void RenderSection()
    {
        if (_home is not { } data) return;
        _panel.Children.Clear();
        for (int i = 0; i < _tabs.Count; i++)
        {
            _tabs[i].BackgroundColor = Color.FromArgb(i == _section ? "#2563EB" : "#E2E8F0");
            _tabs[i].TextColor = i == _section ? Colors.White : Color.FromArgb("#0F172A");
        }
        void Row(string heading, string text)
            => _panel.Children.Add(Card(new VerticalStackLayout { Spacing = 4, Children =
                { Caption(heading, 15, true), Caption(text, 13) } }));
        switch (_section)
        {
            case 0:
                Row("Faculty and department", $"{Show(data.Faculty)}\n{Show(data.Department)}");
                Row("Academic session", $"{Show(data.AcademicSession)}   |   Batch {Show(data.Batch)}   |   Section {Show(data.Section)}");
                break;
            case 1:
                _panel.Children.Add(Caption("Semester courses from the active catalog", 16, true));
                if (!data.TermMatched) _panel.Children.Add(Caption("Ask the registrar to verify your academic details.", 14));
                else if (data.Courses.Count == 0) _panel.Children.Add(Caption("No active courses for this semester.", 14));
                foreach (var item in data.Courses) Row($"{item.Code}   {item.Name}", $"{item.Credits:0.##} credits");
                break;
            case 2:
                _panel.Children.Add(Caption("All recorded classes. Late counts as attended. Excused classes are excluded.", 13));
                if (data.Attendance.Count == 0) _panel.Children.Add(Caption("No attendance recorded yet.", 14));
                foreach (var item in data.Attendance)
                {
                    var c = item.Counts;
                    Row($"{item.Code}   {item.Name}   |   {Percent(c)}",
                        $"Present {c.Present}     Absent {c.Absent}     Late {c.Late}     Excused {c.Excused}");
                }
                break;
            case 5:
                var fees = new VerticalStackLayout { Spacing = 10 };
                _panel.Children.Add(fees);
                _ = ShowFeesAsync(data, fees);
                break;
            case 4:
                _panel.Children.Add(Caption("GPA preview", 18, true));
                _panel.Children.Add(Caption("Based on the current catalog and one published result per credit course. This estimate may include a non-final exam.", 13));
                if (data.Progress is not { } progress)
                {
                    _panel.Children.Add(Caption("Preview unavailable. Ask the registrar to check your academic records.", 14));
                    break;
                }
#if WINDOWS
                var transcript = RefreshButton();
                transcript.Text = "Unofficial transcript PDF";
                transcript.HorizontalOptions = LayoutOptions.Start;
                transcript.Clicked += async (_, _) =>
                {
                    if (!transcript.IsEnabled) return;
                    transcript.IsEnabled = false;
                    try
                    {
                        var sheet = await _api.TranscriptAsync();
                        if (transcript.Window == null || !ReferenceEquals(data, _home) || _section != 4) return;
                        if (sheet.StudentNumber != data.StudentNumber || sheet.Courses.Count == 0)
                            throw new InvalidOperationException();
                        await transcript.Navigation.PushModalAsync(new TranscriptPreview(sheet, await InstitutionProfile.Header(transcript)));
                    }
                    catch (Exception)
                    {
                        if (transcript.Window?.Page is Page page)
                            await page.DisplayAlertAsync("Transcript unavailable", "Refresh your dashboard and check your academic record.", "OK");
                    }
                    finally { transcript.IsEnabled = true; }
                };
                _panel.Children.Add(transcript);
#endif
                if (progress.Cumulative is { } total)
                    Row($"CGPA through semester {progress.Through}   |   {total.Average:0.00} / {total.Scale:0.##}",
                        $"Credits earned: {total.Earned:0.##} of {total.Attempted:0.##} attempted");
                else
                    Row("CGPA pending", "Requires complete results from semester 1 onward on the same grading scale.");
                foreach (var term in progress.Terms.OrderByDescending(t => t.Semester))
                {
                    var heading = $"Semester {term.Semester}";
                    if (term.Gpa is { } gpa)
                        Row($"{heading}   |   GPA {gpa.Average:0.00} / {gpa.Scale:0.##}",
                            $"Earned {gpa.Earned:0.##} of {gpa.Attempted:0.##} credits" +
                            (term.State == "Complete" ? "" : $"   |   {term.State}"));
                    else
                        Row($"{heading}   |   {term.State}", $"{term.Available} of {term.Required} credit courses with one published result");
                }
                break;
            case 3:
                _panel.Children.Add(Caption("Published results", 16, true));
                if (_published is null) { _panel.Children.Add(Caption("Results unavailable. Refresh to try again.", 14)); break; }
                if (_published.Results.Count == 0) _panel.Children.Add(Caption("No results have been published for you yet.", 14));
                foreach (var item in _published.Results)
                {
                    Row($"{item.Code}   {item.Title}   |   {item.LetterGrade}",
                        $"{item.ExamDate:dd MMM yyyy}   ·   {item.Marks:0.##}/{item.MaximumMarks:0.##} ({item.Percentage:0.##}%)   ·   Grade point {item.GradePoint:0.00}");
#if WINDOWS
                    var export = RefreshButton();
                    export.Text = "Result PDF";
                    export.HorizontalOptions = LayoutOptions.Start;
                    export.IsEnabled = item.PublishedUtc.HasValue && item.IsPassing.HasValue;
                    export.Clicked += async (_, _) =>
                    {
                        if (!export.IsEnabled) return;
                        export.IsEnabled = false;
                        try
                        {
                            var current = await _api.StudentResultsAsync();
                            if (export.Window == null || !ReferenceEquals(_home, data) || _section != 3) return;
                            if (current.StudentNumber != data.StudentNumber || !current.Results.Contains(item))
                            {
                                await export.Window.Page!.DisplayAlertAsync("Result changed", "Refresh your dashboard before exporting.", "OK");
                                return;
                            }
                            await export.Navigation.PushModalAsync(new PublishedResultPreview(data, item, await InstitutionProfile.Header(export)));
                        }
                        catch (Exception)
                        {
                            if (export.Window?.Page is Page page)
                                await page.DisplayAlertAsync("Result PDF", "Unable to verify or open this result. Refresh and try again.", "OK");
                        }
                        finally { export.IsEnabled = true; }
                    };
                    _panel.Children.Add(export);
#endif
                }
                break;
        }
    }
}
