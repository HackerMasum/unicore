using Microsoft.Maui.Controls.Shapes;
using UniCore.App.Services.Users;

namespace UniCore.App.Views.Users;

public sealed class UserAdministrationView : ContentView
{
    private readonly UserAdministrationApi _api;
    private readonly VerticalStackLayout _rows = new() { Spacing = 8 };
    private readonly Label _message = new() { FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
    private readonly Label _summary = new() { FontSize = 13 };
    private readonly Entry _search = new() { Placeholder = "Search name, email or role", FontSize = 13 };
    private readonly Entry _name = new() { Placeholder = "Full display name", MaxLength = 200 };
    private readonly Entry _email = new() { Placeholder = "Account email", Keyboard = Keyboard.Email, MaxLength = 256 };
    private readonly Entry _password = new() { Placeholder = "Initial password", IsPassword = true, MaxLength = 128 };
    private readonly Picker _role = new() { Title = "Choose role", ItemsSource = new[] { "Admin", "Teacher", "Student" } };
    private readonly Picker _student = new() { Title = "Select active unlinked student", ItemDisplayBinding = new Binding(nameof(StudentOption.Label)), IsVisible = false };
    private readonly Label _roleHint = new() { FontSize = 12, LineBreakMode = LineBreakMode.WordWrap };
    private readonly Button _previous = ButtonFor("Previous");
    private readonly Button _next = ButtonFor("Next");
    private List<AccountRow> _accounts = [];
    private List<FacultyChoice>? _profiles;
    private int _page;
    private bool _busy;
    private const int PageSize = 12;

    public UserAdministrationView(UserAdministrationApi api)
    {
        _api = api;
        _role.SelectedIndexChanged += (_, _) => UpdateRole();
        _search.TextChanged += (_, _) => { _page = 0; RenderRows(); };
        _previous.Clicked += (_, _) => { if (_page > 0) _page--; RenderRows(); };
        _next.Clicked += (_, _) => { _page++; RenderRows(); };

        var create = ButtonFor("Create account", true);
        create.Clicked += async (_, _) => await CreateAsync();
        var refresh = ButtonFor("Refresh");
        refresh.Clicked += async (_, _) => await RefreshAsync();
        var title = new Grid { ColumnSpacing = 12 };
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        title.Add(Text("Account administration", 22, true), 0, 0);
        title.Add(refresh, 1, 0);
        var createForm = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Text("Create a user account", 17, true),
                Text("Assign one initial role. Password must contain at least 12 characters, including uppercase, lowercase, number and symbol.", 12),
                Text("Display name", 13, true), _name,
                Text("Email", 13, true), _email,
                Text("Password", 13, true), _password,
                Text("Role", 13, true), _role,
                _roleHint,
                _student, create
            }
        };
        var list = new VerticalStackLayout { Spacing = 10, Children = { Text("User directory", 17, true), _summary, _search, _rows,
            new HorizontalStackLayout { Spacing = 8, Children = { _previous, _next } } } };
        var root = new VerticalStackLayout
        {
            Spacing = 14, Padding = new Thickness(4, 4, 4, 16),
            Children = { title, Text("SuperAdmin only · role-restricted API · no public self-registration", 13),
                _message, Card(createForm), Card(list) }
        };
        Content = new ScrollView { Content = root };
        UpdateRole();
        RenderRows();
    }

    private void UpdateRole()
    {
        var selected = _role.SelectedItem as string;
        _student.IsVisible = selected == "Student";
        if (!_student.IsVisible) _student.SelectedIndex = -1;
        _roleHint.Text = selected switch
        {
            "Admin" => "Administrative access to existing university management modules.",
            "Teacher" => "Teacher sign-in account. Link a faculty profile in the directory to enable My Courses.",
            "Student" => "Links the account to one active student. Student results remain private to that account.",
            _ => "Choose a role to see its access scope."
        };
        _roleHint.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#475569"), Color.FromArgb("#CBD5E1"));
    }

    public async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        IsEnabled = false;
        Say("Loading account directory…");
        try
        {
            await LoadAsync();
            Say("Account directory up to date.");
        }
        catch (Exception ex) { Say("Could not load accounts. " + ex.Message, true); }
        finally { IsEnabled = true; _busy = false; }
    }

    private async Task LoadAsync()
    {
        // Sequential calls preserve the existing session refresh workflow.
        var accounts = await _api.GetAccountsAsync();
        var options = await _api.GetStudentOptionsAsync();
        _profiles = null;
        try { _profiles = await _api.ProfilesAsync(); }
        catch (Exception) { /* Keep the account directory usable if profiles cannot load. */ }
        _accounts = accounts;
        _student.ItemsSource = options;
        _student.SelectedIndex = -1;
        _page = 0;
        RenderRows();
    }

    private async Task CreateAsync()
    {
        if (_busy) return;
        var role = _role.SelectedItem as string;
        var student = _student.SelectedItem as StudentOption;
        var password = _password.Text ?? "";
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_email.Text) ||
            role is null || password.Length < 12 ||
            !password.Any(char.IsUpper) || !password.Any(char.IsLower) ||
            !password.Any(char.IsDigit) || !password.Any(c => !char.IsLetterOrDigit(c)) ||
            (role == "Student" && student is null))
        {
            Say("Complete all required fields and use a strong password. Select a student record for Student accounts.", true);
            return;
        }
        _busy = true;
        IsEnabled = false;
        Say("Creating account…");
        try
        {
            var created = await _api.CreateAsync(new CreateAccountRequest(
                _name.Text.Trim(), _email.Text.Trim(), password, role,
                role == "Student" ? student?.Id : null));
            _name.Text = "";
            _email.Text = "";
            _password.Text = "";
            _role.SelectedIndex = -1;
            _student.SelectedIndex = -1;
            try
            {
                await LoadAsync();
                Say($"Account created: {created.DisplayName} ({role}).");
            }
            catch { Say("Account created. Refresh the directory to see it."); }
        }
        catch (Exception ex)
        {
            _password.Text = "";
            Say("Account creation could not be confirmed. Refresh before retrying. " + ex.Message, true);
        }
        finally { _password.Text = ""; IsEnabled = true; _busy = false; }
    }

    private void RenderRows()
    {
        var keyword = _search.Text?.Trim() ?? "";
        var filtered = _accounts.Where(x =>
            x.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            x.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            x.Roles.Any(r => r.Contains(keyword, StringComparison.OrdinalIgnoreCase))).ToArray();
        var pages = Math.Max(1, (filtered.Length + PageSize - 1) / PageSize);
        _page = Math.Clamp(_page, 0, pages - 1);
        _summary.Text = $"{filtered.Length} matching · {_accounts.Count} total · Page {_page + 1}/{pages}";
        _summary.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#475569"), Color.FromArgb("#CBD5E1"));
        _previous.IsEnabled = _page > 0;
        _next.IsEnabled = _page + 1 < pages;
        _rows.Children.Clear();
        if (filtered.Length == 0)
            _rows.Children.Add(Text("No matching accounts.", 13));
        foreach (var account in filtered.Skip(_page * PageSize).Take(PageSize))
        {
            var status = !account.IsActive ? "Inactive" : account.IsLocked ? "Locked" : "Active";
            var roles = account.Roles.Length == 0 ? "No role" : string.Join(", ", account.Roles);
            var details = new VerticalStackLayout { Spacing = 4, Children =
            {
                Text(account.DisplayName, 14, true), Text(account.Email, 12),
                Text($"{roles} · {status}" + (account.Roles.Contains("Student") ?
                    account.StudentId.HasValue ? " · Linked student" : " · Unlinked student" : ""), 12)
            }};
            if (account.Roles.Length == 1 && account.Roles[0] == "Teacher")
                AddFacultyControls(details, account);
            _rows.Children.Add(Card(details));
        }
    }

    private void AddFacultyControls(VerticalStackLayout details, AccountRow account)
    {
        if (_profiles is null)
        {
            details.Children.Add(Text("Faculty profiles unavailable. Refresh to retry.", 12));
            return;
        }
        var linked = _profiles.FirstOrDefault(p => p.UserId == account.Id);
        if (linked is not null)
        {
            details.Children.Add(Text($"Linked profile: {linked.Label} ({linked.Status})", 13, true));
            return;
        }
        if (!account.IsActive || account.IsLocked) return;
        var available = _profiles.Where(p => p.UserId is null && p.Status == "Active").ToList();
        if (available.Count == 0)
        {
            details.Children.Add(Text("No available profile. Check active records in Teachers.", 12));
            return;
        }
        var picker = new Picker { Title = "Select faculty profile", ItemsSource = available,
            ItemDisplayBinding = new Binding(nameof(FacultyChoice.Label)) };
        var button = ButtonFor("Link teacher profile", true);
        button.IsEnabled = false;
        picker.SelectedIndexChanged += (_, _) => button.IsEnabled = picker.SelectedItem is FacultyChoice;
        button.Clicked += async (_, _) =>
        {
            if (_busy || picker.SelectedItem is not FacultyChoice profile || Window?.Page is not Page page) return;
            _busy = true;
            IsEnabled = false;
            try
            {
                if (!await page.DisplayAlertAsync("Confirm teacher link",
                    $"Account: {account.Email}\nProfile: {profile.Label}\nThis grants access to assigned courses. This screen cannot undo the link.",
                    "Link profile", "Cancel")) return;
                var result = await _api.LinkAsync(new FacultyLink(account.Id, profile.TeacherId));
                if (result.UserId != account.Id || result.TeacherId != profile.TeacherId)
                    throw new InvalidOperationException();
                await LoadAsync();
                Say("Teacher profile linked.");
            }
            catch (Exception)
            {
                _profiles = null;
                RenderRows();
                Say("Could not confirm link status. Refresh the directory before retrying.", true);
            }
            finally { IsEnabled = true; _busy = false; }
        };
        details.Children.Add(picker);
        details.Children.Add(button);
    }

    private void Say(string message, bool error = false)
    {
        _message.Text = message;
        _message.SetAppThemeColor(Label.TextColorProperty,
            Color.FromArgb(error ? "#B91C1C" : "#166534"),
            Color.FromArgb(error ? "#FCA5A5" : "#86EFAC"));
    }

    private static Label Text(string value, int size, bool bold = false)
    {
        var label = new Label { Text = value, FontSize = size,
            FontFamily = bold ? "OpenSansSemibold" : "OpenSansRegular",
            LineBreakMode = LineBreakMode.WordWrap };
        label.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#E2E8F0"));
        return label;
    }

    private static Border Card(View content)
    {
        var border = new Border { Content = content, Padding = 14, StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 } };
        border.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb("#FFFFFF"), Color.FromArgb("#1E293B"));
        border.SetAppTheme<Brush>(Border.StrokeProperty,
            new SolidColorBrush(Color.FromArgb("#E2E8F0")), new SolidColorBrush(Color.FromArgb("#334155")));
        return border;
    }

    private static Button ButtonFor(string title, bool primary = false)
        => new() { Text = title, FontSize = 13, FontFamily = "OpenSansSemibold", CornerRadius = 8,
            BackgroundColor = Color.FromArgb(primary ? "#2563EB" : "#E2E8F0"),
            TextColor = primary ? Colors.White : Color.FromArgb("#0F172A"), HeightRequest = 40 };
}
