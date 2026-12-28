using UniCore.App.Services.Api;

namespace UniCore.App.Services.Users;

public sealed record FeeStudent(Guid Id, string StudentNumber, string Name, string Status);
public sealed record InvoiceRow(Guid Id, string Reference, string Description, decimal Amount, decimal Paid, DateTime CreatedUtc);
public sealed record PaymentRow(Guid Id, Guid InvoiceId, string Receipt, decimal Amount, DateTime RecordedUtc);
public sealed record FeeStatement(FeeStudent Student, decimal Billed, decimal Paid, decimal Outstanding,
    List<InvoiceRow> Invoices, List<PaymentRow> Payments);

public sealed record AccountRow(Guid Id, string DisplayName, string Email,
    string[] Roles, bool IsActive, bool IsLocked, Guid? StudentId);
public sealed record StudentOption(Guid Id, string StudentNumber, string Name)
{
    public string Label => $"{StudentNumber} · {Name}";
}
public sealed record CreateAccountRequest(string DisplayName, string Email,
    string Password, string Role, Guid? StudentId);

public sealed record FacultyChoice(Guid TeacherId, string EmployeeNumber, string FullName,
    string Status, Guid? UserId)
{
    public string Label => $"{EmployeeNumber} - {FullName}";
}
public sealed record FacultyLink(Guid UserId, Guid TeacherId);
public sealed record MyCourseRow(Guid CourseId, string Code, string Name, decimal Credits);

public sealed record TeacherExamRow(Guid Id, string CourseCode, string Title, string Batch, DateOnly ExamDate,
    decimal MaximumMarks, bool IsPublished);
public sealed record TeacherExamSheet(int Revision, bool IsPublished, decimal MaximumMarks, List<TeacherExamStudent> Students);
public sealed record TeacherSaveResult(int Revision);
public sealed class TeacherExamStudent
{
    public Guid Id { get; init; }
    public string StudentNumber { get; init; } = "";
    public string FullName { get; init; } = "";
    public decimal? Marks { get; set; }
}

public sealed record StudentCourseCard(string Code, string Name, decimal Credits);
public sealed record StudentCounts(int Present, int Absent, int Late, int Excused, decimal? Percentage);
public sealed record StudentCourseAttendance(string Code, string Name, StudentCounts Counts);
public sealed record StudentAverage(decimal Attempted, decimal Earned, decimal Average, decimal Scale);
public sealed record StudentTermAverage(int Semester, int Required, int Available, string State, StudentAverage? Gpa);
public sealed record TranscriptLine(int Semester, string Code, string Name, decimal Credits,
    int Count, string? Letter, decimal? Point, bool? Passed);
public sealed record TranscriptData(string StudentNumber, string Name, string? Program, string? Department,
    string? Batch, string? AcademicSession, StudentProgress Progress, List<TranscriptLine> Courses);
public sealed record StudentProgress(int Through, StudentAverage? Cumulative, List<StudentTermAverage> Terms);
public sealed record StudentHomeData(string StudentNumber, string Name, string? Faculty, string? Department,
    string? Program, string? Semester, string? Batch, string? Section, string? AcademicSession, bool TermMatched,
    List<StudentCourseCard> Courses, List<StudentCourseAttendance> Attendance, StudentCounts Overall, StudentProgress? Progress);
public sealed record StudentGradeItem(string Code, string Title, DateOnly ExamDate, decimal Marks,
    decimal MaximumMarks, decimal Percentage, string LetterGrade, decimal GradePoint)
{
    public DateTimeOffset? PublishedUtc { get; init; }
    public bool? IsPassing { get; init; }
}
public sealed record StudentPublishedData(string StudentNumber, List<StudentGradeItem> Results);

public sealed class UserAdministrationApi(IAuthenticatedApiClient client)
{
    public Task<FeeStatement> MyFeesAsync() => client.GetAsync<FeeStatement>("api/student/me/fees");

    public Task<FeeStatement> StatementAsync(string number)
        => client.GetAsync<FeeStatement>("api/accounts/statement?studentNumber=" + Uri.EscapeDataString(number));
    public Task<InvoiceRow> IssueAsync(Guid studentId, string reference, string description, decimal amount)
        => client.PostAsync<InvoiceRow>("api/accounts/invoices", new { studentId, reference, description, amount });
    public Task<PaymentRow> PayAsync(Guid id, decimal amount, decimal expectedPaid, string receipt)
        => client.PostAsync<PaymentRow>($"api/accounts/invoices/{id}/payments", new { amount, expectedPaid, receipt });

    public Task<List<TeacherExamRow>> TeacherExamsAsync()
        => client.GetAsync<List<TeacherExamRow>>("api/teacher/me/exams/");
    public Task<TeacherExamSheet> TeacherSheetAsync(Guid id)
        => client.GetAsync<TeacherExamSheet>($"api/teacher/me/exams/{id}");
    public Task<TeacherSaveResult> SaveTeacherMarksAsync(Guid id, int revision, Dictionary<Guid, decimal> changes)
        => client.PutAsync<TeacherSaveResult>($"api/teacher/me/exams/{id}/marks",
            new { Revision = revision, Marks = changes.Select(x => new { StudentId = x.Key, Marks = x.Value }).ToArray() });
    public Task<TranscriptData> TranscriptAsync()
        => client.GetAsync<TranscriptData>("api/student/me/transcript");

    public Task<StudentHomeData> StudentHomeAsync()
        => client.GetAsync<StudentHomeData>("api/student/me/dashboard");
    public Task<StudentPublishedData> StudentResultsAsync()
        => client.GetAsync<StudentPublishedData>("api/student/me/results");
    public Task<List<FacultyChoice>> ProfilesAsync()
        => client.GetAsync<List<FacultyChoice>>("api/admin/teacher-links/profiles");
    public Task<FacultyLink> LinkAsync(FacultyLink request)
        => client.PostAsync<FacultyLink>("api/admin/teacher-links", request);
    public Task<List<MyCourseRow>> MyCoursesAsync()
        => client.GetAsync<List<MyCourseRow>>("api/teacher/me/courses");
    public Task<List<AccountRow>> GetAccountsAsync()
        => client.GetAsync<List<AccountRow>>("api/admin/users/");
    public Task<List<StudentOption>> GetStudentOptionsAsync()
        => client.GetAsync<List<StudentOption>>("api/admin/users/student-options");
    public Task<AccountRow> CreateAsync(CreateAccountRequest request)
        => client.PostAsync<AccountRow>("api/admin/users/", request);
}
