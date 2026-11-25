using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectRevisionContainerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-revision-container-").FullName;
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "generated");
    private static readonly EntityId LineId = new(EntityKind.Line, "generated");
    private static readonly EntityId RevisionId = new(EntityKind.TranscriptionRevision, "generated");
    private static readonly EntityId MissingId = new(EntityKind.TranscriptionRevision, "missing");

    private static NativeProject Project(bool nullEntry, bool duplicateSurface = false)
    {
        var surface = new NativeSurface
        {
            Id = SurfaceId,
            Kind = "page",
            Captures = [],
            Regions = [],
            Lines = [new NativeLine
            {
                Id = LineId, RegionId = default, FrameRef = default, DiplomaticRevisionId = RevisionId,
            }],
            Revisions = nullEntry ? [null!, new TextRevision
            {
                Id = RevisionId, ScopeId = LineId, Layer = TextLayer.L1Diplomatic, Text = "α",
                Author = new AgentRef { Id = "fixture", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch,
                ParentRevisionId = MissingId,
            }] : null!,
            Annotations = [new Annotation
            {
                Id = new(EntityKind.Annotation, "generated"), Kind = AnnotationKind.Abbreviation,
                AnchoredRevisionId = RevisionId, Range = new ScalarRange(0, 2),
                ExpansionRevisionId = MissingId, ExpansionRange = new ScalarRange(0, 1), ExpansionText = "β",
            }],
            ReviewDecisions = [new ReviewDecision
            {
                Id = "review-generated", LineId = LineId, RevisionId = RevisionId, Reviewer = "fixture",
                Outcome = ReviewOutcome.Correct, At = DateTimeOffset.UnixEpoch, CorrectedRevisionId = MissingId,
            }],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated revision container",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = duplicateSurface ? [surface, surface with { Revisions = [], Lines = [], Annotations = [], ReviewDecisions = [] }] : [surface],
            }],
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Null_revision_evidence_reports_without_hiding_valid_sibling_checks(bool nullEntry)
    {
        var native = NativeJson.Save(Project(nullEntry));
        var loaded = NativeJson.Load(native);
        Assert.Equal(native, NativeJson.Save(loaded));
        var issues = ProjectIntegrity.Audit(loaded);
        Assert.Equal(native, NativeJson.Save(loaded));
        Assert.Equal(SurfaceId.ToString(), Assert.Single(issues, issue => issue.Code == "invalid-revision-container").Scope);
        string[] expected = nullEntry
            ? ["annotation-out-of-range", "dangling-expansion", "dangling-parent", "dangling-review-correction", "invalid-revision-container"]
            : ["invalid-revision-container"];
        Assert.Equal(expected, issues.Select(issue => issue.Code).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Empty_or_omitted_revisions_keep_known_missing_reference_checks(bool omit)
    {
        var doc = JsonNode.Parse(NativeJson.Save(Project(nullEntry: false)))!;
        var surface = doc["project"]!["objects"]![0]!["surfaces"]![0]!.AsObject();
        if (omit) Assert.True(surface.Remove("revisions"));
        else surface["revisions"] = new JsonArray();
        var loaded = NativeJson.Load(doc.ToJsonString());
        var native = NativeJson.Save(loaded);
        Assert.Equal(new[] { "dangling-annotation-anchor", "dangling-expansion", "dangling-line-revision",
            "dangling-review-correction", "dangling-review-revision" },
            ProjectIntegrity.Audit(loaded).Select(issue => issue.Code).Order(StringComparer.Ordinal));
        Assert.Equal(native, NativeJson.Save(loaded));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Bundle_recovers_exact_native_revision_evidence(bool nullEntry, bool duplicateSurface)
    {
        var native = NativeJson.Save(Project(nullEntry, duplicateSurface));
        var loaded = NativeJson.Load(native);
        var path = Path.Combine(_root, "rescue.zip");
        byte[] previous = [1, 2, 3, 4];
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
            issue => issue.GetProperty("code").GetString() == "invalid-revision-container");
        using var manifest = JsonDocument.Parse(Read(archive, "manifest.json"));
        Assert.Equal("native-rescue", manifest.RootElement.GetProperty("exportMode").GetString());
        Assert.Equal(0, manifest.RootElement.GetProperty("imageFilesIncluded").GetInt32());
        var reasons = manifest.RootElement.GetProperty("exportReasons").EnumerateArray().ToArray();
        Assert.Equal(duplicateSurface ? 2 : 1, reasons.Length);
        var reason = Assert.Single(reasons, item => item.GetProperty("kind").GetString() == "invalid-revision-container");
        Assert.Equal(SurfaceId.ToString(), reason.GetProperty("id").GetString());
        Assert.Equal(1, reason.GetProperty("count").GetInt32());
        var revisions = manifest.RootElement.GetProperty("surfaces")[0].GetProperty("revisions");
        if (nullEntry) Assert.Equal(2, revisions.GetInt32());
        else Assert.Equal(JsonValueKind.Null, revisions.ValueKind);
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
