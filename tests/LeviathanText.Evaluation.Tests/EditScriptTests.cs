using LeviathanText.Evaluation;
using Xunit;

namespace LeviathanText.Evaluation.Tests;

public sealed class EditScriptTests
{
    [Fact]
    public void Compact_alignment_preserves_the_matrix_tie_order_and_distance()
    {
        string[] words = ["", "α", "β", "αα", "αβ", "βα", "ββ", "αβα", "βαβ",
            "βααβ", "ββαα", "α βα·", "άβἀ", "ς σ", "α𐅀α"];
        foreach (var source in words)
        foreach (var output in words)
        {
            var reference = CanonicalText.ToScalars(source);
            var hypothesis = CanonicalText.ToScalars(output);
            var expected = MatrixAlignment(reference, hypothesis);
            var observed = EditScript.Compute(reference, hypothesis);
            Assert.Equal(expected, observed.Ops);
            Assert.Equal(expected.Count(op => op.Kind != EditKind.Match), observed.Distance);
            Assert.Equal(observed.Distance, EditScript.MeasureDistance(reference, hypothesis));
        }
        var comparer = StringComparer.OrdinalIgnoreCase;
        Assert.Equal(0, EditScript.MeasureDistance(new[] { "Α" }, new[] { "α" }, comparer));
        Assert.Equal(EditKind.Match, Assert.Single(EditScript.Compute(new[] { "Α" }, new[] { "α" }, comparer).Ops).Kind);
    }

    private static IReadOnlyList<EditOp> MatrixAlignment(IReadOnlyList<int> reference, IReadOnlyList<int> hypothesis)
    {
        int x = reference.Count, y = hypothesis.Count;
        var matrix = new int[x + 1, y + 1];
        for (int i = 0; i <= x; i++) matrix[i, 0] = i;
        for (int j = 0; j <= y; j++) matrix[0, j] = j;
        for (int i = 1; i <= x; i++)
        for (int j = 1; j <= y; j++)
        {
            int change = reference[i - 1] == hypothesis[j - 1] ? 0 : 1;
            matrix[i, j] = Math.Min(matrix[i - 1, j - 1] + change, Math.Min(matrix[i - 1, j], matrix[i, j - 1]) + 1);
        }
        var edits = new List<EditOp>();
        while (x > 0 || y > 0)
        {
            if (x > 0 && y > 0 && reference[x - 1] == hypothesis[y - 1] && matrix[x, y] == matrix[x - 1, y - 1])
                edits.Add(new(EditKind.Match, --x, --y));
            else if (x > 0 && y > 0 && matrix[x, y] == matrix[x - 1, y - 1] + 1)
                edits.Add(new(EditKind.Substitute, --x, --y));
            else if (x > 0 && matrix[x, y] == matrix[x - 1, y] + 1)
                edits.Add(new(EditKind.Delete, --x, -1));
            else
                edits.Add(new(EditKind.Insert, -1, --y));
        }
        edits.Reverse();
        return edits;
    }
}
