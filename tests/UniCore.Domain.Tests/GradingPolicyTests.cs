using UniCore.Domain.Examinations;
using Xunit;
namespace UniCore.Domain.Tests;
public class GradingPolicyTests
{
    private static GradingPolicy Policy()=>new(){Name="Test",MaximumGpa=5,Rules=new(){new(){LowerLimit=0,UpperLimit=49.99m,LetterGrade="F",GradePoint=0},new(){LowerLimit=50,UpperLimit=100,LetterGrade="P",GradePoint=5,IsPassing=true}}};
    [Fact] public void CustomScaleWorks(){Assert.Equal(5m,Policy().Calculate(25,50).GradePoint);}
    [Fact] public void LowerBoundaryWorks(){Assert.Equal("F",Policy().Calculate(49.99m,100).LetterGrade);}
    [Fact] public void UpperBoundaryWorks(){Assert.Equal("P",Policy().Calculate(100,100).LetterGrade);}
    [Fact] public void RejectsGap(){var p=Policy();p.Rules[1].LowerLimit=51;Assert.Throws<ArgumentException>(()=>p.Validate());}
    [Fact] public void RejectsOverlap(){var p=Policy();p.Rules[0].UpperLimit=50;Assert.Throws<ArgumentException>(()=>p.Validate());}
    [Fact] public void RejectsExcessPoints(){var p=Policy();p.Rules[1].GradePoint=6;Assert.Throws<ArgumentException>(()=>p.Validate());}
    [Fact] public void RejectsInvalidMarks(){Assert.Throws<ArgumentException>(()=>Policy().Calculate(101,100));}
    [Fact] public void RejectsIncompleteCoverage(){var p=Policy();p.Rules[1].UpperLimit=99;Assert.Throws<ArgumentException>(()=>p.Validate());}
}