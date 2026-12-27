using System;
using System.Collections.Generic;
using System.Linq;

namespace UniCore.Domain.Examinations;

public sealed record GpaCourse(Guid CourseId, int Term, decimal Credits, decimal Point, bool Passed, decimal Scale);
public sealed record GpaSummary(decimal Attempted, decimal Earned, decimal QualityPoints, decimal Average, decimal Scale);

public static class GpaEngine
{
    // Supply one final result per course for a single student and program.
    public static GpaSummary Calculate(IEnumerable<GpaCourse> source)
    {
        var rows = source.ToArray();
        if (rows.Length == 0) throw new ArgumentException("Choose a published result.");
        if (rows.Select(x => x.CourseId).Distinct().Count() != rows.Length)
            throw new ArgumentException("Select only one final result per course.");
        var scale = rows[0].Scale;
        if (scale <= 0 || rows.Any(x => x.Scale != scale))
            throw new ArgumentException("Use one GPA scale.");
        if (rows.Any(x => x.CourseId == Guid.Empty || x.Term < 1 || x.Credits <= 0 ||
                          x.Point < 0 || x.Point > scale))
            throw new ArgumentException("Invalid course, term, credits or grade point.");
        var attempted = rows.Sum(x => x.Credits);
        var points = rows.Sum(x => x.Credits * x.Point);
        return new(attempted, rows.Where(x => x.Passed).Sum(x => x.Credits),
            points, decimal.Round(points / attempted, 2, MidpointRounding.AwayFromZero), scale);
    }
}
