using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Infrastructure.Tests;

/// <summary>Generated restore-admission controls; no images, models, providers or fitting.</summary>
public sealed class BackupReviewLineReferenceTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-backup-review-line-").FullName;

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
    [InlineData("no-review", true)]
    public void Review_history_may_not_name_a_uniquely_claimed_foreign_line(string scenario, bool accepted)
    {
        var file = Path.Combine(root, scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(Generated(scenario));
        byte[] before = File.ReadAllBytes(file);

        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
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
            ReviewDecisions = scenario == "no-review" ? [] : [Decision(target, revisionId)],
        };
        var foreign = new NativeSurface
        {
            Id = scenario == "foreign-line-same-surface-id" ? local.Id : new(EntityKind.Surface, "owner"),
            Kind = "page", Captures = [], Regions = [], Lines = [Line(lineId)],
            Revisions = scenario is "foreign-line-missing-revision" or "unresolved" or "deleted-legacy" or "no-review"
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

    public void Dispose() => Directory.Delete(root, recursive: true);
}
