using System.Globalization;
using System.Text;
using LeviathanText.Evaluation;

namespace LeviathanText.Application;

public sealed record NewTestamentIdentification(string Reference, string Reading, bool HasText, NewTestamentMatch? Match);

public sealed record NewTestamentMatch(string Start, string End, double Similarity, string ReferenceExcerpt,
    IReadOnlyList<NewTestamentVariant> Variants);

public sealed record NewTestamentVariant(string Kind, string Observed, string Reference, int ObservedStart, int ObservedEnd);

/// <summary>Find a likely source passage without changing the observed reading.</summary>
public static class NewTestamentPassageFinder
{
    public const string ReferenceName = "Patriarchal Greek New Testament (1904, eBible.org GRCBYZ)";
    public const int MaximumSourceLength = 40_000;
    private const int MinimumGreekLetters = 36;
    private const int MaximumGreekLetters = 4_500;
    private const int SeedLength = 5;
    private const int MaximumSeedOccurrences = 160;
    private const int MaximumWindows = 12;
    private static readonly char[] GreekLetters = BuildGreekLetters();
    private static readonly Lazy<Corpus> Reference = new(LoadCorpus);

    public static NewTestamentIdentification Identify(string text, string reading, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaximumSourceLength)
            throw new ArgumentException($"Compare at most {MaximumSourceLength:N0} UTF-16 code units at a time.", nameof(text));

        bool hasText = !string.IsNullOrWhiteSpace(text);
        var unmatched = new NewTestamentIdentification(ReferenceName, reading, hasText, null);
        var query = Normalize(text);
        int length = query.Letters.Length;
        if (length is < MinimumGreekLetters or > MaximumGreekLetters)
            return unmatched;

        cancellationToken.ThrowIfCancellationRequested();
        var corpus = Reference.Value;
        var matches = FindMatches(query.Letters, corpus, cancellationToken);
        if (matches.Count == 0)
            return unmatched;

        var winner = matches.MaxBy(match => match.Similarity);
        double minimum = length < 80 ? .80 : .74;
        double margin = length < 80 ? .08 : .05;
        if (winner.Similarity < minimum || matches.Any(other =>
                !SameLocation(winner, other) && winner.Similarity - other.Similarity < margin))
            return unmatched;

        var book = corpus.Books[winner.Book];
        var target = book.Text;
        var alignment = EditScript.Compute(target.Letters[winner.Start..winner.End].ToCharArray(), query.Letters.ToCharArray());
        var variants = CompareReadings(alignment, query, target, winner);
        return unmatched with
        {
            Match = new NewTestamentMatch(book.Citation(winner.Start), book.Citation(winner.End - 1),
                Math.Round(winner.Similarity, 4), target.Excerpt(winner.Start, winner.End), variants),
        };
    }

    private static List<AlignmentWindow> FindMatches(string query, Corpus corpus, CancellationToken cancellationToken)
    {
        int width = Math.Clamp(query.Length / 50, 12, 45);
        var votes = new Dictionary<(int Book, int Bin), int>();
        for (int i = 0; i <= query.Length - SeedLength; i += 2)
        {
            if (!corpus.Seeds.TryGetValue(Seed(query, i), out var positions) || positions.Count > MaximumSeedOccurrences)
                continue;
            foreach (var position in positions)
            {
                int bin = (int)Math.Floor((position.Offset - i) / (double)width);
                var key = (position.Book, bin);
                votes[key] = votes.GetValueOrDefault(key) + 1;
            }
        }

        var ranked = votes.Select(vote => (vote.Key.Book, vote.Key.Bin, Votes: vote.Value
            + votes.GetValueOrDefault((vote.Key.Book, vote.Key.Bin - 1))
            + votes.GetValueOrDefault((vote.Key.Book, vote.Key.Bin + 1))))
            .Where(vote => vote.Votes >= 3)
            .OrderByDescending(vote => vote.Votes).ThenBy(vote => vote.Book).ThenBy(vote => vote.Bin);
        int padding = Math.Max(32, query.Length / 5);
        var attempted = new List<(int Book, int Offset)>();
        var matches = new List<AlignmentWindow>();
        foreach (var vote in ranked)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int offset = vote.Bin * width + width / 2;
            if (attempted.Any(previous => previous.Book == vote.Book && Math.Abs(previous.Offset - offset) < padding / 2))
                continue;

            attempted.Add((vote.Book, offset));
            string reference = corpus.Books[vote.Book].Text.Letters;
            int start = Math.Max(0, offset - padding);
            int end = Math.Min(reference.Length, offset + query.Length + padding);
            if (start < end)
                matches.AddRange(AlignWindow(vote.Book, reference.AsSpan(start, end - start), start, query, cancellationToken));
            if (attempted.Count == MaximumWindows) break;
        }
        return matches;
    }

    // Semiglobal distance. All observed letters are aligned; unused ends of the reference window are free.
    private static List<AlignmentWindow> AlignWindow(int book, ReadOnlySpan<char> reference, int offset, string query,
        CancellationToken cancellationToken)
    {
        int columns = reference.Length + 1;
        var prior = new int[columns];
        var current = new int[columns];
        var priorStart = new int[columns];
        var currentStart = new int[columns];
        for (int j = 0; j < columns; j++) priorStart[j] = j;

        for (int i = 1; i <= query.Length; i++)
        {
            if ((i & 31) == 0) cancellationToken.ThrowIfCancellationRequested();
            current[0] = i;
            char observed = query[i - 1];
            for (int j = 1; j < columns; j++)
            {
                int cost = prior[j - 1] + (observed == reference[j - 1] ? 0 : 1);
                int start = priorStart[j - 1];
                if (current[j - 1] + 1 < cost)
                {
                    cost = current[j - 1] + 1;
                    start = currentStart[j - 1];
                }
                if (prior[j] + 1 < cost)
                {
                    cost = prior[j] + 1;
                    start = priorStart[j];
                }
                current[j] = cost;
                currentStart[j] = start;
            }
            (prior, current) = (current, prior);
            (priorStart, currentStart) = (currentStart, priorStart);
        }

        var bestEnds = new List<AlignmentWindow>();
        for (int j = 1; j < columns; j++)
        {
            int covered = j - priorStart[j];
            if (covered < query.Length * .60) continue;
            double similarity = 1 - (double)prior[j] / Math.Max(covered, query.Length);
            if (similarity >= .60)
                bestEnds.Add(new AlignmentWindow(book, offset + priorStart[j], offset + j, similarity));
        }

        var matches = new List<AlignmentWindow>(2);
        foreach (var end in bestEnds.OrderByDescending(value => value.Similarity))
        {
            if (matches.Count == 0 || !SameLocation(end, matches[0])) matches.Add(end);
            if (matches.Count == 2) break;
        }
        return matches;
    }

    private static bool SameLocation(AlignmentWindow a, AlignmentWindow b) => a.Book == b.Book
        && (Math.Min(a.End, b.End) - Math.Max(a.Start, b.Start)) * 2 >= Math.Min(a.End - a.Start, b.End - b.Start);

    private static List<NewTestamentVariant> CompareReadings(EditScript letters, NormalizedText observed,
        NormalizedText reference, AlignmentWindow passage)
    {
        if (letters.Distance == 0) return [];
        var observedCuts = observed.WordCuts(0, observed.Letters.Length);
        var referenceCuts = reference.WordCuts(passage.Start, passage.End);
        var observedBoundaries = observedCuts.Skip(1).SkipLast(1).ToHashSet();
        var referenceBoundaries = referenceCuts.Skip(1).SkipLast(1).ToHashSet();
        int shared = letters.Ops.Count(op => op.Kind == EditKind.Match && observedBoundaries.Contains(op.HypothesisIndex)
            && referenceBoundaries.Contains(op.ReferenceIndex + passage.Start));
        if (shared >= 5 && shared >= .68 * Math.Max(observedBoundaries.Count, referenceBoundaries.Count))
        {
            // Prefer whole words when the observed spacing agrees with the reference alignment.
            // Unspaced or sparsely spaced manuscript readings keep their letter alignment.
            var words = EditScript.Compute(reference.Words(referenceCuts), observed.Words(observedCuts));
            return FindVariants(words, observed, reference, offset => observedCuts[offset], offset => referenceCuts[offset]);
        }

        return FindVariants(letters, observed, reference, offset => offset, offset => passage.Start + offset);
    }

    private static List<NewTestamentVariant> FindVariants(EditScript alignment, NormalizedText observed,
        NormalizedText reference, Func<int, int> observedOffset, Func<int, int> referenceOffset)
    {
        var variants = new List<NewTestamentVariant>();
        int a = 0, b = 0;
        int index = 0;
        while (index < alignment.Ops.Count)
        {
            if (alignment.Ops[index].Kind == EditKind.Match)
            {
                a++;
                b++;
                index++;
                continue;
            }

            int aStart = a, bStart = b;
            while (index < alignment.Ops.Count && alignment.Ops[index].Kind != EditKind.Match)
            {
                var step = alignment.Ops[index++];
                if (step.HypothesisIndex >= 0) a++;
                if (step.ReferenceIndex >= 0) b++;
            }
            var kind = aStart == a ? "omission" : bStart == b ? "addition" : "substitution";
            int sourceStart = observed.Start(observedOffset(aStart));
            int sourceEnd = aStart == a ? sourceStart : observed.End(observedOffset(a));
            variants.Add(new NewTestamentVariant(kind, observed.Source[sourceStart..sourceEnd],
                reference.Excerpt(referenceOffset(bStart), referenceOffset(b)), sourceStart, sourceEnd));
        }
        return variants;
    }

    private static Corpus LoadCorpus()
    {
        using var stream = typeof(NewTestamentPassageFinder).Assembly.GetManifestResourceStream("PatriarchalGreekNewTestament.tsv")
            ?? throw new InvalidOperationException("The embedded Greek New Testament reference is missing.");
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        var verses = new List<(string Book, string Citation, string Text)>();
        while (reader.ReadLine() is { } row)
        {
            var fields = row.Split('\t', 4);
            if (fields.Length != 4 || fields.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Invalid Greek New Testament reference row.");
            verses.Add((fields[0], $"{fields[0]} {fields[1]}:{fields[2]}", fields[3]));
        }

        var books = verses.GroupBy(verse => verse.Book).Select(group =>
        {
            var source = new StringBuilder();
            var characterStarts = new List<int>();
            foreach (var verse in group)
            {
                characterStarts.Add(source.Length);
                source.Append(verse.Text).Append(' ');
            }
            var normalized = Normalize(source.ToString());
            int[] starts = characterStarts.Select(index =>
            {
                int position = Array.BinarySearch(normalized.Offsets, index);
                return position < 0 ? ~position : position;
            }).ToArray();
            return new Book(normalized, starts, group.Select(verse => verse.Citation).ToArray());
        }).ToArray();

        var seeds = new Dictionary<int, List<Position>>();
        for (int book = 0; book < books.Length; book++)
        {
            string letters = books[book].Text.Letters;
            for (int i = 0; i <= letters.Length - SeedLength; i++)
            {
                int key = Seed(letters, i);
                if (!seeds.TryGetValue(key, out var locations)) seeds.Add(key, locations = []);
                if (locations.Count <= MaximumSeedOccurrences) locations.Add(new Position(book, i));
            }
        }
        return new Corpus(books, seeds);
    }

    private static int Seed(string letters, int start)
    {
        int key = 0;
        for (int i = start; i < start + SeedLength; i++) key = (key << 5) | (letters[i] - 'α');
        return key;
    }

    private static NormalizedText Normalize(string source)
    {
        var letters = new StringBuilder(source.Length);
        var offsets = new List<int>(source.Length);
        for (int i = 0; i < source.Length; i++)
        {
            char raw = source[i];
            char folded = raw < GreekLetters.Length ? GreekLetters[raw] : '\0';
            if (folded == '\0') continue;
            letters.Append(folded);
            offsets.Add(i);
        }
        return new NormalizedText(source, letters.ToString(), offsets.ToArray());
    }

    private static char[] BuildGreekLetters()
    {
        var output = new char[0x2000];
        for (int i = 0x0370; i < output.Length; i++)
        {
            if (i is > 0x03ff and < 0x1f00) continue;
            char folded = char.ToLowerInvariant(((char)i).ToString().Normalize(NormalizationForm.FormD)[0]);
            if (folded is 'ς' or 'ϲ') folded = 'σ';
            if (folded is >= 'α' and <= 'ω') output[i] = folded;
        }
        return output;
    }

    private sealed record NormalizedText(string Source, string Letters, int[] Offsets)
    {
        public int Start(int offset) => offset == Offsets.Length ? End(offset) : Offsets[offset];

        public int End(int offset)
        {
            int end = Offsets[offset - 1] + 1;
            while (end < Source.Length && char.GetUnicodeCategory(Source[end]) is UnicodeCategory.NonSpacingMark
                   or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                end++;
            return end;
        }

        public string Excerpt(int start, int end) => start == end ? "" : Source[Start(start)..End(end)];

        public int[] WordCuts(int start, int end)
        {
            var cuts = new List<int> { start };
            for (int offset = start + 1; offset < end; offset++)
                if (End(offset) < Start(offset)) cuts.Add(offset);
            cuts.Add(end);
            return cuts.ToArray();
        }

        public string[] Words(int[] cuts) => Enumerable.Range(0, cuts.Length - 1)
            .Select(i => Letters[cuts[i]..cuts[i + 1]]).ToArray();
    }

    private sealed record Book(NormalizedText Text, int[] VerseStarts, string[] Citations)
    {
        public string Citation(int offset)
        {
            int at = Array.BinarySearch(VerseStarts, offset);
            return Citations[at < 0 ? ~at - 1 : at];
        }
    }

    private sealed record Corpus(Book[] Books, Dictionary<int, List<Position>> Seeds);
    private readonly record struct Position(int Book, int Offset);
    private readonly record struct AlignmentWindow(int Book, int Start, int End, double Similarity);
}
