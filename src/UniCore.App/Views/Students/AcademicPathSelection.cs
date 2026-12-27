using System.Globalization;
using UniCore.App.Models.Academic;
using UniCore.App.Models.Students;
using UniCore.App.Services.Academic;

namespace UniCore.App.Views.Students;

// Catalog-backed picker state only. The database still stores the existing profile labels.
internal sealed class AcademicPathSelection
{
    internal static readonly string[] Keys = ["Faculty", "Department", "Program", "Semester"];
    private static readonly string[] Kinds = ["faculties", "departments", "programs", "semesters"];
    private readonly List<AcademicResponse>[] _catalog;
    private readonly string?[] _original;
    private readonly bool _editingExisting;
    private bool _changing;
    internal Picker[] Pickers { get; } = new Picker[4];
    internal event Action? Changed;

    private sealed record Choice(string Label, string? Value, Guid? Id, bool Legacy = false);

    private AcademicPathSelection(List<AcademicResponse>[] catalog, StudentProfile? profile, bool editingExisting)
    {
        _catalog = catalog;
        _editingExisting = editingExisting;
        _original = [profile?.Faculty, profile?.Department, profile?.Program, profile?.Semester];
        _changing = true;
        for (var i = 0; i < Pickers.Length; i++)
        {
            var index = i;
            Pickers[i] = new Picker
            {
                TextColor = Color.FromArgb("#0F172A"),
                FontSize = 14,
                ItemDisplayBinding = new Binding(nameof(Choice.Label))
            };
            Fill(i, _original[i], preserve: editingExisting);
            Pickers[i].SelectedIndexChanged += (_, _) => OnChanged(index);
        }
        _changing = false;
    }

    internal static async Task<AcademicPathSelection> LoadAsync(
        AcademicApi api, StudentProfile? profile, bool editingExisting)
    {
        var catalog = new List<AcademicResponse>[Kinds.Length];
        // Keep requests sequential to avoid overlapping session refreshes.
        for (var i = 0; i < Kinds.Length; i++)
            catalog[i] = await api.GetAllAsync(Kinds[i]);
        return new AcademicPathSelection(catalog, profile, editingExisting);
    }

    private Choice? Selection(int index) => Pickers[index]?.SelectedItem as Choice;
    internal string? Value(int index) => Selection(index)?.Value;
    internal bool HasLegacyValue => Enumerable.Range(0, 4).Any(i => Selection(i)?.Legacy == true);

    private static bool Matches(string? stored, AcademicResponse row, int index)
    {
        if (string.IsNullOrWhiteSpace(stored)) return false;
        if (index == 3)
        {
            // Existing profiles can contain "7" or "7th"; retain the exact old value.
            var digits = new string(stored.Trim().TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                && row.Data.SemesterNumber == number;
        }
        return string.Equals(stored.Trim(), row.Data.Code, StringComparison.OrdinalIgnoreCase)
            || string.Equals(stored.Trim(), row.Data.Name, StringComparison.OrdinalIgnoreCase);
    }

    private void Fill(int index, string? previous, bool preserve)
    {
        var parent = index == 0 ? null : Selection(index - 1)?.Id;
        var candidates = _catalog[index].Where(row => row.Data.IsActive
            && (index == 0 || (parent.HasValue && row.Data.ParentId == parent))
            && (index != 3 || row.Data.SemesterNumber is >= 1 and <= 12))
            .OrderBy(row => index == 3 ? row.Data.SemesterNumber : 0)
            .ThenBy(row => row.Data.Code, StringComparer.OrdinalIgnoreCase).ToList();

        var choices = new List<Choice> { new("Not specified", null, null) };
        foreach (var row in candidates)
        {
            var value = index == 3 ? row.Data.SemesterNumber!.Value.ToString(CultureInfo.InvariantCulture) : row.Data.Code;
            var label = index == 3
                ? $"Semester {value} · {row.Data.Name}"
                : $"{row.Data.Code} · {row.Data.Name}";
            choices.Add(new Choice(label, value, row.Id));
        }

        int selected = 0;
        if (preserve && !string.IsNullOrWhiteSpace(previous))
        {
            var matches = candidates.Where(row => Matches(previous, row, index)).ToArray();
            if (matches.Length == 1)
            {
                selected = choices.FindIndex(choice => choice.Id == matches[0].Id);
                // Keep the existing database string if the operator makes no academic change.
                choices[selected] = choices[selected] with { Value = previous };
            }
            else
            {
                choices.Add(new Choice($"Existing: {previous} (review)", previous, null, true));
                selected = choices.Count - 1;
            }
        }

        Pickers[index].ItemsSource = choices;
        Pickers[index].SelectedIndex = selected;
        Pickers[index].IsEnabled = choices.Count > 1;
    }

    private void OnChanged(int index)
    {
        if (_changing) return;
        _changing = true;
        try
        {
            // A changed parent cannot retain old children or unrelated choices.
            for (var child = index + 1; child < Pickers.Length; child++)
                Fill(child, null, preserve: false);
        }
        finally { _changing = false; }
        Changed?.Invoke();
    }

    internal string? Error(string key)
    {
        var index = Array.IndexOf(Keys, key);
        if (index < 0 || _changing) return null;
        var values = Enumerable.Range(0, 4).Select(Value).ToArray();
        // No academic changes: permit safe editing of existing legacy profiles.
        if (_editingExisting && values.SequenceEqual(_original, StringComparer.Ordinal)) return null;
        // An entirely unassigned profile remains valid, as in the existing domain contract.
        if (values.All(string.IsNullOrWhiteSpace)) return null;
        if (Selection(index)?.Id is null)
            return "Choose a valid " + Keys[index].ToLowerInvariant() + " from the academic catalog.";
        return null;
    }
}
