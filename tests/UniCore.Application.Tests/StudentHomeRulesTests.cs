using UniCore.Application.Students;

namespace UniCore.Application.Tests;

public sealed class StudentHomeRulesTests
{
    private readonly StudentTerm _term = new(Guid.NewGuid(), "ENG", "Engineering", "CSE", "Computing", "BSC", "BSc in CSE", 7);

    [Fact]
    public void MatchesBothNamesAndCodes()
        => Assert.Equal<Guid?>(_term.Id, StudentHomeRules.Resolve([_term], "Engineering", "cse", "BSc in CSE", "7th"));

    [Fact]
    public void WrongTermOrProgramDoesNotShowOtherCourses()
    {
        Assert.Null(StudentHomeRules.Resolve([_term], "ENG", "CSE", "BSC", "8"));
        Assert.Null(StudentHomeRules.Resolve([_term], "ENG", "CSE", "Other", "7"));
        Assert.Null(StudentHomeRules.Resolve([_term], "Other", "CSE", "BSC", "7"));
    }

    [Fact]
    public void AmbiguousLabelsDoNotMergePrograms()
        => Assert.Null(StudentHomeRules.Resolve([_term, _term with { Id = Guid.NewGuid() }], null, "CSE", "BSC", "7"));

    [Fact]
    public void LateCountsAndExcusedIsExcluded()
        => Assert.Equal(new StudentPresence(1, 1, 1, 1, 66.67m),
            StudentHomeRules.Summarize(["Present", "Absent", "Late", "Excused"]));

    [Fact]
    public void MissingOrOnlyExcusedHasNoPercentage()
    {
        Assert.Null(StudentHomeRules.Summarize([]).Percentage);
        Assert.Null(StudentHomeRules.Summarize(["Excused"]).Percentage);
        Assert.Equal<decimal?>(0m, StudentHomeRules.Summarize(["Absent"]).Percentage);
    }
}
