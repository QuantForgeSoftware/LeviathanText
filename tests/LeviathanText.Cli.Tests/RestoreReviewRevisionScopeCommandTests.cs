using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreReviewRevisionScopeCommandTests
{
    [Theory]
    [InlineData("wrong-reviewed-scope", false)]
    [InlineData("wrong-corrected-scope", false)]
    [InlineData("historical-same-scope", true)]
    [InlineData("historical-l2", true)]
    [InlineData("accept-no-correction", true)]
    [InlineData("dispute-retains-correction", true)]
    [InlineData("unresolved-reviewed", true)]
    [InlineData("unresolved-corrected", true)]
    [InlineData("ambiguous-reviewed", true)]
    [InlineData("ambiguous-corrected", true)]
    [InlineData("foreign-reviewed", false)]
    [InlineData("foreign-corrected", false)]
    [InlineData("foreign-same-scope-l2", true)]
    [InlineData("foreign-ambiguous", true)]
    [InlineData("local-precedence", true)]
    public void Forced_restore_rejects_a_uniquely_resolved_review_revision_in_another_scope(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-review-");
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
            var sourceBefore = Hash(source);
            var targetBefore = Hash(target);
            var sourceImageBefore = Hash(sourceImage);
            var targetImageBefore = Hash(targetImage);
            var manifestBefore = Hash(manifest);

            var exit = Program.Main(["--store", target, "restore", backup.FullName, "--force"]);

            Assert.Equal(sourceBefore, Hash(source));
            Assert.Equal(manifestBefore, Hash(manifest));
            Assert.Equal(sourceImageBefore, Hash(sourceImage));
            var published = Hash(target) == sourceBefore && Hash(targetImage) == sourceImageBefore;
            Assert.True(exit == (accepted ? 0 : 1) && published == accepted,
                $"Expected acceptance {accepted}. Actual exit {exit}, exact DB and image published {published}.");
            Assert.Equal(
                (accepted ? 0 : 1, accepted ? sourceBefore : targetBefore, accepted ? sourceImageBefore : targetImageBefore),
                (exit, Hash(target), Hash(targetImage)));
            Assert.Single(live.GetDirectories());
        }
        finally { root.Delete(recursive: true); }
    }

    private static NativeProject Generated(string scenario)
    {
        var a = new EntityId(EntityKind.Line, "generated-a");
        var b = new EntityId(EntityKind.Line, "generated-b");
        var otherLine = new EntityId(EntityKind.Line, "generated-foreign");
        var reviewed = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "reviewed"), ScopeId = a,
            Layer = scenario == "historical-l2" ? TextLayer.L2Editorial : TextLayer.L1Diplomatic,
            Text = "GENERATED", CreatedAt = DateTimeOffset.UnixEpoch,
            Author = new AgentRef { Id = "generated", IsModel = false },
        };
        var corrected = reviewed with
        {
            Id = new(EntityKind.TranscriptionRevision, "corrected"), Text = "REVIEWED",
        };
        var foreign = reviewed with { Id = new(EntityKind.TranscriptionRevision, "other-line"), ScopeId = b };
        var missing = new EntityId(EntityKind.TranscriptionRevision, "unresolved");
        var decision = new ReviewDecision
        {
            Id = "generated-review", LineId = a, Reviewer = "generated",
            Outcome = scenario switch
            {
                "accept-no-correction" => ReviewOutcome.Accept,
                "dispute-retains-correction" => ReviewOutcome.Dispute,
                _ => ReviewOutcome.Correct,
            },
            At = DateTimeOffset.UnixEpoch,
            RevisionId = scenario switch
            {
                "wrong-reviewed-scope" => foreign.Id,
                "unresolved-reviewed" => missing,
                _ => reviewed.Id,
            },
            CorrectedRevisionId = scenario switch
            {
                "wrong-corrected-scope" => foreign.Id,
                "unresolved-corrected" => missing,
                "accept-no-correction" => null,
                _ => corrected.Id,
            },
        };
        var revisions = scenario switch
        {
            "ambiguous-reviewed" => new[] { reviewed, corrected, foreign, reviewed with { ScopeId = b } },
            "ambiguous-corrected" => new[] { reviewed, corrected, foreign, corrected with { ScopeId = b } },
            "foreign-reviewed" or "foreign-same-scope-l2" or "foreign-ambiguous" => new[] { corrected, foreign },
            "foreign-corrected" => new[] { reviewed, foreign },
            _ => new[] { reviewed, corrected, foreign },
        };
        var surface = new NativeSurface
        {
            Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = a, RegionId = default, FrameRef = default },
                     new NativeLine { Id = b, RegionId = default, FrameRef = default }],
            Revisions = revisions, ReviewDecisions = [decision],
        };
        var other = new NativeSurface
        {
            Id = new(EntityKind.Surface, "other"), Kind = "page", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = otherLine, RegionId = default, FrameRef = default }],
            Revisions = scenario switch
            {
                "foreign-reviewed" or "local-precedence" => [reviewed with { ScopeId = otherLine }],
                "foreign-corrected" => [corrected with { ScopeId = otherLine }],
                "foreign-same-scope-l2" => [reviewed with { Layer = TextLayer.L2Editorial }],
                "foreign-ambiguous" => [reviewed with { ScopeId = otherLine }, reviewed with { ScopeId = otherLine, Text = "other claim" }],
                _ => [],
            },
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects =
            [
                new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [surface] },
                new NativeObject { Id = new(EntityKind.PhysicalObject, "other"), Surfaces = [other] },
            ],
        };
    }

    private static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
