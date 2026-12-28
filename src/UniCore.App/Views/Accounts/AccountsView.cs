using System.Globalization;
using UniCore.App.Services.Users;

namespace UniCore.App.Views.Accounts;

public sealed class AccountsView : ContentView
{
    private readonly UserAdministrationApi _api;
    private readonly VerticalStackLayout _root = new() { Spacing = 12, Padding = 6 };
    private readonly VerticalStackLayout _detail = new() { Spacing = 12 };
    private readonly Entry _number = new() { Placeholder = "Exact student number", MaxLength = 100 };
    private readonly Label _status = Caption("Find a student to view invoices and payments.", 13);
    private bool _busy;
    private static string Money(decimal amount) => "BDT " + amount.ToString("N2", CultureInfo.InvariantCulture);

    public AccountsView(UserAdministrationApi api)
    {
        _api = api;
        Content = new ScrollView { Content = _root };
        _root.Add(Caption("Student accounts", 21, true));
        _root.Add(Columns(_number, ActionButton("Load statement", Lookup)));
        _root.Add(_status);
        _root.Add(_detail);
        _number.Completed += async (_, _) => await Run(Lookup);
        _number.TextChanged += (_, _) => { _detail.Children.Clear(); _status.Text = ""; };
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


    private static Grid Columns(params View[] views)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        for (int i = 0; i < views.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = views[i] is Button ? GridLength.Auto : GridLength.Star });
            grid.Add(views[i], i, 0);
        }
        return grid;
    }

    private Button ActionButton(string title, Func<Task> action)
    {
        var button = new Button { Text = title, CornerRadius = 8, BackgroundColor = Color.FromArgb("#2563EB"),
            TextColor = Colors.White, Padding = new Thickness(16, 10) };
        button.Clicked += async (_, _) => await Run(action);
        return button;
    }

    private async Task Run(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        _root.IsEnabled = false;
        try { await action(); }
        catch (Exception) { _detail.Children.Clear(); _status.Text = "Request failed. Reload the statement before retrying."; }
        finally { _busy = false; _root.IsEnabled = true; }
    }

    private Task Lookup() => Load((_number.Text ?? "").Trim(), "");

    private async Task Load(string number, string notice)
    {
        _detail.Children.Clear();
        if (number.Length == 0) { _status.Text = "Enter a student number."; return; }
        _status.Text = "Loading statement...";
        FeeStatement data;
        try { data = await _api.StatementAsync(number); }
        catch (Exception)
        {
            _status.Text = notice + " Could not load the statement. Check the student number, access and API connection.";
            return;
        }
        if (data.Student.StudentNumber != number || _number.Text?.Trim() != number)
        { _status.Text = "Student number mismatch. Search again."; return; }
        _status.Text = notice;
        var student = data.Student;
        _detail.Add(Caption($"{student.Name}   |   {student.StudentNumber}   |   {student.Status}", 18, true));
        Border Tile(string label, decimal amount) => Card(new VerticalStackLayout { Spacing = 5,
            Children = { Caption(label, 13), Caption(Money(amount), 17, true) } });
        _detail.Add(Columns(Tile("Billed", data.Billed), Tile("Paid", data.Paid), Tile("Outstanding", data.Outstanding)));
        var form = new VerticalStackLayout { Spacing = 8 };
        void Edit(InvoiceRow? bill)
        {
            form.Children.Clear();
            var code = new Entry { Placeholder = bill == null ? "Invoice reference" : "Receipt number", MaxLength = 48 };
            var amount = new Entry { Placeholder = "BDT amount, e.g. 1250.50", Keyboard = Keyboard.Numeric };
            var description = new Entry { Placeholder = "Fee description", MaxLength = 160 };
            var message = Caption("References accept letters A-Z, digits, / and -.", 13);
            var fields = new VerticalStackLayout { Spacing = 8 };
            fields.Add(Caption(bill == null ? "New invoice" : $"Payment for {bill.Reference}   |   Due {Money(bill.Amount - bill.Paid)}", 16, true));
            if (bill == null) fields.Add(description);
            fields.Add(Columns(code, amount));
            fields.Add(message);
            var save = ActionButton(bill == null ? "Issue invoice" : "Record payment", async () =>
            {
                var id = (code.Text ?? "").Trim().ToUpperInvariant();
                var label = (description.Text ?? "").Trim();
                if (id.Length is 0 or > 48 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '/'))
                { message.Text = "Enter a valid reference or receipt number."; return; }
                if (bill == null && label.Length == 0) { message.Text = "Enter a fee description."; return; }
                if (!decimal.TryParse(amount.Text?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    || value <= 0 || value > 9999999999.99m || decimal.Round(value, 2) != value)
                { message.Text = "Enter a positive amount with at most two decimal places."; return; }
                if (bill != null && value > bill.Amount - bill.Paid) { message.Text = "Amount exceeds balance."; return; }
                var title = bill == null ? "Issue invoice?" : "Record payment?";
                var detail = bill == null ? $"Invoice {id} · {label}" : $"Invoice {bill.Reference} · Receipt {id}";
                if (Window?.Page is not Page page || !await page.DisplayAlertAsync(title,
                    $"{student.Name} ({number})\n{detail}\n{Money(value)}\nThis entry cannot be edited here.", "Confirm", "Cancel")) return;
                if (Window == null || _number.Text?.Trim() != number) return;
                string result;
                try
                {
                    if (bill == null) await _api.IssueAsync(student.Id, id, label, value);
                    else await _api.PayAsync(bill.Id, value, bill.Paid, id);
                    result = bill == null ? $"Invoice {id} issued." : $"Payment recorded. Receipt {id}.";
                }
                catch (Exception) { result = "Save unconfirmed. Check the balance and reference before retrying."; }
                await Load(number, result);
            });
            fields.Add(Columns(save, ActionButton("Cancel", () => { form.Children.Clear(); return Task.CompletedTask; })));
            form.Add(Card(fields));
        }
        var heading = Caption("Invoices", 18, true);
        if (student.Status == "Active")
            _detail.Add(Columns(heading, ActionButton("New invoice", () => { Edit(null); return Task.CompletedTask; })));
        else _detail.Add(heading);
        _detail.Add(form);
        if (data.Invoices.Count == 0) _detail.Add(Caption("No invoices issued.", 14));
        foreach (var bill in data.Invoices)
        {
            decimal due = bill.Amount - bill.Paid;
            var line = new VerticalStackLayout { Spacing = 4 };
            line.Add(Caption($"{bill.Reference}   ·   {bill.Description}", 15, true));
            line.Add(Caption($"{bill.CreatedUtc.ToLocalTime():dd MMM yyyy}   |   Billed {Money(bill.Amount)}   |   Paid {Money(bill.Paid)}", 13));
            line.Add(Caption(due == 0 ? "Paid in full" : $"Due {Money(due)}", 14, true));
            if (due == 0) _detail.Add(Card(line));
            else _detail.Add(Card(Columns(line, ActionButton("Record payment", async () =>
            {
                Edit(bill);
                await Task.Yield();
                if (Content is ScrollView scroll) await scroll.ScrollToAsync(form, ScrollToPosition.Start, true);
            }))));
        }
        _detail.Add(Caption("Payment history", 18, true));
        if (data.Payments.Count == 0) _detail.Add(Caption("No payments recorded.", 14));
        var references = data.Invoices.ToDictionary(i => i.Id, i => i.Reference);
        foreach (var payment in data.Payments)
            _detail.Add(Card(new VerticalStackLayout { Spacing = 4, Children = {
                Caption($"Receipt {payment.Receipt}   ·   {Money(payment.Amount)}", 15, true),
                Caption($"Invoice {references[payment.InvoiceId]}   |   {payment.RecordedUtc.ToLocalTime():dd MMM yyyy HH:mm}", 13),
                ReceiptPreview.CreateButton(data, payment) } }));
    }
}
