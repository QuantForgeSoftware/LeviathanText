using System.IO.Compression;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class NativeRevisionValueRescueTests
{
    [Theory]
    [InlineData("text", 0)]
    [InlineData("text", 1)]
    [InlineData("author", 0)]
    [InlineData("author", 1)]
    [InlineData("author-id", 0)]
    [InlineData("author-id", 1)]
    public void Null_revision_values_are_rescued_without_fabricating_scalar_length(string field, int index)
    {
        var json = JsonNode.Parse(NativeJson.Save(Fixture()))!;
        var revision = json["project"]!["objects"]![0]!["surfaces"]![0]!["revisions"]![index]!;
        if (field == "author-id") revision["author"]!["id"] = null;
        else revision[field] = null;
        var project = NativeJson.Load(json.ToJsonString());
        var canonical = NativeJson.Save(project);
        var directory = Directory.CreateTempSubdirectory("lt-revision-value-rescue-");
        try
        {
            var issues = ProjectIntegrity.Audit(project);
            var path = Path.Combine(directory.FullName, "rescue.zip");
            File.WriteAllText(path, "generated prior destination");
            var error = Record.Exception(() => ProjectBundle.Export(project, path, includeImages: true));
            var expectedCode = field == "text" ? "invalid-revision-text" : "invalid-revision-author";
            Assert.True(issues.Any(issue => issue.Code == expectedCode) && error is null,
                $"Audit codes: {string.Join(", ", issues.Select(issue => issue.Code))}; export exception: {error?.GetType().Name}.");
            Assert.Contains(issues, issue => issue.Code == "dangling-parent");
            Assert.DoesNotContain(issues, issue => issue.Code is "annotation-out-of-range" or "confidence-out-of-range"
                or "expansion-out-of-range" or "expansion-text-mismatch");
            using var archive = ZipFile.OpenRead(path);
            Assert.Equal(4, archive.Entries.Count);
            string Read(string name)
            {
                using var reader = new StreamReader(archive.GetEntry(name)!.Open());
                return reader.ReadToEnd();
            }
            Assert.Equal(canonical, Read("project.json"));
            var manifest = JsonNode.Parse(Read("manifest.json"))!;
            Assert.Equal(2, manifest["surfaces"]![0]!["revisions"]!.GetValue<int>());
            Assert.Equal(canonical, NativeJson.Save(project));
            Assert.Empty(Directory.GetFiles(directory.FullName, ".lt-bundle-*"));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Actual_empty_text_and_independent_expansion_checks_still_report()
    {
        var project = Fixture();
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        var empty = surface with { Revisions = [surface.Revisions[0] with { Text = "" }, surface.Revisions[1] with { Text = "" }] };
        var issues = ProjectIntegrity.Audit(project with { Objects = [obj with { Surfaces = [empty] }] });
        Assert.Contains(issues, issue => issue.Code == "annotation-out-of-range");
        Assert.Contains(issues, issue => issue.Code == "confidence-out-of-range");
        Assert.Contains(issues, issue => issue.Code == "expansion-out-of-range");
        Assert.DoesNotContain(issues, issue => issue.Code == "invalid-revision-text");

        var unknown = surface with
        {
            Revisions = [surface.Revisions[0], surface.Revisions[1] with { Text = null!, Layer = TextLayer.L1Diplomatic }],
            Annotations = [surface.Annotations[0] with { ExpansionRange = new ScalarRange(0, 0) }],
        };
        issues = ProjectIntegrity.Audit(project with { Objects = [obj with { Surfaces = [unknown] }] });
        Assert.Contains(issues, issue => issue.Code == "expansion-scope-mismatch");
        Assert.Contains(issues, issue => issue.Code == "expansion-out-of-range");
    }

    private static NativeProject Fixture()
    {
        var line = new EntityId(EntityKind.Line, "generated");
        var l1 = new EntityId(EntityKind.TranscriptionRevision, "generated-l1");
        var l2 = new EntityId(EntityKind.TranscriptionRevision, "generated-l2");
        var revision = new TextRevision
        {
            Id = l1, ScopeId = line, Layer = TextLayer.L1Diplomatic, Text = "α😀",
            Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch,
            ParentRevisionId = new EntityId(EntityKind.TranscriptionRevision, "generated-missing-parent"),
            GraphemeConfidences = [new GraphemeConfidenceSpan
            {
                Range = new ScalarRange(0, 1), Confidence = Confidence.Of(.5, ConfidenceScale.RawModelProbability),
            }],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated revision values",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"), Kind = "generated", Captures = [], Regions = [],
                    Lines = [new NativeLine { Id = line, RegionId = default, FrameRef = default, DiplomaticRevisionId = l1 }],
                    Revisions = [revision, revision with { Id = l2, Layer = TextLayer.L2Editorial, ParentRevisionId = null }],
                    Annotations = [new Annotation { Id = new(EntityKind.Annotation, "generated"), Kind = AnnotationKind.Abbreviation,
                        AnchoredRevisionId = l1, Range = new ScalarRange(0, 1), ExpansionRevisionId = l2,
                        ExpansionRange = new ScalarRange(0, 1), ExpansionText = "α" }],
                }],
            }],
        };
    }
}
