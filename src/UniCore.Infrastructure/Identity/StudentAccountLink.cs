namespace UniCore.Infrastructure.Identity;

public sealed class StudentAccountLink
{
    public Guid UserId { get; set; }
    public Guid StudentId { get; set; }
    public Guid LinkedBy { get; set; }
    public DateTime LinkedUtc { get; set; }
}
