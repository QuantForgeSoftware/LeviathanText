using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

internal static class RegionOutlineRules
{
    internal const int MaxVertices = 256;

    public static void Validate(NativeSurface surface, NativeRegion target, IReadOnlyList<PointD> proposed)
    {
        var outline = OpenRing(proposed);
        if (outline.Count is < 3 or > MaxVertices || outline.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y))
            || !Simple(outline))
            throw Invalid(target, $"Use an outline of 3 to {MaxVertices} distinct vertices with area and no crossing or doubled-back edges.");
        var pixels = outline.Select(p => new PointD(Math.Round(p.X, MidpointRounding.AwayFromZero),
            Math.Round(p.Y, MidpointRounding.AwayFromZero))).ToArray();
        if (!outline.SequenceEqual(pixels) && !Simple(pixels))
            throw Invalid(target, "The outline crosses, collapses or doubles back when rounded to standard PAGE pixels.");

        var prior = OpenRing(target.Polygon);
        foreach (var neighbor in surface.Regions.Where(r => r.Id != target.Id && r.FrameRef == target.FrameRef))
        {
            var boundary = OpenRing(neighbor.Polygon);
            if (boundary.Count < 3) continue;
            if (CoverageChanged(boundary, closed: true, prior, outline, KeepClear)
                || EntersBoundary(outline, boundary) && !EntersBoundary(prior, boundary))
                throw Invalid(target, "The new outline enters another region in this source frame.");
        }
        foreach (var line in surface.Lines.Where(l => l.FrameRef == target.FrameRef))
        {
            var protectedRelation = line.RegionId == target.Id
                ? (Func<Location, Location, bool>)KeepCovered : KeepClear;
            if (CoverageChanged(OpenRing(line.Polygon), closed: true, prior, outline, protectedRelation)
                || CoverageChanged(line.Baseline, closed: false, prior, outline, protectedRelation))
                throw Invalid(target, "The new outline crosses a line mask or baseline, or excludes previously covered line geometry.");
        }
    }

    private enum Location { Outside, Boundary, Inside }

    private static bool KeepClear(Location before, Location after) => before != Location.Inside && after == Location.Inside;
    private static bool KeepCovered(Location before, Location after) => before != Location.Outside && after == Location.Outside;

    // A fixed segment can enter and leave a concave ring between its vertices. Split at both
    // outlines and compare every resulting interval, allowing unchanged legacy intersections.
    private static bool CoverageChanged(IReadOnlyList<PointD> evidence, bool closed, IReadOnlyList<PointD> before,
        IReadOnlyList<PointD> after, Func<Location, Location, bool> changed)
    {
        if (evidence.Any(ChangedAt)) return true;
        foreach (var (a, b) in Edges(evidence, closed))
        {
            if (a == b) continue;
            var cuts = new List<double> { 0, 1 };
            AddCuts(a, b, before, cuts);
            AddCuts(a, b, after, cuts);
            cuts.Sort();
            for (int i = 1; i < cuts.Count; i++)
                if (cuts[i - 1] < cuts[i] && ChangedAt(Along(a, b, (cuts[i - 1] + cuts[i]) / 2))) return true;
        }
        return false;

        bool ChangedAt(PointD point) => changed(Locate(point, before), Locate(point, after));
    }

    private static bool EntersBoundary(IReadOnlyList<PointD> outline, IReadOnlyList<PointD> boundary)
    {
        if (outline.Count < 3) return false;
        // Also catch containment and coincident outlines, neither of which needs a proper crossing.
        bool allOnBoundary = true;
        foreach (var (a, b) in Edges(outline))
        {
            var cuts = new List<double> { 0, 1 };
            AddCuts(a, b, boundary, cuts);
            cuts.Sort();
            for (int i = 1; i < cuts.Count; i++)
            {
                if (cuts[i - 1] == cuts[i]) continue;
                var location = Locate(Along(a, b, (cuts[i - 1] + cuts[i]) / 2), boundary);
                if (location == Location.Inside) return true;
                allOnBoundary &= location == Location.Boundary;
            }
        }
        return allOnBoundary;
    }

    private static void AddCuts(PointD a, PointD b, IReadOnlyList<PointD> outline, List<double> cuts)
    {
        double ax = b.X - a.X, ay = b.Y - a.Y;
        foreach (var (c, d) in Edges(outline))
        {
            double bx = d.X - c.X, by = d.Y - c.Y;
            double ox = c.X - a.X, oy = c.Y - a.Y;
            double denominator = ax * by - ay * bx;
            if (denominator == 0)
            {
                if (Side(a, b, c) != 0) continue;
                bool useX = Math.Abs(ax) >= Math.Abs(ay);
                if (a == b) continue;
                Add(useX ? ox / ax : oy / ay);
                Add(useX ? (d.X - a.X) / ax : (d.Y - a.Y) / ay);
                continue;
            }
            double edgePosition = (ox * ay - oy * ax) / denominator;
            if (edgePosition >= 0 && edgePosition <= 1) Add((ox * by - oy * bx) / denominator);
        }

        void Add(double position) { if (position > 0 && position < 1) cuts.Add(position); }
    }

    private static Location Locate(PointD p, IReadOnlyList<PointD> outline)
    {
        if (outline.Count < 3) return Location.Outside;
        bool inside = false;
        foreach (var (a, b) in Edges(outline))
        {
            if (Side(a, b, p) == 0 && Within(a, b, p)) return Location.Boundary;
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < a.X + (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y))
                inside = !inside;
        }
        return inside ? Location.Inside : Location.Outside;
    }

    private static bool Simple(IReadOnlyList<PointD> ring)
    {
        if (ring.Distinct().Count() != ring.Count) return false;
        double area = 0;
        var edges = Edges(ring).ToArray();
        for (int i = 0; i < edges.Length; i++)
        {
            var (a, b) = edges[i];
            var next = edges[(i + 1) % edges.Length].End;
            area += Turn(ring[0], a, b);
            if (Side(a, b, next) == 0 && (Within(a, b, next) || Within(b, next, a))) return false;
            // The first and last edges share the closing endpoint.
            for (int j = i + 2; j < edges.Length - (i == 0 ? 1 : 0); j++)
                if (Intersects(a, b, edges[j].Start, edges[j].End)) return false;
        }
        return Math.Abs(area) > 1e-8;
    }

    private static bool Intersects(PointD a, PointD b, PointD c, PointD d)
    {
        int abc = Side(a, b, c), abd = Side(a, b, d), cda = Side(c, d, a), cdb = Side(c, d, b);
        return (abc * abd < 0 && cda * cdb < 0) || (abc == 0 && Within(a, b, c))
            || (abd == 0 && Within(a, b, d)) || (cda == 0 && Within(c, d, a)) || (cdb == 0 && Within(c, d, b));
    }

    private static double Turn(PointD a, PointD b, PointD p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
    private static int Side(PointD a, PointD b, PointD p)
    {
        double turn = Turn(a, b, p);
        return Math.Abs(turn) <= 1e-8 * Math.Max(1, Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y)) ? 0 : Math.Sign(turn);
    }

    private static bool Within(PointD a, PointD b, PointD p) => p.X >= Math.Min(a.X, b.X) - 1e-8
        && p.X <= Math.Max(a.X, b.X) + 1e-8 && p.Y >= Math.Min(a.Y, b.Y) - 1e-8 && p.Y <= Math.Max(a.Y, b.Y) + 1e-8;

    private static PointD Along(PointD a, PointD b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static IReadOnlyList<PointD> OpenRing(IReadOnlyList<PointD> vertices) =>
        vertices.Count > 1 && vertices[0] == vertices[^1] ? vertices.Take(vertices.Count - 1).ToArray() : vertices;

    private static IEnumerable<(PointD Start, PointD End)> Edges(IReadOnlyList<PointD> vertices, bool closed = true)
    {
        for (int i = 1; i < vertices.Count; i++) yield return (vertices[i - 1], vertices[i]);
        if (closed && vertices.Count > 2) yield return (vertices[^1], vertices[0]);
    }

    private static LeviathanException Invalid(NativeRegion target, string message) => new(new LeviathanError
    {
        Code = ErrorCode.StageContractViolation, Scope = target.Id.ToString(), Message = message,
    });
}
