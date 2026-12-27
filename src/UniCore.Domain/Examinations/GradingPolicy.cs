namespace UniCore.Domain.Examinations;
public sealed class GradingPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public decimal MaximumGpa { get; set; }
    public Guid? PreviousVersionId { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "";
    public List<GradingRule> Rules { get; set; } = new();
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(Name) || Name.Length>120 || MaximumGpa<=0 || MaximumGpa>100 || decimal.Round(MaximumGpa,2)!=MaximumGpa) throw new ArgumentException("Invalid policy name or GPA scale.");
        if(Rules.Count==0 || Rules.Count>100) throw new ArgumentException("Invalid rule count.");
        var ordered=Rules.OrderBy(r=>r.LowerLimit).ToArray();
        decimal next=0;
        foreach(var r in ordered){
            if(r.LowerLimit!=next || r.UpperLimit<r.LowerLimit || r.UpperLimit>100 || decimal.Round(r.LowerLimit,2)!=r.LowerLimit || decimal.Round(r.UpperLimit,2)!=r.UpperLimit || r.GradePoint<0 || r.GradePoint>MaximumGpa || decimal.Round(r.GradePoint,2)!=r.GradePoint || string.IsNullOrWhiteSpace(r.LetterGrade) || r.LetterGrade.Length>16) throw new ArgumentException("Invalid grade range, overlap, gap or grade point.");
            next=r.UpperLimit+0.01m;
        }
        if(next!=100.01m || Rules.Select(r=>r.LetterGrade.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Rules.Count) throw new ArgumentException("Rules must cover 0 to 100 with unique grades.");
    }
    public GradingRule Calculate(decimal marks, decimal maximumMarks)
    {
        Validate();
        if(maximumMarks<=0 || marks<0 || marks>maximumMarks) throw new ArgumentException("Invalid marks.");
        var percentage=decimal.Round(marks/maximumMarks*100,2,MidpointRounding.AwayFromZero);
        return Rules.Single(r=>percentage>=r.LowerLimit && percentage<=r.UpperLimit);
    }
}
public sealed class GradingRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GradingPolicyId { get; set; }
    public decimal LowerLimit { get; set; }
    public decimal UpperLimit { get; set; }
    public string LetterGrade { get; set; } = "";
    public decimal GradePoint { get; set; }
    public bool IsPassing { get; set; }
}