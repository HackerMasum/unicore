namespace UniCore.Application.Attendance;

public sealed record AttendanceTeacherOption(Guid Id, string Name, string EmployeeNumber);
public sealed record AttendanceCourseOption(Guid Id, string Code, string Name, Guid DepartmentId, string Department,
    Guid ProgramId, string Program, Guid SemesterId, int SemesterNumber, IReadOnlyList<AttendanceTeacherOption> Teachers);
public sealed record AttendanceStudent(Guid Id, string StudentNumber, string FullName, string? Batch, string? Section, bool LegacyProgramLabel);
public sealed record AttendanceRoster(Guid CourseId, IReadOnlyList<AttendanceStudent> Students, int LegacyProgramCount, int ExcludedProgramCount);
public sealed record AttendanceMarkRequest(Guid StudentId, string Status);
public sealed record AttendanceCreateRequest(Guid CourseId, Guid TeacherId, DateOnly ClassDate, int Period,
    string? Notes, IReadOnlyList<AttendanceMarkRequest> Marks);
public sealed record AttendanceUpdateRequest(int Revision, string? Notes, IReadOnlyList<AttendanceMarkRequest> Marks);
public sealed record AttendanceSessionSummary(Guid Id, Guid CourseId, Guid TeacherId, string CourseCode, string CourseName, string TeacherName,
    DateOnly ClassDate, int Period, int Present, int Absent, int Late, int Excused, int Revision, string? Notes);
public sealed record AttendanceMarkedStudent(Guid StudentId, string StudentNumber, string FullName, string Status);
public sealed record AttendanceSessionDetail(AttendanceSessionSummary Session, IReadOnlyList<AttendanceMarkedStudent> Marks);
public sealed record AttendanceReportRow(Guid StudentId, string StudentNumber, string FullName, int Present, int Absent, int Late, int Excused, decimal? Percentage);
public sealed class AttendanceConflictException(string message) : Exception(message) { }

public interface IAttendanceService
{
    Task<IReadOnlyList<AttendanceCourseOption>> GetOptionsAsync(CancellationToken ct);
    Task<AttendanceRoster> GetRosterAsync(Guid courseId, CancellationToken ct);
    Task<IReadOnlyList<AttendanceSessionSummary>> GetSessionsAsync(CancellationToken ct);
    Task<AttendanceSessionDetail> GetAsync(Guid id, CancellationToken ct);
    Task<AttendanceSessionDetail> CreateAsync(AttendanceCreateRequest request, CancellationToken ct);
    Task<AttendanceSessionDetail> UpdateAsync(Guid id, AttendanceUpdateRequest request, CancellationToken ct);
    Task<IReadOnlyList<AttendanceReportRow>> GetReportAsync(Guid courseId, CancellationToken ct);
}
