using UniCore.App.Models.Attendance;
using UniCore.App.Services.Api;

namespace UniCore.App.Services.Attendance;

public sealed class AttendanceApi(IAuthenticatedApiClient client)
{
    private string Endpoint { get; init; } = "api/attendance/";
    public AttendanceApi ForTeacher() => new(client) { Endpoint = "api/teacher/me/attendance/" };
    public Task<List<AttendanceCourseOption>> GetOptionsAsync() => client.GetAsync<List<AttendanceCourseOption>>(Endpoint + "options");
    public Task<AttendanceRoster> GetRosterAsync(Guid courseId) => client.GetAsync<AttendanceRoster>($"{Endpoint}roster/{courseId}");
    public Task<List<AttendanceSessionSummary>> GetSessionsAsync() => client.GetAsync<List<AttendanceSessionSummary>>(Endpoint + "sessions");
    public Task<AttendanceSessionDetail> GetAsync(Guid id) => client.GetAsync<AttendanceSessionDetail>($"{Endpoint}sessions/{id}");
    public Task<AttendanceSessionDetail> CreateAsync(AttendanceCreateRequest request) => client.PostAsync<AttendanceSessionDetail>(Endpoint + "sessions", request);
    public Task<AttendanceSessionDetail> UpdateAsync(Guid id, AttendanceUpdateRequest request) => client.PutAsync<AttendanceSessionDetail>($"{Endpoint}sessions/{id}", request);
    public Task<List<AttendanceReportRow>> GetReportAsync(Guid courseId) => client.GetAsync<List<AttendanceReportRow>>($"{Endpoint}reports/{courseId}");
}
