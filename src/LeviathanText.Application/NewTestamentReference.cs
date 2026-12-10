using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LeviathanText.Application;

/// <summary>An immutable, named comparison text. Loading it never changes manuscript readings.</summary>
public sealed class NewTestamentReference
{
    public const int MaximumBytes = 4 * 1024 * 1024;
    public const int MaximumVerses = 20_000;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly HashSet<string> Books = new(StringComparer.Ordinal)
    {
        "Matt", "Mark", "Luke", "John", "Acts", "Rom", "1Cor", "2Cor", "Gal", "Eph", "Phil", "Col",
        "1Thess", "2Thess", "1Tim", "2Tim", "Titus", "Phlm", "Heb", "Jas", "1Pet", "2Pet", "1John",
        "2John", "3John", "Jude", "Rev",
    };
    private static readonly Lazy<NewTestamentReference> Bundled = new(() =>
    {
        using var stream = typeof(NewTestamentReference).Assembly.GetManifestResourceStream("PatriarchalGreekNewTestament.tsv")
            ?? throw new InvalidOperationException("The embedded Greek New Testament reference is missing.");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return FromUtf8(NewTestamentPassageFinder.ReferenceName, bytes.ToArray());
    });

    private NewTestamentReference(string name, string digest, Verse[] verses)
    {
        Name = name;
        Sha256 = digest;
        Verses = Array.AsReadOnly(verses);
    }

    public static NewTestamentReference Default => Bundled.Value;
    public string Name { get; }
    public string Sha256 { get; }
    public int VerseCount => Verses.Count;
    internal IReadOnlyList<Verse> Verses { get; }
    internal sealed record Verse(string Book, string Citation, string Text);

    public static NewTestamentReference FromTsv(string name, string tsv)
    {
        ArgumentNullException.ThrowIfNull(tsv);
        if (tsv.Length > MaximumBytes)
            throw new InvalidDataException("Use a GNT reference of at most 4 MiB.");
        try { return FromUtf8(name, Utf8.GetBytes(tsv)); }
        catch (EncoderFallbackException) { throw new InvalidDataException("The GNT reference must contain valid Unicode text."); }
    }

    public static NewTestamentReference FromFile(string name, string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaximumBytes)
            throw new InvalidDataException("Use a GNT reference of at most 4 MiB.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new IOException("The GNT reference changed while it was being read.");
        return FromUtf8(name, bytes);
    }

    public static NewTestamentReference FromUtf8(string name, ReadOnlySpan<byte> bytes)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl))
            throw new InvalidDataException("Give the GNT reference an edition name of 1–200 characters on one line.");
        if (bytes.Length > MaximumBytes)
            throw new InvalidDataException("Use a GNT reference of at most 4 MiB.");
        string text;
        try { text = Utf8.GetString(bytes); }
        catch (DecoderFallbackException) { throw new InvalidDataException("The GNT reference must be valid UTF-8."); }
        using var reader = new StringReader(text.TrimStart('\uFEFF'));
        var verses = new List<Verse>();
        var completedBooks = new HashSet<string>(StringComparer.Ordinal);
        string? book = null;
        int chapter = 0, verse = 0, rowNumber = 0;
        while (reader.ReadLine() is { } row)
        {
            rowNumber++;
            var fields = row.Split('\t');
            if (fields.Length != 4 || !Books.Contains(fields[0])
                || !int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out int nextChapter)
                || !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out int nextVerse)
                || nextChapter is < 1 or > 1_000 || nextVerse is < 1 or > 1_000
                || string.IsNullOrWhiteSpace(fields[3]) || fields[3].Length > 2_000
                || fields[3].Any(char.IsControl)
                || !fields[3].Any(c => char.IsLetter(c) && (c is >= '\u0370' and <= '\u03ff' or >= '\u1f00' and <= '\u1fff')))
                throw new InvalidDataException($"Invalid GNT row {rowNumber}. Use book, chapter, verse and Greek text separated by tabs, with no header.");
            if (book != fields[0])
            {
                if (!completedBooks.Add(fields[0]))
                    throw new InvalidDataException($"GNT row {rowNumber}: keep each book in one contiguous group.");
                book = fields[0];
                chapter = verse = 0;
            }
            if (nextChapter < chapter || nextChapter == chapter && nextVerse <= verse)
                throw new InvalidDataException($"GNT row {rowNumber}: chapter/verse locations must be unique and increasing within each book.");
            chapter = nextChapter; verse = nextVerse;
            verses.Add(new(book, $"{book} {chapter}:{verse}", fields[3]));
            if (verses.Count > MaximumVerses)
                throw new InvalidDataException($"Use at most {MaximumVerses:N0} GNT reference verses.");
        }
        if (verses.Count == 0) throw new InvalidDataException("The GNT reference contains no verses.");
        return new(name.Trim(), Convert.ToHexStringLower(SHA256.HashData(bytes)), verses.ToArray());
    }
}
