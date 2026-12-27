using System.Text.RegularExpressions;

namespace UniCore.Domain.Attendance;

public static class AttendanceRules
{
    public static readonly string[] Statuses = ["Present", "Absent", "Late", "Excused"];

    public static void ValidateSession(Guid courseId, Guid teacherId, DateOnly date, int period)
    {
        if (courseId == Guid.Empty || teacherId == Guid.Empty)
            throw new ArgumentException("Select a course and an assigned teacher.");
        if (date < new DateOnly(2000, 1, 1) || date > DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentException("Class date must be between 2000 and today.");
        if (period is < 1 or > 12)
            throw new ArgumentException("Select period 1–12.");
    }

    public static string ValidateStatus(string status)
        => status is "Present" or "Absent" or "Late" or "Excused" ? status
            : throw new ArgumentException("Select Present, Absent, Late or Excused for every student.");

    public static string? NormalizeNotes(string? notes)
    {
        var value = notes?.Trim();
        if (value?.Length > 500) throw new ArgumentException("Notes cannot exceed 500 characters.");
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public static void ValidateRoster(IEnumerable<Guid> expected, IEnumerable<(Guid StudentId, string Status)> submitted)
    {
        var ids = expected.ToHashSet();
        var rows = submitted.ToArray();
        if (ids.Count == 0) throw new ArgumentException("No eligible students in this class.");
        if (rows.Length != ids.Count || rows.Select(x => x.StudentId).Distinct().Count() != rows.Length ||
            rows.Any(x => !ids.Contains(x.StudentId)))
            throw new ArgumentException("Mark every student in the current class roster exactly once. Reload if the roster changed.");
        foreach (var row in rows) ValidateStatus(row.Status);
    }

    public static bool LabelMatches(string? value, string code, string name)
        => !string.IsNullOrWhiteSpace(value) &&
            (string.Equals(value.Trim(), code.Trim(), StringComparison.OrdinalIgnoreCase) ||
             string.Equals(value.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool SemesterMatches(string? value, int semester)
    {
        var match = Regex.Match(value?.Trim() ?? "", @"^(?:semester\s*|s\s*)?(\d{1,2})(?:st|nd|rd|th)?$", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out var number) && number == semester;
    }

    // Late counts as attended. Excused records are not counted in the denominator.
    public static decimal? Percentage(int present, int absent, int late)
        => present + absent + late == 0 ? null
            : decimal.Round(100m * (present + late) / (present + absent + late), 2);
}

public sealed class AttendanceSession
{
    private AttendanceSession() { }
    public AttendanceSession(Guid courseId, Guid teacherId, DateOnly classDate, int period, string? notes)
    {
        AttendanceRules.ValidateSession(courseId, teacherId, classDate, period);
        Id = Guid.NewGuid(); CourseId = courseId; TeacherId = teacherId;
        ClassDate = classDate; Period = period; Notes = AttendanceRules.NormalizeNotes(notes);
        CreatedAtUtc = UpdatedAtUtc = DateTimeOffset.UtcNow; Revision = 1;
    }
    public Guid Id { get; private set; }
    public Guid CourseId { get; private set; }
    public Guid TeacherId { get; private set; }
    public DateOnly ClassDate { get; private set; }
    public int Period { get; private set; }
    public string? Notes { get; private set; }
    public int Revision { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public void Correct(string? notes)
    {
        Notes = AttendanceRules.NormalizeNotes(notes);
        Revision = checked(Revision + 1);
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}

public sealed class AttendanceMark
{
    private AttendanceMark() { }
    public AttendanceMark(Guid sessionId, Guid studentId, string status)
    {
        if (sessionId == Guid.Empty || studentId == Guid.Empty) throw new ArgumentException("Session and student are required.");
        Id = Guid.NewGuid(); SessionId = sessionId; StudentId = studentId;
        Status = AttendanceRules.ValidateStatus(status);
    }
    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public Guid StudentId { get; private set; }
    public string Status { get; private set; } = "";
    public void Correct(string status) => Status = AttendanceRules.ValidateStatus(status);
}
