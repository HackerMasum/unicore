namespace UniCore.Application.Attendance;

public sealed class TeacherAttendanceScope
{
    public Guid TeacherId { get; }
    private readonly HashSet<Guid> _courses;

    public TeacherAttendanceScope(Guid teacherId, IEnumerable<Guid> courses)
    {
        if (teacherId == Guid.Empty) throw new ArgumentException("Missing teacher.");
        TeacherId = teacherId;
        _courses = courses.Where(id => id != Guid.Empty).ToHashSet();
    }

    public bool Allows(Guid courseId) => _courses.Contains(courseId);
    public bool Owns(Guid teacherId, Guid courseId) => teacherId == TeacherId && Allows(courseId);

    public AttendanceCourseOption[] Options(IEnumerable<AttendanceCourseOption> all)
        => all.Where(x => Allows(x.Id))
            .Select(x => x with { Teachers = x.Teachers.Where(t => t.Id == TeacherId).ToArray() })
            .Where(x => x.Teachers.Count == 1).ToArray();
}
