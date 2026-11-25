using System.IO.Compression;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class NativeDuplicateRevisionRescueTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Duplicate_revision_within_surface_has_exact_native_rescue(bool distinctText, bool includeImages)
    {
        var project = Fixture(duplicateOnSameSurface: true, distinctText);
        var canonical = NativeJson.Save(project);
        Assert.Contains(ProjectIntegrity.Audit(project), issue => issue.Code == "duplicate-id");
        var directory = Directory.CreateTempSubdirectory("lt-duplicate-revision-");
        try
        {
            var path = Path.Combine(directory.FullName, "rescue.zip");
            File.WriteAllText(path, "generated previous destination");
            var error = Record.Exception(() => ProjectBundle.Export(project, path, includeImages));
            Assert.True(error is null, $"Bundle export failed: {error?.GetType().Name}.");
            using var archive = ZipFile.OpenRead(path);
            Assert.Equal(4, archive.Entries.Count);
            Assert.Equal(canonical, Read(archive, "project.json"));
            var manifest = JsonNode.Parse(Read(archive, "manifest.json"))!;
            Assert.Equal("native-rescue", manifest["exportMode"]!.GetValue<string>());
            var reason = Assert.Single(manifest["exportReasons"]!.AsArray())!;
            Assert.Equal("revision-id", reason["kind"]!.GetValue<string>());
            Assert.Equal("rev-generated", reason["id"]!.GetValue<string>());
            Assert.Equal(2, reason["count"]!.GetValue<int>());
            Assert.Empty(Directory.GetFiles(directory.FullName, ".lt-bundle-*"));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Cross_surface_duplicate_stays_visible_to_audit_and_keeps_existing_export()
    {
        var project = Fixture(duplicateOnSameSurface: false, distinctText: true);
        Assert.Contains(ProjectIntegrity.Audit(project), issue => issue.Code == "duplicate-id");
        var directory = Directory.CreateTempSubdirectory("lt-cross-surface-revision-");
        try
        {
            var path = Path.Combine(directory.FullName, "full.zip");
            ProjectBundle.Export(project, path);
            using var archive = ZipFile.OpenRead(path);
            Assert.NotNull(archive.GetEntry("training-export.json"));
            Assert.Null(archive.GetEntry("exports-omitted.json"));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static string Read(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    private static NativeProject Fixture(bool duplicateOnSameSurface, bool distinctText)
    {
        var revisionId = new EntityId(EntityKind.TranscriptionRevision, "generated");
        NativeSurface Surface(string suffix, string text)
        {
            var line = new EntityId(EntityKind.Line, suffix);
            return new NativeSurface
            {
                Id = new(EntityKind.Surface, suffix), Kind = "generated", Captures = [], Regions = [],
                Lines = [new NativeLine { Id = line, FrameRef = default, RegionId = default, DiplomaticRevisionId = revisionId }],
                Revisions = [new TextRevision
                {
                    Id = revisionId, ScopeId = line, Text = text, Layer = TextLayer.L1Diplomatic,
                    Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch,
                }],
            };
        }
        var first = Surface("first", "α");
        var secondText = distinctText ? "β" : "α";
        IReadOnlyList<NativeSurface> surfaces = duplicateOnSameSurface
            ? [first with { Revisions = [first.Revisions[0], first.Revisions[0] with { Text = secondText }] }]
            : [first, Surface("second", secondText)];
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated duplicate revision",
            Objects = [new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = surfaces }],
        };
    }
}
