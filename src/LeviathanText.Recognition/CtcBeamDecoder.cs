namespace LeviathanText.Recognition;

/// <summary>
/// CTC decoding strategies. Greedy collapses per-frame argmax; prefix beam search sums
/// the probability of every alignment that maps to a label sequence, which can recover
/// sequences greedy misses when label mass is spread across repeated frames
/// (project-plan §5: decoding strategy is chosen by measurement, not assumption).
/// </summary>
public enum CtcDecodeMode
{
    Greedy,
    PrefixBeam,
}

/// <summary>
/// Probability-space decoders. Inputs are per-time-step class distributions (not log
/// probabilities); a caller with log softmax output can pass <c>exp()</c> values.
/// </summary>
public static class CtcBeamDecoder
{
    private const double TinyProbability = 1e-12;
    private const double NegativeInfinity = double.NegativeInfinity;

    /// <summary>Per-frame argmax followed by greedy collapse.</summary>
    public static int[] Greedy(IReadOnlyList<IReadOnlyList<double>> probabilities, int blank = LabelSet.BlankIndex)
    {
        Validate(probabilities, blank);
        var argmax = new int[probabilities.Count];
        for (var t = 0; t < probabilities.Count; t++)
        {
            var frame = probabilities[t];
            var best = 0;
            for (var c = 1; c < frame.Count; c++)
                if (frame[c] > frame[best]) best = c;
            argmax[t] = best;
        }
        return CtcDecoder.Greedy(argmax, blank);
    }

    /// <summary>
    /// Standard CTC prefix beam search in log space. Prefixes are pruned to
    /// <paramref name="beamWidth"/> after each frame; ties are broken deterministically by
    /// sequence length then lexical order.
    /// </summary>
    public static int[] PrefixBeamSearch(
        IReadOnlyList<IReadOnlyList<double>> probabilities,
        int beamWidth = 8,
        int blank = LabelSet.BlankIndex)
    {
        Validate(probabilities, blank);
        if (beamWidth < 1) throw new ArgumentOutOfRangeException(nameof(beamWidth), "Beam width must be at least 1.");

        var beams = new Dictionary<Prefix, Beam>(PrefixComparer.Instance)
        {
            [Prefix.Empty] = new Beam(0.0, NegativeInfinity),
        };

        foreach (var frame in probabilities)
        {
            var next = new Dictionary<Prefix, Beam>(PrefixComparer.Instance);
            foreach (var (prefix, beam) in beams)
            {
                var total = LogSumExp(beam.BlankLogProbability, beam.NonBlankLogProbability);

                for (var c = 0; c < frame.Count; c++)
                {
                    var logP = Math.Log(Math.Max(frame[c], TinyProbability));

                    if (c == blank)
                    {
                        Accumulate(next, prefix, blankContribution: total + logP, nonBlankContribution: NegativeInfinity);
                        continue;
                    }

                    var repeatsLast = prefix.Length > 0 && prefix.Last == c;
                    if (repeatsLast)
                    {
                        // Same label without a blank stays in this prefix (non-blank);
                        // through a blank it emits a new, separated label.
                        Accumulate(next, prefix, blankContribution: NegativeInfinity, nonBlankContribution: beam.NonBlankLogProbability + logP);
                        Accumulate(next, prefix.Append(c), blankContribution: NegativeInfinity, nonBlankContribution: beam.BlankLogProbability + logP);
                    }
                    else
                    {
                        Accumulate(next, prefix.Append(c), blankContribution: NegativeInfinity, nonBlankContribution: total + logP);
                    }
                }
            }

            beams = Prune(next, beamWidth);
        }

        var best = beams
            .Select(kv => (kv.Key, Score: LogSumExp(kv.Value.BlankLogProbability, kv.Value.NonBlankLogProbability)))
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Key.Length)
            .ThenBy(item => item.Key, PrefixComparer.Instance)
            .First();

        return best.Key.ToArray();
    }

    internal static int[] ContextualPrefixBeamSearch(double[][] logProbabilities, CtcCharacterTrigrams language)
    {
        const int beamWidth = 12;
        const int candidateLabels = 8;
        var best = ContextPrefix.Empty;
        var beams = new Dictionary<ContextPrefix, Beam>
        {
            [ContextPrefix.Empty] = new(0.0, NegativeInfinity),
        };
        foreach (var frame in logProbabilities)
        {
            var candidates = Enumerable.Range(1, frame.Length - 1)
                .OrderByDescending(index => frame[index]).Take(candidateLabels).ToArray();
            var next = new Dictionary<ContextPrefix, Beam>();
            foreach (var (prefix, beam) in beams)
            {
                var total = LogSumExp(beam.BlankLogProbability, beam.NonBlankLogProbability);
                var last = prefix.Last;
                var repeat = last > 0 ? beam.NonBlankLogProbability + frame[last] : NegativeInfinity;
                Accumulate(next, prefix, total + frame[0], repeat, beam.RankAdjustment);
                foreach (int label in candidates)
                {
                    var available = label == last ? beam.BlankLogProbability : total;
                    if (double.IsNegativeInfinity(available)) continue;
                    var (older, previous) = prefix.Context;
                    var rank = beam.RankAdjustment + .35 + language.Score(older, previous, label);
                    Accumulate(next, prefix.Append(label), NegativeInfinity, available + frame[label], rank);
                }
            }
            var ranked = next.OrderByDescending(pair => LogSumExp(pair.Value.BlankLogProbability, pair.Value.NonBlankLogProbability)
                                                        + pair.Value.RankAdjustment)
                .ThenBy(pair => pair.Key, NumericPrefixOrder).Take(beamWidth).ToArray();
            best = ranked[0].Key;
            beams = ranked.ToDictionary(pair => pair.Key, pair => pair.Value);
        }
        return best.ToArray();
    }

    private static readonly IComparer<ContextPrefix> NumericPrefixOrder = Comparer<ContextPrefix>.Create(
        (left, right) => left.CompareTokenIds(right));

    /// <summary>
    /// Best single alignment of a fixed label sequence, used to attach a real per-label
    /// probability to beam-search output. Repeating labels require a blank between them,
    /// matching CTC collapse semantics. Returns (time step, probability) per label.
    /// </summary>
    public static IReadOnlyList<(int TimeStep, double Probability)> BestAlignment(
        IReadOnlyList<IReadOnlyList<double>> probabilities,
        IReadOnlyList<int> labels,
        int blank = LabelSet.BlankIndex)
        => BestAlignment(probabilities, labels, blank, includeRepeatedFrames: false);

    internal static IReadOnlyList<(int TimeStep, double Probability)> BestContextualAlignment(
        IReadOnlyList<IReadOnlyList<double>> logProbabilities, IReadOnlyList<int> labels)
        => BestAlignment(logProbabilities, labels, LabelSet.BlankIndex, includeRepeatedFrames: true);

    private static IReadOnlyList<(int TimeStep, double Probability)> BestAlignment(
        IReadOnlyList<IReadOnlyList<double>> probabilities, IReadOnlyList<int> labels, int blank, bool includeRepeatedFrames)
    {
        Validate(probabilities, blank, logProbabilities: includeRepeatedFrames);
        ArgumentNullException.ThrowIfNull(labels);

        var frames = probabilities.Count;
        var count = labels.Count;
        if (count == 0) return [];

        // B[t,u]: best score where frame t is blank and u labels are emitted.
        // L[t,u]: best score where frame t emitted label u-1.
        var blankEnd = new double[frames, count + 1];
        var labelEnd = new double[frames, count + 1];
        for (var t = 0; t < frames; t++)
            for (var u = 0; u <= count; u++)
            {
                blankEnd[t, u] = NegativeInfinity;
                labelEnd[t, u] = NegativeInfinity;
            }

        blankEnd[0, 0] = FrameLog(0, blank);
        if (count > 0) labelEnd[0, 1] = FrameLog(0, labels[0]);

        for (var t = 1; t < frames; t++)
        {
            for (var u = 0; u <= count; u++)
            {
                blankEnd[t, u] = Max(blankEnd[t - 1, u], labelEnd[t - 1, u]) + FrameLog(t, blank);

                if (u == 0) continue;
                var previous = labels[u - 1];
                double predecessor = EmissionPredecessor(t, u);
                if (includeRepeatedFrames) predecessor = Math.Max(predecessor, labelEnd[t - 1, u]);

                labelEnd[t, u] = predecessor + FrameLog(t, previous);
            }
        }

        if (double.IsNegativeInfinity(Math.Max(blankEnd[frames - 1, count], labelEnd[frames - 1, count])))
            throw new InvalidOperationException("The label sequence cannot be aligned to the frame count.");

        var result = new (int TimeStep, double Probability)[count];
        var emitted = count;
        var time = frames - 1;
        var atLabelEnd = labelEnd[frames - 1, count] >= blankEnd[frames - 1, count];

        while (emitted > 0 && time >= 0)
        {
            if (!atLabelEnd)
            {
                if (time == 0) break;
                atLabelEnd = labelEnd[time - 1, emitted] >= blankEnd[time - 1, emitted];
                time--;
                continue;
            }

            int bestFrame = time;
            int symbol = labels[emitted - 1];
            while (includeRepeatedFrames && time > 0 && labelEnd[time - 1, emitted] > EmissionPredecessor(time, emitted))
            {
                time--;
                if (probabilities[time][symbol] >= probabilities[bestFrame][symbol])
                    bestFrame = time;
            }
            emitted--;
            var value = probabilities[bestFrame][symbol];
            result[emitted] = (bestFrame, includeRepeatedFrames ? Math.Exp(value) : Math.Clamp(value, 0.0, 1.0));

            if (emitted == 0) break;
            var repeats = labels[emitted - 1] == labels[emitted];
            atLabelEnd = !repeats && labelEnd[time - 1, emitted] >= blankEnd[time - 1, emitted];
            time--;
        }

        return result;

        double FrameLog(int t, int c) => includeRepeatedFrames ? probabilities[t][c] : Log(probabilities[t], c);

        double EmissionPredecessor(int t, int u)
        {
            var predecessor = blankEnd[t - 1, u - 1];
            bool repeats = u >= 2 && labels[u - 2] == labels[u - 1];
            return repeats ? predecessor : Math.Max(predecessor, labelEnd[t - 1, u - 1]);
        }
    }

    private static double Max(double a, double b) => Math.Max(a, b);

    private static Dictionary<Prefix, Beam> Prune(Dictionary<Prefix, Beam> beams, int beamWidth)
    {
        var kept = beams
            .Select(kv => (kv.Key, kv.Value, Score: LogSumExp(kv.Value.BlankLogProbability, kv.Value.NonBlankLogProbability)))
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Key.Length)
            .ThenBy(item => item.Key, PrefixComparer.Instance)
            .Take(beamWidth)
            .ToDictionary(item => item.Key, item => item.Value, PrefixComparer.Instance);
        return kept;
    }

    private static void Accumulate<TPrefix>(
        Dictionary<TPrefix, Beam> beams,
        TPrefix prefix,
        double blankContribution,
        double nonBlankContribution,
        double rankAdjustment = 0) where TPrefix : notnull
    {
        var current = beams.TryGetValue(prefix, out var existing) ? existing : Beam.Empty;
        beams[prefix] = new Beam(
            LogSumExp(current.BlankLogProbability, blankContribution),
            LogSumExp(current.NonBlankLogProbability, nonBlankContribution),
            rankAdjustment);
    }

    private static double Log(IReadOnlyList<double> frame, int index) => Math.Log(Math.Max(frame[index], TinyProbability));

    private static double LogSumExp(double a, double b)
    {
        if (double.IsNegativeInfinity(a)) return b;
        if (double.IsNegativeInfinity(b)) return a;
        var max = Math.Max(a, b);
        return max + Math.Log(Math.Exp(a - max) + Math.Exp(b - max));
    }

    private static void Validate(IReadOnlyList<IReadOnlyList<double>> probabilities, int blank, bool logProbabilities = false)
    {
        ArgumentNullException.ThrowIfNull(probabilities);
        if (probabilities.Count == 0) throw new ArgumentException("At least one time step is required.", nameof(probabilities));

        for (var t = 0; t < probabilities.Count; t++)
        {
            var frame = probabilities[t];
            if (frame is null || frame.Count < 2)
                throw new ArgumentException($"Frame {t} must contain at least blank plus one label.", nameof(probabilities));
            if (blank < 0 || blank >= frame.Count)
                throw new ArgumentOutOfRangeException(nameof(blank), "Blank index is outside the class range.");
            for (var c = 0; c < frame.Count; c++)
                if (logProbabilities ? !double.IsFinite(frame[c]) || frame[c] > 0 : double.IsNaN(frame[c]) || frame[c] < 0)
                    throw new ArgumentException($"Frame {t} class {c} is not a probability.", nameof(probabilities));
        }
    }

    private readonly record struct Beam(double BlankLogProbability, double NonBlankLogProbability, double RankAdjustment = 0)
    {
        public static readonly Beam Empty = new(NegativeInfinity, NegativeInfinity);
    }

    /// <summary>An immutable contextual prefix whose extensions share the earlier tokens.</summary>
    private sealed class ContextPrefix : IEquatable<ContextPrefix>
    {
        public static readonly ContextPrefix Empty = new();

        private readonly ContextPrefix _parent;
        private readonly int _hash;

        // All paths meet at the single empty prefix, which has no token and points to itself.
        private ContextPrefix() => _parent = this;

        private ContextPrefix(ContextPrefix parent, int last)
        {
            _parent = parent;
            Last = last;
            Length = parent.Length + 1;
            _hash = HashCode.Combine(parent._hash, last);
        }

        public int Length { get; }
        public int Last { get; }

        public (int Older, int Previous) Context => Length switch
        {
            0 => (-2, -1),
            1 => (-1, Last),
            _ => (_parent.Last, Last),
        };

        public ContextPrefix Append(int index) => new(this, index);

        public int CompareTokenIds(ContextPrefix other)
        {
            var left = this;
            var right = other;
            int order = Length.CompareTo(other.Length);
            while (left.Length > right.Length) left = left._parent;
            while (right.Length > left.Length) right = right._parent;

            // Walk the equal-length prefixes backward. Each earlier difference supersedes a later one.
            while (!ReferenceEquals(left, right))
            {
                int comparison = left.Last.CompareTo(right.Last);
                if (comparison != 0) order = comparison;
                left = left._parent;
                right = right._parent;
            }
            return order;
        }

        public int[] ToArray()
        {
            var indices = new int[Length];
            var prefix = this;
            for (int i = Length - 1; i >= 0; i--)
            {
                indices[i] = prefix.Last;
                prefix = prefix._parent;
            }
            return indices;
        }

        // The rolling hash only narrows equality checks for dictionary lookup. Token order breaks beam ties.
        public override int GetHashCode() => _hash;

        public bool Equals(ContextPrefix? other)
        {
            if (other is null || Length != other.Length || _hash != other._hash)
                return false;

            var left = this;
            var right = other;
            while (!ReferenceEquals(left, right))
            {
                if (left.Last != right.Last) return false;
                left = left._parent;
                right = right._parent;
            }
            return true;
        }

        public override bool Equals(object? obj) => obj is ContextPrefix other && Equals(other);
    }

    /// <summary>An immutable prefix of CTC indices with value equality.</summary>
    private sealed class Prefix
    {
        private readonly int[] _indices;

        private Prefix(int[] indices) => _indices = indices;

        public static readonly Prefix Empty = new([]);

        public int Length => _indices.Length;

        public int Last => _indices[^1];

        public Prefix Append(int index)
        {
            var copy = new int[Length + 1];
            Array.Copy(_indices, copy, Length);
            copy[^1] = index;
            return new Prefix(copy);
        }

        public int[] ToArray() => (int[])_indices.Clone();

        public override int GetHashCode()
        {
            var hash = new HashCode();
            foreach (var index in _indices) hash.Add(index);
            return hash.ToHashCode();
        }

        public override bool Equals(object? obj) =>
            obj is Prefix other && _indices.AsSpan().SequenceEqual(other._indices);

        public override string ToString() => string.Join(',', _indices);
    }

    private sealed class PrefixComparer : IEqualityComparer<Prefix>, IComparer<Prefix>
    {
        public static readonly PrefixComparer Instance = new();

        public bool Equals(Prefix? x, Prefix? y) => ReferenceEquals(x, y) || (x is not null && x.Equals(y));

        public int GetHashCode(Prefix obj) => obj.GetHashCode();

        public int Compare(Prefix? x, Prefix? y)
        {
            var a = x!.ToString();
            var b = y!.ToString();
            return string.CompareOrdinal(a, b);
        }
    }
}
