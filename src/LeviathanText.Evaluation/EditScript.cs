namespace LeviathanText.Evaluation;

public enum EditKind
{
    Match,
    Substitute,
    Insert,
    Delete,
}

/// <summary>
/// One alignment operation. <see cref="ReferenceIndex"/> is -1 for an insertion;
/// <see cref="HypothesisIndex"/> is -1 for a deletion.
/// </summary>
public readonly record struct EditOp(EditKind Kind, int ReferenceIndex, int HypothesisIndex);

/// <summary>A Levenshtein alignment between a reference and a hypothesis.</summary>
public sealed class EditScript
{
    private EditScript(IReadOnlyList<EditOp> ops, int matches, int substitutions, int insertions, int deletions)
    {
        Ops = ops;
        Matches = matches;
        Substitutions = substitutions;
        Insertions = insertions;
        Deletions = deletions;
    }

    public IReadOnlyList<EditOp> Ops { get; }
    public int Matches { get; }
    public int Substitutions { get; }
    public int Insertions { get; }
    public int Deletions { get; }

    /// <summary>Total edit distance (substitutions + insertions + deletions).</summary>
    public int Distance => Substitutions + Insertions + Deletions;

    /// <summary>
    /// Standard dynamic-programming Levenshtein alignment with traceback.
    /// Tie-breaking prefers match, then substitute, then delete, then insert,
    /// which is deterministic and stable across runs.
    /// </summary>
    public static EditScript Compute<T>(IReadOnlyList<T> reference, IReadOnlyList<T> hypothesis, IEqualityComparer<T>? comparer = null)
    {
        comparer ??= EqualityComparer<T>.Default;
        int n = reference.Count;
        int m = hypothesis.Count;
        // Four possible moves fit in two bits. Scores are needed only while filling each row.
        var directions = new byte[checked((int)(((long)n * m + 3) / 4))];
        Fill(reference, hypothesis, comparer, directions);

        var ops = new List<EditOp>(Math.Max(n, m));
        int matches = 0, substitutions = 0, insertions = 0, deletions = 0;
        int x = n, y = m;
        while (x > 0 || y > 0)
        {
            var move = x == 0 ? EditKind.Insert : y == 0 ? EditKind.Delete
                : ReadDirection(directions, (long)(x - 1) * m + y - 1);
            switch (move)
            {
                case EditKind.Match:
                    ops.Add(new EditOp(move, --x, --y));
                    matches++;
                    break;
                case EditKind.Substitute:
                    ops.Add(new EditOp(move, --x, --y));
                    substitutions++;
                    break;
                case EditKind.Delete:
                    ops.Add(new EditOp(move, --x, -1));
                    deletions++;
                    break;
                case EditKind.Insert:
                    ops.Add(new EditOp(move, -1, --y));
                    insertions++;
                    break;
            }
        }

        ops.Reverse();
        return new EditScript(ops, matches, substitutions, insertions, deletions);
    }

    /// <summary>Exact edit distance with two score rows and no traceback storage.</summary>
    public static int MeasureDistance<T>(IReadOnlyList<T> reference, IReadOnlyList<T> hypothesis,
        IEqualityComparer<T>? comparer = null) =>
        Fill(reference, hypothesis, comparer ?? EqualityComparer<T>.Default, []);

    private static int Fill<T>(IReadOnlyList<T> reference, IReadOnlyList<T> hypothesis,
        IEqualityComparer<T> comparer, Span<byte> directions)
    {
        int m = hypothesis.Count;
        if (m == 0) return reference.Count;
        if (reference.Count == 0) return m;
        int rowLength = checked(m + 1);
        Span<int> scores = rowLength <= 256 ? stackalloc int[2 * rowLength] : new int[checked(2 * rowLength)];
        Span<int> previous = scores[..rowLength], current = scores[rowLength..];
        for (int j = 0; j <= m; j++) previous[j] = j;
        long offset = 0;
        for (int i = 0; i < reference.Count; i++)
        {
            current[0] = i + 1;
            T source = reference[i];
            for (int j = 0; j < m; j++)
            {
                bool equal = comparer.Equals(source, hypothesis[j]);
                int best = previous[j] + (equal ? 0 : 1);
                var move = equal ? EditKind.Match : EditKind.Substitute;
                int deletion = previous[j + 1] + 1;
                int insertion = current[j] + 1;
                if (deletion < best) { best = deletion; move = EditKind.Delete; }
                if (insertion < best) { best = insertion; move = EditKind.Insert; }
                current[j + 1] = best;
                if (!directions.IsEmpty)
                    WriteDirection(directions, offset + j, move);
            }
            var completed = previous;
            previous = current;
            current = completed;
            offset += m;
        }
        return previous[m];
    }

    private static void WriteDirection(Span<byte> directions, long cell, EditKind move)
    {
        int shift = (int)(cell % 4) * 2;
        directions[(int)(cell / 4)] |= (byte)((int)move << shift);
    }

    private static EditKind ReadDirection(ReadOnlySpan<byte> directions, long cell)
    {
        int shift = (int)(cell % 4) * 2;
        return (EditKind)((directions[(int)(cell / 4)] >> shift) & 3);
    }
}
