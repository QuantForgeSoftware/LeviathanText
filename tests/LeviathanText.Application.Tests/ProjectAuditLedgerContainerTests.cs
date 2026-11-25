using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectAuditLedgerContainerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-audit-ledger-").FullName;
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "generated");

    private static string Code(bool review) => review ? "invalid-review-container" : "invalid-retraction-container";

    private static NativeProject Project(bool review, bool nullEntry, bool duplicateSurface = false)
    {
        var retraction = new AnnotationRetraction
        {
            Id = "generated-retraction",
            AnnotationId = new(EntityKind.Annotation, "missing"),
            Reviewer = "fixture",
            At = DateTimeOffset.UnixEpoch,
        };
        var decision = new ReviewDecision
        {
            Id = "generated-review",
            LineId = new(EntityKind.Line, "missing"),
            RevisionId = new(EntityKind.TranscriptionRevision, "missing"),
            Reviewer = "fixture",
            Outcome = ReviewOutcome.Accept,
            At = DateTimeOffset.UnixEpoch,
        };
        var surface = new NativeSurface
        {
            Id = SurfaceId,
            Kind = "page",
            Captures = [],
            Regions = [],
            Lines = [],
            AnnotationRetractions = review ? [] : nullEntry ? [null!, retraction] : null!,
            ReviewDecisions = review ? nullEntry ? [null!, decision] : null! : [],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated audit ledger evidence",
            Version = 7,
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = duplicateSurface ? [surface, surface with { AnnotationRetractions = [], ReviewDecisions = [] }] : [surface],
            }],
        };
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Audit_reports_null_history_and_continues_valid_siblings(bool review, bool nullEntry)
    {
        var native = NativeJson.Save(Project(review, nullEntry));
        var loaded = NativeJson.Load(native);
        Assert.Equal(native, NativeJson.Save(loaded));

        var issues = ProjectIntegrity.Audit(loaded);
        var invalid = Assert.Single(issues, issue => issue.Code == Code(review));
        Assert.Equal(SurfaceId.ToString(), invalid.Scope);
        Assert.Equal(native, NativeJson.Save(loaded));

        if (!nullEntry) Assert.Single(issues);
        else if (review)
        {
            Assert.Equal(3, issues.Count);
            Assert.Single(issues, issue => issue.Code == "dangling-review-line");
            Assert.Single(issues, issue => issue.Code == "dangling-review-revision");
        }
        else
        {
            Assert.Equal(2, issues.Count);
            Assert.Single(issues, issue => issue.Code == "dangling-retraction");
        }
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void Bundle_preserves_native_history_and_records_rescue_reason(bool review, bool nullEntry, bool duplicateSurface)
    {
        var native = NativeJson.Save(Project(review, nullEntry, duplicateSurface));
        var loaded = NativeJson.Load(native);
        var path = Path.Combine(_root, "generated.zip");
        byte[] previous = [1, 3, 5, 7];
        File.WriteAllBytes(path, previous);

        var error = Record.Exception(() => ProjectBundle.Export(loaded, path, includeImages: true));
        Assert.Equal(native, NativeJson.Save(loaded));
        Assert.Empty(Directory.EnumerateFiles(_root, ".lt-bundle-*.tmp"));
        if (error is not null) Assert.Equal(previous, File.ReadAllBytes(path));
        Assert.Null(error);

        using var archive = ZipFile.OpenRead(path);
        Assert.Equal(new[] { "exports-omitted.json", "integrity.json", "manifest.json", "project.json" },
            archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));
        Assert.Equal(Encoding.UTF8.GetBytes(native), Read(archive, "project.json"));
        using var integrity = JsonDocument.Parse(Read(archive, "integrity.json"));
        Assert.Single(integrity.RootElement.EnumerateArray(),
            issue => issue.GetProperty("code").GetString() == Code(review));
        using var manifest = JsonDocument.Parse(Read(archive, "manifest.json"));
        Assert.Equal("native-rescue", manifest.RootElement.GetProperty("exportMode").GetString());
        Assert.Equal(0, manifest.RootElement.GetProperty("imageFilesIncluded").GetInt32());
        var reasons = manifest.RootElement.GetProperty("exportReasons").EnumerateArray().ToArray();
        Assert.Equal(duplicateSurface ? 2 : 1, reasons.Length);
        var reason = Assert.Single(reasons, item => item.GetProperty("kind").GetString() == Code(review));
        Assert.Equal(SurfaceId.ToString(), reason.GetProperty("id").GetString());
        Assert.Equal(1, reason.GetProperty("count").GetInt32());
    }

    [Fact]
    public void Omitted_optional_ledgers_stay_healthy()
    {
        var root = JsonNode.Parse(NativeJson.Save(Project(review: false, nullEntry: false)))!;
        var surface = root["project"]!["objects"]![0]!["surfaces"]![0]!.AsObject();
        Assert.True(surface.Remove("annotationRetractions"));
        Assert.True(surface.Remove("reviewDecisions"));
        var loaded = NativeJson.Load(root.ToJsonString());
        var native = NativeJson.Save(loaded);
        Assert.Empty(ProjectIntegrity.Audit(loaded));
        Assert.Equal(native, NativeJson.Save(loaded));
    }

    private static byte[] Read(ZipArchive archive, string name)
    {
        using var stream = archive.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
