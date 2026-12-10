using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LeviathanText.Application;

public sealed record NewTestamentReviewPassage(int FirstLine, int LineCount, string? Start, string? End,
    double? Similarity);

// All offsets address the unchanged, LF-joined raw reading in UTF-16 code units.
public sealed record NewTestamentReviewDifference(string Id, string Kind, string Observed, string Reference,
    int ObservedStart, int ObservedEnd, int FirstLine, int LastLine,
    string Decision = "unreviewed", string? Replacement = null, string? ImageEvidence = null);

public sealed record NewTestamentReview(string Profile, string Reference, string ReferenceSha256,
    string LinesSha256, IReadOnlyList<NewTestamentReviewPassage> Passages,
    IReadOnlyList<NewTestamentReviewDifference> Differences, string? ReviewedBy = null);

public sealed record NewTestamentAssistedReading(IReadOnlyList<string> Lines, int Corrected, int Kept, int Unreviewed);

/// <summary>Reference alternatives for image review; agreement with an edition never authorizes a correction.</summary>
public static class NewTestamentAssistance
{
    public const string Profile = "greek-new-testament-image-review-v1";
    public static NewTestamentReview Prepare(IReadOnlyList<string> lines, CancellationToken cancellationToken = default,
        NewTestamentReference? reference = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        reference ??= NewTestamentReference.Default;
        if (lines.Any(line => line is null) || lines.Sum(line => (long)line.Length) + Math.Max(0, lines.Count - 1)
            > NewTestamentPassageFinder.MaximumSourceLength)
            throw new ArgumentException("Supply non-null OCR lines totaling at most 40,000 UTF-16 code units, including line separators.", nameof(lines));

        var starts = new int[lines.Count];
        for (int i = 1; i < lines.Count; i++) starts[i] = starts[i - 1] + lines[i - 1].Length + 1;
        var passages = new List<NewTestamentReviewPassage>();
        var differences = new List<NewTestamentReviewDifference>();
        for (int first = 0; first < lines.Count;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(lines[first])) { first++; continue; }
            int end = first + 1;
            while (end < lines.Count && !string.IsNullOrWhiteSpace(lines[end])) end++;
            // Never align across a blank OCR line: missing coverage is not a manuscript omission.
            var text = string.Join('\n', lines.Skip(first).Take(end - first));
            var match = NewTestamentPassageFinder.Identify(text, "raw", cancellationToken, reference).Match;
            passages.Add(new(first, end - first, match?.Start, match?.End, match?.Similarity));
            if (match is not null)
            {
                foreach (var difference in match.Variants)
                {
                    int startOffset = starts[first] + difference.ObservedStart;
                    int endOffset = starts[first] + difference.ObservedEnd;
                    int firstLine = LineAt(startOffset);
                    int lastLine = LineAt(Math.Max(startOffset, endOffset - 1));
                    differences.Add(new($"difference-{differences.Count + 1:D4}", difference.Kind,
                        difference.Observed, difference.Reference, startOffset, endOffset, firstLine, lastLine));
                }
            }
            first = end;
        }
        return new(Profile, reference.Name, reference.Sha256,
            Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(lines))), passages, differences);

        int LineAt(int offset)
        {
            int index = Array.BinarySearch(starts, offset);
            return index >= 0 ? index : ~index - 1;
        }
    }

    public static NewTestamentAssistedReading Apply(IReadOnlyList<string> rawLines, NewTestamentReview review,
        CancellationToken cancellationToken = default, NewTestamentReference? reference = null)
    {
        ArgumentNullException.ThrowIfNull(review);
        var expected = Prepare(rawLines, cancellationToken, reference);
        if (review.Profile != expected.Profile || review.Reference != expected.Reference
            || review.ReferenceSha256 != expected.ReferenceSha256 || review.LinesSha256 != expected.LinesSha256
            || review.Passages is null || !review.Passages.SequenceEqual(expected.Passages)
            || review.Differences is null || review.Differences.Count != expected.Differences.Count)
            throw new InvalidDataException("The review does not match these raw lines and the current reference. Prepare a new review.");

        string source = string.Join('\n', rawLines);
        var corrected = new List<NewTestamentReviewDifference>();
        long renderedLength = source.Length;
        int kept = 0;
        for (int i = 0; i < review.Differences.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var difference = review.Differences[i];
            if (difference is null || difference with { Decision = "unreviewed", Replacement = null, ImageEvidence = null }
                != expected.Differences[i])
                throw new InvalidDataException("Review locations and reference alternatives must remain unchanged.");
            switch (difference.Decision)
            {
                case "unreviewed":
                case "keep":
                    if (difference.Replacement is not null)
                        throw new InvalidDataException("Only a correct decision may specify replacement text.");
                    if (difference.Decision == "keep") kept++;
                    break;
                case "correct":
                    if (string.IsNullOrWhiteSpace(review.ReviewedBy) || string.IsNullOrWhiteSpace(difference.ImageEvidence)
                        || difference.Replacement is null)
                        throw new InvalidDataException("A correction requires reviewedBy, imageEvidence and explicit replacement text.");
                    if (difference.Replacement.Length > NewTestamentPassageFinder.MaximumSourceLength
                        || difference.Replacement == difference.Observed)
                        throw new InvalidDataException("A correction must supply a changed reading of at most 40,000 UTF-16 code units.");
                    // Preserve physical line assignment, including any line breaks already inside an OCR row.
                    if (!LineBreaks(difference.Observed).SequenceEqual(LineBreaks(difference.Replacement)))
                        throw new InvalidDataException("A correction must preserve the original CR/LF sequence and line boundaries.");
                    renderedLength += difference.Replacement.Length - difference.Observed.Length;
                    corrected.Add(difference);
                    break;
                default:
                    throw new InvalidDataException("Choose unreviewed, keep or correct for each difference.");
            }
        }

        if (renderedLength > NewTestamentPassageFinder.MaximumSourceLength)
            throw new InvalidDataException("The assisted reading exceeds 40,000 UTF-16 code units.");

        var text = new StringBuilder(source.Length);
        int cursor = 0;
        foreach (var difference in corrected)
        {
            text.Append(source.AsSpan(cursor, difference.ObservedStart - cursor));
            text.Append(difference.Replacement);
            cursor = difference.ObservedEnd;
        }
        text.Append(source.AsSpan(cursor));
        var rendered = text.ToString();
        var assisted = new string[rawLines.Count];
        cursor = 0;
        for (int i = 0; i < rawLines.Count; i++)
        {
            int end = cursor;
            int breaks = rawLines[i].Count(character => character == '\n') + (i + 1 < rawLines.Count ? 1 : 0);
            for (int j = 0; j < breaks; j++) end = rendered.IndexOf('\n', end) + 1;
            if (i + 1 == rawLines.Count) end = rendered.Length;
            assisted[i] = rendered[cursor..(i + 1 < rawLines.Count ? end - 1 : end)];
            cursor = end;
        }
        return new(assisted, corrected.Count, kept, review.Differences.Count - corrected.Count - kept);
    }

    private static IEnumerable<char> LineBreaks(string text) => text.Where(character => character is '\r' or '\n');
}
