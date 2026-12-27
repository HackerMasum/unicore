using UniCore.Domain.Examinations;

namespace UniCore.Application.Students;

public sealed record CreditRequirement(Guid CourseId, int Term, decimal Credits);
public sealed record PublishedPoint(Guid CourseId, decimal Point, bool Passed, decimal Scale);
public sealed record TermPreview(int Semester, int Required, int Available, string State, GpaSummary? Gpa);
public sealed record StudentGpaPreview(int Through, GpaSummary? Cumulative, TermPreview[] Terms)
{
    public static StudentGpaPreview Build(int current, IEnumerable<CreditRequirement> catalog,
        IEnumerable<PublishedPoint> scores)
    {
        if (current < 1) return new(0, null, []);
        var requirements = catalog.Where(c => c.Credits > 0 && c.Term > 0 && c.Term <= current).ToLookup(c => c.Term);
        var published = scores.ToLookup(x => x.CourseId);
        var terms = new List<TermPreview>();
        var combined = new List<GpaCourse>();
        GpaSummary? cumulative = null;
        int through = 0;
        for (int semester = 1; semester <= current; semester++)
        {
            var required = requirements[semester].ToArray();
            var rows = new List<GpaCourse>();
            var multiple = false;
            foreach (var course in required)
            {
                var points = published[course.CourseId].ToArray();
                if (points.Length > 1) multiple = true;
                if (points.Length != 1) continue;
                var point = points[0];
                rows.Add(new(course.CourseId, semester, course.Credits, point.Point, point.Passed, point.Scale));
            }
            GpaSummary? gpa = null;
            string state;
            if (required.Length == 0) state = "No active credit courses";
            else if (multiple) state = "Multiple results require review";
            else if (rows.Count != required.Length) state = "Pending";
            else
            {
                try { gpa = GpaEngine.Calculate(rows); state = "Complete"; }
                catch (ArgumentException) { state = "Check grades or GPA scales"; }
            }
            if (gpa is not null && through == semester - 1)
            {
                if (cumulative is null || cumulative.Scale == gpa.Scale)
                {
                    combined.AddRange(rows);
                    cumulative = GpaEngine.Calculate(combined);
                    through = semester;
                }
                else state = "Different GPA scale";
            }
            terms.Add(new(semester, required.Length, rows.Count, state, gpa));
        }
        return new(through, cumulative, terms.ToArray());
    }
}
