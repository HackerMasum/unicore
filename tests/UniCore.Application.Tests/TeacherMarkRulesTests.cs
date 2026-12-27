using UniCore.Application.Attendance;
using UniCore.Application.Teachers;

namespace UniCore.Application.Tests;

public sealed class TeacherMarkRulesTests
{
    private readonly Guid _id = Guid.NewGuid();

    [Fact]
    public void OnlySoleAssignedTeacherQualifies()
    {
        var me = new AttendanceTeacherOption(_id, "First", "A");
        var other = new AttendanceTeacherOption(Guid.NewGuid(), "Second", "B");
        var c = new AttendanceCourseOption(Guid.NewGuid(), "C", "Course", Guid.NewGuid(), "D",
            Guid.NewGuid(), "P", Guid.NewGuid(), 1, [me]);
        Assert.True(TeacherMarkRules.Assigned(c, _id));
        Assert.False(TeacherMarkRules.Assigned(c, other.Id));
        Assert.False(TeacherMarkRules.Assigned(c with { Teachers = [me, other] }, _id));
        Assert.False(TeacherMarkRules.Assigned(c with { Teachers = [] }, _id));
    }

    [Fact]
    public void BatchMustMatchVerifiedProgram()
    {
        var row = new AttendanceStudent(_id, "1", "Demo", "A", null, false);
        Assert.True(TeacherMarkRules.Eligible(row, "a"));
        Assert.False(TeacherMarkRules.Eligible(row, "B"));
        Assert.False(TeacherMarkRules.Eligible(row with { LegacyProgramLabel = true }, "A"));
    }

    [Fact]
    public void PublishedOrStaleIsLocked()
    {
        Assert.True(TeacherMarkRules.Editable(false, 1, 1));
        Assert.False(TeacherMarkRules.Editable(true, 1, 1));
        Assert.False(TeacherMarkRules.Editable(false, 2, 1));
        Assert.False(TeacherMarkRules.Editable(false, 0, null));
    }

    [Fact]
    public void ScoreLimitsAndPrecision()
    {
        var ids = new HashSet<Guid> { _id };
        foreach (decimal x in new[] { 0m, 8.25m, 10m })
            Assert.True(TeacherMarkRules.Valid([new(_id, x)], 10, ids));
        foreach (decimal? x in new decimal?[] { null, -1m, 10.01m, 5.123m })
            Assert.False(TeacherMarkRules.Valid([new(_id, x)], 10, ids));
    }

    [Fact]
    public void RejectEmptyDuplicateAndOutsideRoster()
    {
        var ids = new HashSet<Guid> { _id, Guid.NewGuid() };
        Assert.False(TeacherMarkRules.Valid([], 10, ids));
        Assert.False(TeacherMarkRules.Valid([new(_id, 1), new(_id, 2)], 10, ids));
        Assert.False(TeacherMarkRules.Valid([new(Guid.NewGuid(), 1)], 10, ids));
    }
}
