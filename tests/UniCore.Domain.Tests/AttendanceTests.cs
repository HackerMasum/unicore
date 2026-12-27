using System;
using UniCore.Domain.Attendance;
using Xunit;

namespace UniCore.Domain.Tests;

public sealed class AttendanceTests
{
    [Fact]
    public void CreatesSessionWithRevisionOne()
    {
        var date = new DateOnly(2025, 1, 1);
        var course = Guid.NewGuid(); var teacher = Guid.NewGuid();
        var session = new AttendanceSession(course, teacher, date, 2, "  Class notes  ");
        Assert.Equal(course, session.CourseId);
        Assert.Equal(teacher, session.TeacherId);
        Assert.Equal(date, session.ClassDate);
        Assert.Equal(2, session.Period);
        Assert.Equal("Class notes", session.Notes);
        Assert.Equal(1, session.Revision);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void RejectsInvalidPeriod(int period)
        => Assert.Throws<ArgumentException>(() => new AttendanceSession(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2025, 1, 1), period, null));

    [Fact]
    public void RejectsFutureDate()
        => Assert.Throws<ArgumentException>(() => new AttendanceSession(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today.AddDays(1)), 1, null));

    [Fact]
    public void RejectsMissingTeacher()
        => Assert.Throws<ArgumentException>(() => new AttendanceSession(Guid.NewGuid(), Guid.Empty, new DateOnly(2025, 1, 1), 1, null));

    [Theory]
    [InlineData("Present")]
    [InlineData("Absent")]
    [InlineData("Late")]
    [InlineData("Excused")]
    public void AcceptsValidMarks(string status)
        => Assert.Equal(status, new AttendanceMark(Guid.NewGuid(), Guid.NewGuid(), status).Status);

    [Theory]
    [InlineData("")]
    [InlineData("Unknown")]
    public void RejectsInvalidMarks(string status)
        => Assert.Throws<ArgumentException>(() => new AttendanceMark(Guid.NewGuid(), Guid.NewGuid(), status));

    [Fact]
    public void RejectsDuplicateRosterMarks()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => AttendanceRules.ValidateRoster([a, b], [(a, "Present"), (a, "Absent")]));
    }

    [Fact]
    public void RejectsMissingRosterMarks()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => AttendanceRules.ValidateRoster([a, b], [(a, "Present")]));
    }

    [Fact]
    public void RejectsStudentOutsideRoster()
    {
        var student = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => AttendanceRules.ValidateRoster([student], [(Guid.NewGuid(), "Present")]));
    }

    [Fact]
    public void RejectsEmptyRoster()
        => Assert.Throws<ArgumentException>(() => AttendanceRules.ValidateRoster([], []));

    [Fact]
    public void AcceptsCompleteRoster()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        AttendanceRules.ValidateRoster([a, b], [(a, "Present"), (b, "Late")]);
    }

    [Fact]
    public void CorrectionIncrementsRevision()
    {
        var session = new AttendanceSession(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2025, 1, 1), 1, null);
        session.Correct("Corrected");
        Assert.Equal(2, session.Revision);
        Assert.Equal("Corrected", session.Notes);
        Assert.Throws<ArgumentException>(() => session.Correct(new string('x', 501)));
        Assert.Equal(2, session.Revision);
    }

    [Theory]
    [InlineData("7")]
    [InlineData("7th")]
    [InlineData("Semester 7")]
    [InlineData("S07")]
    public void RecognizesLegacySemesterLabels(string label)
        => Assert.True(AttendanceRules.SemesterMatches(label, 7));

    [Theory]
    [InlineData("Semester 17")]
    [InlineData("unknown")]
    public void DoesNotMatchOtherSemester(string label)
        => Assert.False(AttendanceRules.SemesterMatches(label, 7));

    [Fact]
    public void RecognizesDepartmentCodeOrName()
    {
        Assert.True(AttendanceRules.LabelMatches(" cse ", "CSE", "Computer Science and Engineering"));
        Assert.True(AttendanceRules.LabelMatches("Computer Science and Engineering", "CSE", "Computer Science and Engineering"));
        Assert.False(AttendanceRules.LabelMatches("EEE", "CSE", "Computer Science and Engineering"));
    }

    [Fact]
    public void PercentageCountsLateAsAttended()
        => Assert.Equal(75m, AttendanceRules.Percentage(2, 1, 1));

    [Fact]
    public void PercentageIsUndefinedWithoutNonExcusedMarks()
        => Assert.Null(AttendanceRules.Percentage(0, 0, 0));
}
