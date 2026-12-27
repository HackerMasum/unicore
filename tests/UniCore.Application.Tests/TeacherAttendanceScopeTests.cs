using UniCore.Application.Attendance;

namespace UniCore.Application.Tests;

public sealed class TeacherAttendanceScopeTests
{
    private readonly Guid _me = Guid.NewGuid();
    private readonly Guid _mine = Guid.NewGuid();

    [Fact]
    public void OnlyOwnSessionsOnAssignedCoursesAreAllowed()
    {
        var scope = new TeacherAttendanceScope(_me, [_mine, Guid.Empty]);
        Assert.True(scope.Owns(_me, _mine));
        Assert.False(scope.Owns(Guid.NewGuid(), _mine));
        Assert.False(scope.Owns(_me, Guid.NewGuid()));
        Assert.False(scope.Allows(Guid.Empty));
    }

    [Fact]
    public void MissingLinkOrRemovedAssignmentCannotGrantAccess()
    {
        Assert.Throws<ArgumentException>(() => new TeacherAttendanceScope(Guid.Empty, [_mine]));
        Assert.False(new TeacherAttendanceScope(_me, []).Owns(_me, _mine));
    }

    [Fact]
    public void OptionsHideOtherCoursesAndCoTeachers()
    {
        AttendanceCourseOption Make(Guid id) => new(id, "X", "Course", Guid.NewGuid(), "D",
            Guid.NewGuid(), "P", Guid.NewGuid(), 1, [new(_me, "Me", "1"), new(Guid.NewGuid(), "Other", "2")]);
        var scope = new TeacherAttendanceScope(_me, [_mine]);
        var only = Assert.Single(scope.Options([Make(_mine), Make(Guid.NewGuid())]));
        Assert.Equal(_mine, only.Id);
        Assert.Equal(_me, Assert.Single(only.Teachers).Id);
    }
}
