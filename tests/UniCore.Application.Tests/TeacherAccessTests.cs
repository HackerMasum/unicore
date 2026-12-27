using UniCore.Application.Teachers;

namespace UniCore.Application.Tests;

public sealed class TeacherAccessTests
{
    [Fact]
    public void OnlyActiveUnlockedTeacherAccountsQualify()
    {
        Assert.True(TeacherAccess.Eligible(true, false, ["Teacher"]));
        Assert.False(TeacherAccess.Eligible(false, false, ["Teacher"]));
        Assert.False(TeacherAccess.Eligible(true, true, ["Teacher"]));
        Assert.False(TeacherAccess.Eligible(true, false, ["Student"]));
        Assert.False(TeacherAccess.Eligible(true, false, ["Teacher", "Admin"]));
        Assert.False(TeacherAccess.Eligible(true, false, []));
    }

    [Fact]
    public void OnlyOwnActiveCoursesQualify()
    {
        var teacher = Guid.NewGuid();
        Assert.True(TeacherAccess.Matches(teacher, teacher, true));
        Assert.False(TeacherAccess.Matches(null, teacher, true));
        Assert.False(TeacherAccess.Matches(Guid.Empty, Guid.Empty, true));
        Assert.False(TeacherAccess.Matches(teacher, Guid.NewGuid(), true));
        Assert.False(TeacherAccess.Matches(teacher, teacher, false));
    }
}
