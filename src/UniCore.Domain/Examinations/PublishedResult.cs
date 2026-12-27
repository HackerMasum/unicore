namespace UniCore.Domain.Examinations;
public sealed class PublishedResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExaminationId { get; set; }
    public Guid PolicyId { get; set; }
    public int Revision { get; set; }
    public DateTime PublishedUtc { get; set; }
    public string PublishedBy { get; set; } = "";
    public string SnapshotJson { get; set; } = "";
}