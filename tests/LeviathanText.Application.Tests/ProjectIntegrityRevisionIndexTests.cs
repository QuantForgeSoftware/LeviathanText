using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectIntegrityRevisionIndexTests
{
    private static readonly EntityId Surface = new(EntityKind.Surface, "revision-index");
    private static readonly EntityId OtherScope = new(EntityKind.Line, "revision-index-other");
    private static EntityId RevisionId(int value) => new(EntityKind.TranscriptionRevision, $"generated-{value}");

    private static TextRevision Revision(int id, int? parent, EntityId? scope = null,
        TextLayer layer = TextLayer.L1Diplomatic) => new()
    {
        Id = RevisionId(id), ParentRevisionId = parent is { } value ? RevisionId(value) : null,
        ScopeId = scope ?? Surface, Layer = layer, Author = new AgentRef { Id = "generated", IsModel = false },
        CreatedAt = DateTimeOffset.UnixEpoch, Text = "α\u0313β",
    };

    private static NativeProject Project(IReadOnlyList<TextRevision> revisions) => new()
    {
        Id = new(EntityKind.Collection, "revision-index"),
        Name = "Generated revision index",
        Objects = [new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "revision-index"),
            Surfaces = [new NativeSurface { Id = Surface, Kind = "codex-page", Captures = [], Regions = [],
                Lines = [], Revisions = revisions }],
        }],
    };

    // Independent executable reference for the former per-revision walk. Keep
    // order and first duplicate semantics, including direct mismatch priority.
    private static (string Code, string Scope)[] FormerWalk(IReadOnlyList<TextRevision> rows)
    {
        var first = new Dictionary<EntityId, TextRevision>();
        foreach (var row in rows) first.TryAdd(row.Id, row);
        var results = new List<(string, string)>();
        foreach (var row in rows)
        {
            if (row.ParentRevisionId is not { } id) continue;
            if (!first.TryGetValue(id, out var parent))
                results.Add(("dangling-parent", row.Id.ToString()));
            else if (row.ScopeId != parent.ScopeId || row.Layer != parent.Layer)
                results.Add(("parent-scope-mismatch", row.Id.ToString()));
            else
            {
                var seen = new HashSet<EntityId> { row.Id };
                TextRevision? cursor = parent;
                while (cursor is not null)
                {
                    if (!seen.Add(cursor.Id))
                    {
                        results.Add(("revision-cycle", row.Id.ToString()));
                        break;
                    }
                    cursor = cursor.ParentRevisionId is { } next ? first.GetValueOrDefault(next) : null;
                }
            }
        }
        return results.ToArray();
    }

    private static (string Code, string Scope)[] Findings(NativeProject project) => ProjectIntegrity.Audit(project)
        .Where(issue => issue.Code is "dangling-parent" or "parent-scope-mismatch" or "revision-cycle")
        .Select(issue => (issue.Code, issue.Scope)).ToArray();

    [Fact]
    public void Duplicate_alternate_parent_and_deeper_cross_layer_cycle_keep_original_findings()
    {
        TextRevision[] rows = [
            Revision(0, null), Revision(1, 0), Revision(0, 1),
            Revision(2, 3), Revision(3, 4), Revision(4, 3, layer: TextLayer.L2Editorial),
            Revision(5, 6), Revision(6, 5, OtherScope), Revision(7, 99),
        ];
        var project = Project(rows);
        var before = NativeJson.Save(project);
        Assert.Equal(FormerWalk(rows), Findings(project));
        Assert.Equal(new[] { ("revision-cycle", RevisionId(0).ToString()), ("revision-cycle", RevisionId(2).ToString()) },
            Findings(project).Where(issue => issue.Code == "revision-cycle").ToArray());
        Assert.Equal(before, NativeJson.Save(project));
    }

    [Fact]
    public void Generated_graphs_match_the_former_ordered_findings()
    {
        var random = new Random(10801);
        for (var trial = 0; trial < 400; trial++)
        {
            var size = random.Next(1, 70);
            var rows = Enumerable.Range(0, size).Select(_ => Revision(random.Next(size),
                random.Next(4) == 0 ? null : random.Next(size + 3),
                random.Next(3) == 0 ? OtherScope : Surface,
                random.Next(3) == 0 ? TextLayer.L2Editorial : TextLayer.L1Diplomatic)).ToArray();
            Assert.Equal(FormerWalk(rows), Findings(Project(rows)));
        }
    }

    [Fact]
    public void Anchored_annotations_keep_per_revision_order_for_duplicate_revision_rows()
    {
        var project = Project([Revision(0, null), Revision(1, null) with { Text = "x" }, Revision(0, null) with { Text = "x" }]);
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        static Annotation Mark(string id, int revision) => new()
        {
            Id = new(EntityKind.Annotation, id), Kind = AnnotationKind.Unclear,
            AnchoredRevisionId = RevisionId(revision), Range = new ScalarRange(0, 2),
        };
        var annotations = new[] { Mark("first-on-zero", 0), Mark("on-one", 1), Mark("second-on-zero", 0), Mark("orphan", 99) };
        project = project with { Objects = [obj with { Surfaces = [surface with { Annotations = annotations }] }] };
        var before = NativeJson.Save(project);
        var issues = ProjectIntegrity.Audit(project).Where(issue => issue.Code == "annotation-out-of-range");
        Assert.Equal(new[] { "ann-on-one", "ann-first-on-zero", "ann-second-on-zero" }, issues.Select(issue => issue.Scope));
        Assert.Equal(before, NativeJson.Save(project));
    }

    [Fact]
    public void Long_chain_with_ordered_ancestry_has_no_findings_and_keeps_native_bytes()
    {
        var rows = Enumerable.Range(0, 4096).Select(index => Revision(index, index == 0 ? null : index - 1))
            .Reverse().ToArray();
        var project = Project(rows);
        var before = NativeJson.Save(project);
        Assert.Empty(ProjectIntegrity.Audit(project));
        Assert.Equal(before, NativeJson.Save(project));
    }
}
