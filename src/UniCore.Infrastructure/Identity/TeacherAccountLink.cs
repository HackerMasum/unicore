namespace UniCore.Infrastructure.Identity;

public sealed class TeacherAccountLink
{
    public Guid UserId { get; set; }
    public Guid TeacherId { get; set; }
    public Guid LinkedBy { get; set; }
    public DateTime LinkedUtc { get; set; }
}
