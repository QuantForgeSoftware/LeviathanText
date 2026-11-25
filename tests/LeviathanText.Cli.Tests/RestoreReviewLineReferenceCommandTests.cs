using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

/// <summary>Checksum-valid generated force-restore preservation; no image/model/fitting access.</summary>
public sealed class RestoreReviewLineReferenceCommandTests
{
    [Theory]
    [InlineData("foreign-line", false)]
    [InlineData("foreign-line-same-surface-id", false)]
    [InlineData("foreign-line-local-revision", false)]
    [InlineData("foreign-line-missing-revision", false)]
    [InlineData("local-line", true)]
    [InlineData("local-line-foreign-revision-token", true)]
    [InlineData("local-precedence", true)]
    [InlineData("ambiguous-foreign", true)]
    [InlineData("unresolved", true)]
    [InlineData("deleted-legacy", true)]
    public void Forced_restore_refuses_foreign_review_line_targets_before_publication(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-review-line-");
        try
        {
            var backup = root.CreateSubdirectory("backup");
            var live = root.CreateSubdirectory("live");
            var source = Path.Combine(backup.FullName, "store.db");
            var target = Path.Combine(live.FullName, "store.db");
            using (var store = new LocalStore(source)) store.SaveProject(Generated(scenario));
            using (var store = new LocalStore(target))
                store.SaveProject(new NativeProject { Id = new(EntityKind.Collection, "retained"), Name = "Retained", Objects = [] });
            var sourceImage = Cache(backup, [1, 2, 3]);
            var targetImage = Cache(live, [4, 5, 6]);
            var manifest = Path.Combine(backup.FullName, "backup-manifest.json");
            File.WriteAllText(manifest, JsonSerializer.Serialize(new
            {
                storeChecksum = Hash(source),
                images = new[] { new { name = "view.cache", sha256 = Hash(sourceImage), size = 3 } },
            }));
            var sourceBefore = File.ReadAllBytes(source);
            var targetBefore = File.ReadAllBytes(target);
            var sourceImageBefore = File.ReadAllBytes(sourceImage);
            var targetImageBefore = File.ReadAllBytes(targetImage);
            var manifestBefore = File.ReadAllBytes(manifest);

            var exit = Program.Main(["--store", target, "restore", backup.FullName, "--force"]);

            Assert.Equal(sourceBefore, File.ReadAllBytes(source));
            Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
            Assert.Equal(sourceImageBefore, File.ReadAllBytes(sourceImage));
            var published = File.ReadAllBytes(target).AsSpan().SequenceEqual(sourceBefore)
                && File.ReadAllBytes(targetImage).AsSpan().SequenceEqual(sourceImageBefore);
            Assert.True(exit == (accepted ? 0 : 1) && published == accepted,
                $"Scenario {scenario}: expected acceptance {accepted}, actual exit {exit}, exact DB and image published {published}.");
            Assert.Equal(accepted ? sourceBefore : targetBefore, File.ReadAllBytes(target));
            Assert.Equal(accepted ? sourceImageBefore : targetImageBefore, File.ReadAllBytes(targetImage));
            Assert.Single(live.GetDirectories());
        }
        finally { root.Delete(recursive: true); }
    }

    static NativeProject Generated(string scenario)
    {
        var lineId = new EntityId(EntityKind.Line, "reviewed-line");
        var revisionId = new EntityId(EntityKind.TranscriptionRevision, "reviewed-revision");
        var target = scenario switch
        {
            "unresolved" => new EntityId(EntityKind.Line, "outside-inventory"),
            "deleted-legacy" => new EntityId(EntityKind.Line, "deleted-before-current-inventory"),
            _ => lineId,
        };
        var local = new NativeSurface
        {
            Id = new(EntityKind.Surface, "ledger"), Kind = "page", Captures = [], Regions = [],
            Lines = scenario is "local-line" or "local-line-foreign-revision-token" or "local-precedence"
                ? [Line(lineId)] : [],
            Revisions = scenario is "foreign-line-local-revision" or "unresolved" or "deleted-legacy"
                ? [Revision(revisionId, target)] : scenario == "local-line-foreign-revision-token" ? [] : [Revision(revisionId, lineId)],
            ReviewDecisions = [Decision(target, revisionId)],
        };
        var foreign = new NativeSurface
        {
            Id = scenario == "foreign-line-same-surface-id" ? local.Id : new(EntityKind.Surface, "owner"),
            Kind = "page", Captures = [], Regions = [], Lines = [Line(lineId)],
            Revisions = scenario is "foreign-line-missing-revision" or "unresolved" or "deleted-legacy"
                ? [] : [Revision(revisionId, lineId)],
        };
        var surfaces = scenario == "ambiguous-foreign"
            ? new[] { foreign, foreign with { Id = new(EntityKind.Surface, "second-owner") } }
            : new[] { foreign };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects =
            [
                new NativeObject { Id = new(EntityKind.PhysicalObject, "ledger"), Surfaces = [local] },
                new NativeObject { Id = new(EntityKind.PhysicalObject, "foreign"), Surfaces = surfaces },
            ],
        };
    }

    static NativeLine Line(EntityId id) => new() { Id = id, RegionId = default, FrameRef = default };
    static TextRevision Revision(EntityId id, EntityId scope) => new()
    {
        Id = id, ScopeId = scope, Layer = TextLayer.L1Diplomatic, Text = "GENERATED",
        CreatedAt = DateTimeOffset.UnixEpoch, Author = new AgentRef { Id = "generated", IsModel = false },
    };
    static ReviewDecision Decision(EntityId lineId, EntityId revisionId) => new()
    {
        Id = "generated-review", LineId = lineId, RevisionId = revisionId, Reviewer = "generated",
        Outcome = ReviewOutcome.Accept, At = DateTimeOffset.UnixEpoch,
    };

    static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }
    static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
