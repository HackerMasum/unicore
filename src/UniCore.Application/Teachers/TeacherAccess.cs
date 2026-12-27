namespace UniCore.Application.Teachers;

public static class TeacherAccess
{
    public static bool Eligible(bool active, bool locked, IList<string> roles)
        => active && !locked && roles.Count == 1 && roles[0] == "Teacher";

    public static bool Matches(Guid? linkedId, Guid assignedId, bool activeCourse)
        => linkedId.HasValue && linkedId.Value != Guid.Empty &&
           linkedId.Value == assignedId && activeCourse;
}
