using UniCore.Application.Students;

namespace UniCore.Application.Tests;

public sealed class StudentGpaPreviewTests
{
    private readonly Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();

    [Fact]
    public void NoResultsIsPendingNotZero()
    {
        var p = StudentGpaPreview.Build(1, [new(a,1,3)], []);
        Assert.Null(p.Cumulative);
        Assert.Null(Assert.Single(p.Terms).Gpa);
    }

    [Fact]
    public void UsesWeightedPointsAcrossSemestersAndCountsFailures()
    {
        var p = StudentGpaPreview.Build(2, [new(a,1,3),new(b,1,1),new(c,2,2)],
            [new(a,4,true,4),new(b,2,true,4),new(c,0,false,4)]);
        Assert.Equal(3.5m, p.Terms[0].Gpa!.Average);
        Assert.Equal(0m, p.Terms[1].Gpa!.Average);
        Assert.Equal(2.33m, p.Cumulative!.Average);
        Assert.Equal(4m, p.Cumulative.Earned);
        Assert.Equal(6m, p.Cumulative.Attempted);
        Assert.Equal(2, p.Through);
    }

    [Fact]
    public void LaterTermIsIndependentButCannotBridgeMissingSemester()
    {
        var p = StudentGpaPreview.Build(3, [new(a,1,3),new(c,3,3)], [new(a,3,true,4),new(c,4,true,4)]);
        Assert.Equal(1, p.Through);
        Assert.Equal(4m, p.Terms[2].Gpa!.Average);
    }

    [Fact]
    public void MultipleAttemptsAreNotSilentlySelected()
    {
        var p = StudentGpaPreview.Build(1, [new(a,1,3)], [new(a,2,true,4),new(a,4,true,4)]);
        Assert.Null(p.Cumulative);
        Assert.Null(p.Terms[0].Gpa);
    }

    [Fact]
    public void DoesNotCombineDifferentScales()
    {
        var p = StudentGpaPreview.Build(2, [new(a,1,3),new(b,2,3)], [new(a,3,true,4),new(b,5,true,5)]);
        Assert.Equal(1, p.Through);
        Assert.Equal(3m, p.Cumulative!.Average);
        var mixed = StudentGpaPreview.Build(1, [new(a,1,3),new(b,1,3)], [new(a,3,true,4),new(b,5,true,5)]);
        Assert.Null(mixed.Cumulative);
    }

    [Fact]
    public void IgnoresFutureNoncreditAndUnrelatedResults()
    {
        var p = StudentGpaPreview.Build(1, [new(a,1,3),new(b,1,0),new(c,2,4)],
            [new(a,3,true,4),new(c,4,true,4),new(Guid.NewGuid(),0,false,4)]);
        Assert.Equal(3m, p.Cumulative!.Average);
        Assert.Single(p.Terms);
    }

    [Fact]
    public void PartialCourseSetCannotProduceAverage()
    {
        var p = StudentGpaPreview.Build(1, [new(a,1,3),new(b,1,2)], [new(a,4,true,4)]);
        Assert.Null(p.Cumulative);
        Assert.Equal(1, p.Terms[0].Available);
    }
}
