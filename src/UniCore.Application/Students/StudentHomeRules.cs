using UniCore.Domain.Attendance;

namespace UniCore.Application.Students;

public sealed record StudentTerm(Guid Id, string FacultyCode, string FacultyName,
    string DepartmentCode, string DepartmentName, string ProgramCode, string ProgramName, int Number);
public sealed record StudentPresence(int Present, int Absent, int Late, int Excused, decimal? Percentage);

public static class StudentHomeRules
{
    public static Guid? Resolve(IEnumerable<StudentTerm> terms, string? faculty, string? department,
        string? program, string? semester)
    {
        var matches = terms.Where(t =>
                (string.IsNullOrWhiteSpace(faculty) || AttendanceRules.LabelMatches(faculty, t.FacultyCode, t.FacultyName)) &&
                AttendanceRules.LabelMatches(department, t.DepartmentCode, t.DepartmentName) &&
                AttendanceRules.LabelMatches(program, t.ProgramCode, t.ProgramName) &&
                AttendanceRules.SemesterMatches(semester, t.Number))
            .Select(t => t.Id).Distinct().Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    public static StudentPresence Summarize(IEnumerable<string> statuses)
    {
        int present = 0, absent = 0, late = 0, excused = 0;
        foreach (var status in statuses)
            switch (status)
            {
                case "Present": present++; break;
                case "Absent": absent++; break;
                case "Late": late++; break;
                case "Excused": excused++; break;
                default: throw new ArgumentException("Unexpected attendance status.");
            }
        return new(present, absent, late, excused, AttendanceRules.Percentage(present, absent, late));
    }
}
