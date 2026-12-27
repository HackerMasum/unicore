using System;
using UniCore.Domain.Examinations;
using Xunit;

namespace UniCore.Domain.Tests;

public sealed class GpaEngineTests
{
    private static GpaCourse Row(decimal credits, decimal point) =>
        new(Guid.NewGuid(), 1, credits, point, true, 4m);

    [Fact] public void FractionalCreditsAreWeighted()
    {
        var s = GpaEngine.Calculate(new[]{Row(3,4), Row(1.5m,3)});
        Assert.Equal(3.67m, s.Average);
        Assert.Equal(16.5m, s.QualityPoints);
    }
    [Fact] public void FailedCreditIsAttemptedOnly()
    {
        var s = GpaEngine.Calculate(new[]{Row(3,4), Row(1,0) with { Passed=false }});
        Assert.Equal(4m,s.Attempted);
        Assert.Equal(3m,s.Earned);
        Assert.Equal(3m,s.Average);
    }
    [Fact] public void CumulativeUsesRawPointsAcrossTerms()
    {
        Assert.Equal(3.25m,GpaEngine.Calculate(new[]{Row(3,3),Row(1,4) with {Term=2}}).Average);
    }
    [Fact] public void RoundsHalfUp() =>
        Assert.Equal(3.13m,GpaEngine.Calculate(new[]{Row(1,3),Row(1,3.25m)}).Average);
    [Fact] public void RejectsDuplicates()
    {
        var a=Row(3,4);
        Assert.Throws<ArgumentException>(()=>GpaEngine.Calculate(new[]{a,a}));
    }
    [Fact] public void RejectsMixedScales() =>
        Assert.Throws<ArgumentException>(()=>GpaEngine.Calculate(new[]{Row(3,4),Row(2,4) with {Scale=5}}));
    [Fact] public void RejectsEmpty() =>
        Assert.Throws<ArgumentException>(()=>GpaEngine.Calculate(Array.Empty<GpaCourse>()));
    [Theory]
    [InlineData(0,3)]
    [InlineData(1,-1)]
    [InlineData(1,5)]
    public void RejectsInvalidValues(int credits,int point) =>
        Assert.Throws<ArgumentException>(()=>GpaEngine.Calculate(new[]{Row(credits,point)}));
}
