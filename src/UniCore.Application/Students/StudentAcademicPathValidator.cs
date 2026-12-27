using System.Globalization;
using UniCore.Application.Academic;
using UniCore.Domain.Students;

namespace UniCore.Application.Students;

internal static class StudentAcademicPathValidator
{
    internal static async Task ValidateAsync(
        IAcademicService academicService, StudentProfile profile,
        StudentProfile? previous, CancellationToken cancellationToken)
    {
        string?[] values = [profile.Faculty, profile.Department, profile.Program, profile.Semester];
        string?[] prior = [previous?.Faculty, previous?.Department, previous?.Program, previous?.Semester];

        // Allow non-academic edits to legacy records without silently changing their academic data.
        if (previous is not null && values.SequenceEqual(prior, StringComparer.Ordinal))
            return;
        // The existing contract supports completely unassigned profiles.
        if (values.All(string.IsNullOrWhiteSpace))
            return;

        string[] keys = ["Faculty", "Department", "Program", "Semester"];
        for (var i = 0; i < keys.Length; i++)
            if (string.IsNullOrWhiteSpace(values[i]))
                throw new ArgumentException($"Select a valid {keys[i].ToLowerInvariant()} from the academic catalog.", keys[i]);

        UniCore.Validation.StudentValidation.Ensure("Semester", profile.Semester);
        var semester = int.Parse(new string(profile.Semester!.TakeWhile(char.IsDigit).ToArray()),
            CultureInfo.InvariantCulture);

        string[] kinds = ["faculties", "departments", "programs", "semesters"];
        Guid? parent = null;
        for (var i = 0; i < kinds.Length; i++)
        {
            var records = await academicService.GetAllAsync(kinds[i], cancellationToken);
            var candidates = records.Where(row => row.Data.IsActive
                && row.Data.ParentId == parent
                && (i == 3 ? row.Data.SemesterNumber == semester
                    : Matches(values[i]!, row))).ToArray();
            if (candidates.Length != 1)
                throw new ArgumentException($"Select a valid {keys[i].ToLowerInvariant()} from the academic catalog.", keys[i]);
            parent = candidates[0].Id;
        }
    }

    private static bool Matches(string label, AcademicResponse row)
        => string.Equals(label, row.Data.Code, StringComparison.OrdinalIgnoreCase)
            || string.Equals(label, row.Data.Name, StringComparison.OrdinalIgnoreCase);
}
