using Microsoft.EntityFrameworkCore;
using Npgsql;
using UniCore.Application.Attendance;
using UniCore.Domain.Academic;
using UniCore.Domain.Attendance;
using UniCore.Domain.Students;
using UniCore.Domain.Teachers;
using AcademicProgram = UniCore.Domain.Academic.Program;

namespace UniCore.Infrastructure.Persistence.Queries;

public sealed class AttendanceService(UniCoreDbContext db) : IAttendanceService
{
    private TeacherAttendanceScope? _scope;

    public static AttendanceService ForTeacher(UniCoreDbContext context, TeacherAttendanceScope scope)
        => new(context) { _scope = scope ?? throw new ArgumentNullException(nameof(scope)) };

    private void CheckCourse(Guid courseId)
    {
        if (_scope is not null && !_scope.Allows(courseId)) throw new UnauthorizedAccessException();
    }

    private void CheckSession(AttendanceSession session)
    {
        if (_scope is not null && !_scope.Owns(session.TeacherId, session.CourseId))
            throw new UnauthorizedAccessException();
    }

    public async Task<IReadOnlyList<AttendanceCourseOption>> GetOptionsAsync(CancellationToken ct)
    {
        var options = await (
            from course in db.Set<Course>().AsNoTracking()
            join sem in db.Set<Semester>() on course.ParentId equals sem.Id
            join program in db.Set<AcademicProgram>() on sem.ParentId equals program.Id
            join department in db.Set<Department>() on program.ParentId equals department.Id
            where course.IsActive && sem.IsActive && program.IsActive && department.IsActive
            orderby department.Code, program.Code, sem.SemesterNumber, course.Code
            select new { course.Id, course.Code, course.Name, DepartmentId = department.Id, Department = department.Name,
                ProgramId = program.Id, Program = program.Name, SemesterId = sem.Id, sem.SemesterNumber }).ToListAsync(ct);
        var links = await (
            from assignment in db.Set<TeacherCourseAssignment>().AsNoTracking()
            join teacher in db.Set<Teacher>() on assignment.TeacherId equals teacher.Id
            where teacher.Status == "Active"
            orderby teacher.FullName
            select new { assignment.CourseId, Teacher = new AttendanceTeacherOption(teacher.Id, teacher.FullName, teacher.EmployeeNumber) }).ToListAsync(ct);
        var lookup = links.ToLookup(x => x.CourseId, x => x.Teacher);
        var result = options.Select(x => new AttendanceCourseOption(x.Id, x.Code, x.Name, x.DepartmentId, x.Department,
            x.ProgramId, x.Program, x.SemesterId, x.SemesterNumber, lookup[x.Id].ToArray())).ToArray();
        return _scope?.Options(result) ?? result;
    }

    public async Task<AttendanceRoster> GetRosterAsync(Guid courseId, CancellationToken ct)
    {
        CheckCourse(courseId);
        var path = await (
            from course in db.Set<Course>().AsNoTracking()
            join sem in db.Set<Semester>() on course.ParentId equals sem.Id
            join program in db.Set<AcademicProgram>() on sem.ParentId equals program.Id
            join department in db.Set<Department>() on program.ParentId equals department.Id
            where course.Id == courseId && course.IsActive && sem.IsActive && program.IsActive && department.IsActive
            select new { DepartmentId = department.Id, DepartmentCode = department.Code, DepartmentName = department.Name,
                ProgramCode = program.Code, ProgramName = program.Name, sem.SemesterNumber }).SingleOrDefaultAsync(ct)
            ?? throw new ArgumentException("Select an active course.");
        var programCount = await db.Set<AcademicProgram>().CountAsync(x => x.ParentId == path.DepartmentId, ct);
        var students = await db.Students.AsNoTracking().Where(x => x.Status == "Active")
            .Select(x => new { x.Id, x.StudentNumber, x.FirstName, x.LastName, x.Department, x.Program, x.Semester, x.Batch, x.Section })
            .ToListAsync(ct);
        var matched = students.Where(s => AttendanceRules.LabelMatches(s.Department, path.DepartmentCode, path.DepartmentName) &&
            AttendanceRules.SemesterMatches(s.Semester, path.SemesterNumber)).ToArray();
        var classRows = matched.Select(s => new AttendanceStudent(s.Id, s.StudentNumber, s.FirstName + " " + s.LastName,
            s.Batch, s.Section, !AttendanceRules.LabelMatches(s.Program, path.ProgramCode, path.ProgramName))).ToArray();
        // The single-program fallback is explicitly shown to the operator in the roster preview.
        var roster = classRows.Where(x => !x.LegacyProgramLabel || programCount == 1)
            .OrderBy(x => x.StudentNumber, StringComparer.OrdinalIgnoreCase).ToArray();
        if (_scope is not null && roster.Any(x => x.LegacyProgramLabel))
            throw new AttendanceConflictException("Student program labels need administrator review before attendance.");
        return new(courseId, roster, roster.Count(x => x.LegacyProgramLabel), classRows.Length - roster.Length);
    }

    public async Task<IReadOnlyList<AttendanceSessionSummary>> GetSessionsAsync(CancellationToken ct)
    {
        var query = db.Set<AttendanceSession>().AsNoTracking();
        if (_scope is { } ownerScope)
            query = query.Where(x => x.TeacherId == ownerScope.TeacherId);
        var sessions = await query.OrderByDescending(x => x.ClassDate).ThenByDescending(x => x.Period).ToListAsync(ct);
        if (_scope is { } filter)
            sessions = sessions.Where(s => filter.Owns(s.TeacherId, s.CourseId)).ToList();
        var ids = sessions.Select(s => s.Id).ToArray();
        var marks = await db.Set<AttendanceMark>().AsNoTracking().Where(m => ids.Contains(m.SessionId)).ToListAsync(ct);
        var grouped = marks.ToLookup(x => x.SessionId);
        var courses = await db.Set<Course>().AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        var teachers = await db.Set<Teacher>().AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        return sessions.Select(s => Summary(s, courses[s.CourseId], teachers[s.TeacherId], grouped[s.Id])).ToArray();
    }

    public async Task<AttendanceSessionDetail> GetAsync(Guid id, CancellationToken ct)
    {
        var session = await db.Set<AttendanceSession>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new KeyNotFoundException("Attendance session not found.");
        CheckSession(session);
        var course = await db.Set<Course>().AsNoTracking().SingleAsync(x => x.Id == session.CourseId, ct);
        var teacher = await db.Set<Teacher>().AsNoTracking().SingleAsync(x => x.Id == session.TeacherId, ct);
        var marks = await db.Set<AttendanceMark>().AsNoTracking().Where(x => x.SessionId == id).ToListAsync(ct);
        var studentIds = marks.Select(m => m.StudentId).ToArray();
        var people = await db.Students.AsNoTracking().Where(x => studentIds.Contains(x.Id))
            .Select(x => new { x.Id, x.StudentNumber, x.FirstName, x.LastName }).ToListAsync(ct);
        var map = people.ToDictionary(x => x.Id);
        return new(Summary(session, course, teacher, marks), marks.Select(m =>
        {
            var person = map[m.StudentId];
            return new AttendanceMarkedStudent(m.StudentId, person.StudentNumber, person.FirstName + " " + person.LastName, m.Status);
        }).OrderBy(x => x.StudentNumber, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    public async Task<AttendanceSessionDetail> CreateAsync(AttendanceCreateRequest request, CancellationToken ct)
    {
        if (_scope is not null && !_scope.Owns(request.TeacherId, request.CourseId))
            throw new UnauthorizedAccessException();
        AttendanceRules.ValidateSession(request.CourseId, request.TeacherId, request.ClassDate, request.Period);
        if (request.Marks is null || request.Marks.Any(x => x is null)) throw new ArgumentException("Marks are required.");
        var assigned = await db.Set<TeacherCourseAssignment>().AnyAsync(x => x.CourseId == request.CourseId && x.TeacherId == request.TeacherId, ct)
            && await db.Set<Teacher>().AnyAsync(x => x.Id == request.TeacherId && x.Status == "Active", ct);
        if (!assigned) throw new ArgumentException("Select an active teacher assigned to this course.");
        if (await db.Set<AttendanceSession>().AnyAsync(x => x.CourseId == request.CourseId && x.ClassDate == request.ClassDate && x.Period == request.Period, ct))
            throw new AttendanceConflictException("Attendance already exists for this course, date and period. Edit the existing session.");
        var roster = await GetRosterAsync(request.CourseId, ct);
        AttendanceRules.ValidateRoster(roster.Students.Select(x => x.Id), request.Marks.Select(x => (x.StudentId, x.Status)));
        var session = new AttendanceSession(request.CourseId, request.TeacherId, request.ClassDate, request.Period, request.Notes);
        db.Set<AttendanceSession>().Add(session);
        db.Set<AttendanceMark>().AddRange(request.Marks.Select(x => new AttendanceMark(session.Id, x.StudentId, x.Status)));
        await SaveAsync(ct);
        return await GetAsync(session.Id, ct);
    }

    public async Task<AttendanceSessionDetail> UpdateAsync(Guid id, AttendanceUpdateRequest request, CancellationToken ct)
    {
        var session = await db.Set<AttendanceSession>().FindAsync(new object?[] { id }, ct)
            ?? throw new KeyNotFoundException("Attendance session not found.");
        CheckSession(session);
        if (request.Revision != session.Revision)
            throw new AttendanceConflictException("This attendance register has changed. Reopen it before saving.");
        if (request.Marks is null || request.Marks.Any(x => x is null)) throw new ArgumentException("Marks are required.");
        var marks = await db.Set<AttendanceMark>().Where(x => x.SessionId == id).ToListAsync(ct);
        AttendanceRules.ValidateRoster(marks.Select(x => x.StudentId), request.Marks.Select(x => (x.StudentId, x.Status)));
        session.Correct(request.Notes);
        var byId = request.Marks.ToDictionary(x => x.StudentId, x => x.Status);
        foreach (var mark in marks) mark.Correct(byId[mark.StudentId]);
        await SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<IReadOnlyList<AttendanceReportRow>> GetReportAsync(Guid courseId, CancellationToken ct)
    {
        CheckCourse(courseId);
        var owner = _scope?.TeacherId;
        if (!await db.Set<Course>().AnyAsync(x => x.Id == courseId, ct))
            throw new KeyNotFoundException("Course not found.");
        var rows = await (
            from mark in db.Set<AttendanceMark>().AsNoTracking()
            join session in db.Set<AttendanceSession>() on mark.SessionId equals session.Id
            join student in db.Students on mark.StudentId equals student.Id
            where session.CourseId == courseId && (owner == null || session.TeacherId == owner)
            select new { student.Id, student.StudentNumber, student.FirstName, student.LastName, mark.Status }).ToListAsync(ct);
        return rows.GroupBy(x => new { x.Id, x.StudentNumber, x.FirstName, x.LastName }).Select(group =>
        {
            var p = group.Count(x => x.Status == "Present"); var a = group.Count(x => x.Status == "Absent");
            var l = group.Count(x => x.Status == "Late"); var e = group.Count(x => x.Status == "Excused");
            return new AttendanceReportRow(group.Key.Id, group.Key.StudentNumber, group.Key.FirstName + " " + group.Key.LastName,
                p, a, l, e, AttendanceRules.Percentage(p, a, l));
        }).OrderBy(x => x.StudentNumber, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static AttendanceSessionSummary Summary(AttendanceSession s, Course c, Teacher t, IEnumerable<AttendanceMark> source)
    {
        var marks = source.ToArray();
        return new(s.Id, s.CourseId, s.TeacherId, c.Code, c.Name, t.FullName, s.ClassDate, s.Period,
            marks.Count(x => x.Status == "Present"), marks.Count(x => x.Status == "Absent"),
            marks.Count(x => x.Status == "Late"), marks.Count(x => x.Status == "Excused"), s.Revision, s.Notes);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        { throw new AttendanceConflictException("This attendance register has changed. Reopen it before saving."); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            pg.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation)
        { throw new AttendanceConflictException("Attendance already exists or a related record changed. Reload the class and try again."); }
    }
}
