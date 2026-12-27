using System.Globalization;
using UniCore.App.Services.Users;

namespace UniCore.App.Views.Examinations;

public sealed class TeacherMarksView : ContentView
{
    private readonly UserAdministrationApi _api;
    private readonly VerticalStackLayout _body = new() { Spacing = 12, Padding = 6 };
    private readonly Label _message = Caption("", 14);
    private bool _busy;
    private bool _dirty;
    private static readonly CultureInfo Format = CultureInfo.InvariantCulture;

    public TeacherMarksView(UserAdministrationApi api)
    {
        _api = api;
        Content = new ScrollView { Content = _body };
        _body.Children.Add(_message);
        Loaded += async (_, _) => { if (_body.Children.Count == 1) await RefreshAsync(); };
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

    private Button ActionButton(string text, Func<Task> action)
    {
        var button = new Button { Text = text, CornerRadius = 8, TextColor = Colors.White, FontSize = 14,
            BackgroundColor = Color.FromArgb("#2563EB"), HorizontalOptions = LayoutOptions.Start };
        button.Clicked += async (_, _) => await RunAsync(action);
        return button;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        IsEnabled = false;
        try { await action(); }
        catch (Exception)
        {
            _message.Text = "Request failed. Check your connection and access. Reopen the exam to confirm saved marks before retrying.";
        }
        finally { _busy = false; IsEnabled = true; }
    }

    public Task RefreshAsync() => RunAsync(ListAsync);

    private async Task ListAsync()
    {
        if (_dirty && (Window?.Page is not Page page || !await page.DisplayAlertAsync("Unsaved marks",
            "Discard edits and return to the list?", "Discard", "Stay"))) return;
        var exams = await _api.TeacherExamsAsync();
        _dirty = false;
        _body.Children.Clear();
        _body.Children.Add(Caption("My Examinations", 22, true));
        _body.Children.Add(ActionButton("Refresh", ListAsync));
        _message.Text = exams.Count == 0 ? "No exams available. Check your sole course assignments with the administrator." :
            "Select an exam to enter marks. Published exams are read-only.";
        _body.Children.Add(_message);
        foreach (var exam in exams)
        {
            var detail = new VerticalStackLayout { Spacing = 7 };
            detail.Children.Add(Caption($"{exam.CourseCode}   {exam.Title}", 17, true));
            detail.Children.Add(Caption($"Batch {exam.Batch}   |   {exam.ExamDate:dd MMM yyyy}   |   Out of {exam.MaximumMarks:0.##}", 13));
            detail.Children.Add(ActionButton(exam.IsPublished ? "View published marks" : "Enter marks", () => OpenAsync(exam)));
            _body.Children.Add(Card(detail));
        }
    }

    private async Task OpenAsync(TeacherExamRow exam)
    {
        var sheet = await _api.TeacherSheetAsync(exam.Id);
        _body.Children.Clear();
        _body.Children.Add(ActionButton("Back to exams", ListAsync));
        _body.Children.Add(Caption($"{exam.CourseCode}   {exam.Title}", 20, true));
        _body.Children.Add(Caption($"Batch {exam.Batch}   |   {sheet.Students.Count} students   |   Maximum {sheet.MaximumMarks:0.##}", 14));
        _message.Text = sheet.IsPublished ? "Published. Marks are locked." :
            "Enter up to two decimal places. Leave ungraded rows blank. Only changes will be saved.";
        _body.Children.Add(_message);
        if (sheet.Students.Count == 0) { _message.Text = "No verified students in this batch."; return; }
        var inputs = new List<(TeacherExamStudent Student, Entry Field)>();
        foreach (var row in sheet.Students)
        {
            var line = new Grid { ColumnSpacing = 10 };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });
            var person = new VerticalStackLayout { Spacing = 3 };
            person.Children.Add(Caption(row.FullName, 15, true));
            person.Children.Add(Caption(row.StudentNumber, 13));
            line.Add(person, 0, 0);
            var entry = new Entry { Keyboard = Keyboard.Numeric, IsReadOnly = sheet.IsPublished,
                Placeholder = "Marks", Text = row.Marks?.ToString("0.##", Format), HorizontalTextAlignment = TextAlignment.End };
            entry.TextChanged += (_, _) => _dirty = true;
            inputs.Add((row, entry));
            line.Add(entry, 1, 0);
            _body.Children.Add(Card(line));
        }
        if (sheet.IsPublished) return;
        var notice = Caption("", 14, true);
        _body.Children.Add(notice);
        var revision = sheet.Revision;
        _body.Children.Add(ActionButton("Save changes", async () =>
        {
            var changes = new Dictionary<Guid, decimal>();
            foreach (var (student, field) in inputs)
            {
                var raw = field.Text?.Trim();
                if (string.IsNullOrEmpty(raw) && student.Marks is null) continue;
                if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, Format, out var mark) ||
                    mark < 0 || mark > sheet.MaximumMarks || decimal.Round(mark, 2) != mark)
                {
                    notice.Text = $"Check {student.StudentNumber}. Use 0 to {sheet.MaximumMarks:0.##} with a decimal point. Saved marks cannot be cleared.";
                    return;
                }
                if (mark != student.Marks) changes.Add(student.Id, mark);
            }
            if (changes.Count == 0) { _dirty = false; notice.Text = "No changes."; return; }
            if (Window?.Page is not Page page || !await page.DisplayAlertAsync("Save marks",
                $"Save {changes.Count} change(s) for {exam.CourseCode}, {exam.Title}, batch {exam.Batch}?", "Save", "Cancel")) return;
            notice.Text = "Save not confirmed. Reopen the examination if the request fails.";
            var response = await _api.SaveTeacherMarksAsync(exam.Id, revision, changes);
            revision = response.Revision;
            foreach (var (student, _) in inputs)
                if (changes.TryGetValue(student.Id, out var mark)) student.Marks = mark;
            _dirty = false;
            notice.Text = _message.Text = $"Saved {changes.Count} change(s). Revision {revision}.";
        }));
    }
}
