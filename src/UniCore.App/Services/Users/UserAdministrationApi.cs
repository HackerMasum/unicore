using UniCore.App.Services.Api;

namespace UniCore.App.Services.Users;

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

public sealed class UserAdministrationApi(IAuthenticatedApiClient client)
{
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
