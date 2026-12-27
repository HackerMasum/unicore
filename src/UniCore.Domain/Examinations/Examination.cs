namespace UniCore.Domain.Examinations;
public sealed class Examination
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public string Title { get; set; } = "";
    public string Batch { get; set; } = "";
    public DateOnly ExamDate { get; set; }
    public decimal MaximumMarks { get; set; }
    public bool IsPublished { get; set; }
    public int Revision { get; set; }
}
public sealed class ExaminationMark
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExaminationId { get; set; }
    public Guid StudentId { get; set; }
    public decimal Marks { get; set; }
}