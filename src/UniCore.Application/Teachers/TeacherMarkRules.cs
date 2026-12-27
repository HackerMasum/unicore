using UniCore.Application.Attendance;

namespace UniCore.Application.Teachers;

public sealed record TeacherScore(Guid StudentId, decimal? Marks);
public sealed record TeacherSubmission(int? Revision, TeacherScore[]? Marks);

public static class TeacherMarkRules
{
    public static bool Assigned(AttendanceCourseOption course, Guid teacher)
        => teacher != Guid.Empty && course.Teachers.Count == 1 && course.Teachers[0].Id == teacher;

    public static bool Eligible(AttendanceStudent row, string batch)
        => !row.LegacyProgramLabel && !string.IsNullOrWhiteSpace(batch) &&
           string.Equals(row.Batch, batch, StringComparison.OrdinalIgnoreCase);

    public static bool Editable(bool published, int actual, int? supplied)
        => !published && supplied == actual;

    public static bool Valid(TeacherScore[]? rows, decimal maximum, IReadOnlySet<Guid> allowed)
    {
        if (rows is not { Length: > 0 } || maximum <= 0 || rows.Length > allowed.Count) return false;
        var seen = new HashSet<Guid>();
        foreach (var row in rows)
            if (row is null || row.StudentId == Guid.Empty || !allowed.Contains(row.StudentId) ||
                !seen.Add(row.StudentId) || row.Marks is not decimal value || value < 0 ||
                value > maximum || decimal.Round(value, 2) != value) return false;
        return true;
    }
}
