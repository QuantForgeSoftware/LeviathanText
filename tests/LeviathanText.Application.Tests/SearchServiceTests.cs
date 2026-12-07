using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class SearchServiceTests
{
    private static NativeProject ProjectWith(params (string LineId, string Text)[] lines)
    {
        var baseProject = SampleProjectBuilder.Build();
        var surface = baseProject.Objects[0].Surfaces[0];
        var revisions = new List<TextRevision>();
        var nativeLines = new List<NativeLine>();
        foreach (var (lineId, text) in lines)
        {
            var id = new EntityId(EntityKind.Line, lineId);
            var revision = new TextRevision
            {
                Id = new EntityId(EntityKind.TranscriptionRevision, "rev-" + lineId),
                ScopeId = id,
                Layer = TextLayer.L1Diplomatic,
                Author = SampleProjectBuilder.Agent,
                CreatedAt = DateTimeOffset.UtcNow,
                Text = text,
            };
            revisions.Add(revision);
            nativeLines.Add(new NativeLine
            {
                Id = id,
                RegionId = surface.Regions[0].Id,
                FrameRef = surface.Captures[0].Id,
                DiplomaticRevisionId = revision.Id,
            });
        }
        return baseProject with
        {
            Objects = [baseProject.Objects[0] with
            {
                Surfaces = [surface with { Lines = nativeLines, Revisions = revisions }],
            }],
        };
    }

    [Fact]
    public void Literal_search_reports_scalar_ranges()
    {
        var project = ProjectWith(("ln1", "α\u0305λ\u0305α\u0305νθρωπ"), ("ln2", "καὶ ἐγένετο φῶς"));
        var result = SearchService.Search(project, "νθρωπ");
        var hit = Assert.Single(result.Hits);
        Assert.Equal(new ScalarRange(6, 11), hit.Match); // overbars count as scalars
        Assert.Equal(TextLayer.L1Diplomatic, hit.Layer);
    }

    [Fact]
    public void Base_search_ignores_marks_and_case_and_maps_back_to_stored_offsets()
    {
        var project = ProjectWith(("ln1", "ἄνθρωπος"));
        var result = SearchService.Search(project, "ΑΝΘΡ", "base");
        var hit = Assert.Single(result.Hits);
        Assert.Equal(0, hit.Match.Start);
        Assert.True(hit.Match.End >= 3);
        // The stored text is untouched (search never rewrites).
        Assert.Equal("ἄνθρωπος", project.Objects[0].Surfaces[0].Revisions[0].Text);
    }

    [Fact]
    public void Literal_search_does_not_match_across_marks()
    {
        var project = ProjectWith(("ln1", "ἄνθρωπος"));
        Assert.Empty(SearchService.Search(project, "ανθρωπ").Hits);
    }

    [Fact]
    public void Invalid_or_empty_queries_are_rejected()
    {
        var project = ProjectWith(("ln1", "αβγ"));
        Assert.Throws<LeviathanException>(() => SearchService.Search(project, "  "));
        var ex = Assert.Throws<LeviathanException>(() => SearchService.Search(project, "a", "regex"));
        Assert.Equal(ErrorCode.StageContractViolation, ex.Error.Code);
    }

    [Theory]
    [InlineData("\u0301", "αβγ")]
    [InlineData("\u0301", "\u0300")]
    [InlineData("\u0301", "")]
    [InlineData("\u0301", null)]
    [InlineData(" \u20dd ", "α β")]
    public void Base_search_refuses_queries_without_folded_characters(string query, string? stored)
    {
        var project = stored is null ? ProjectWith() : ProjectWith(("generated", stored));
        var native = NativeJson.Save(project);

        var error = Assert.Throws<LeviathanException>(() => SearchService.Search(project, query, "base"));

        Assert.Equal(ErrorCode.StageContractViolation, error.Error.Code);
        Assert.Equal("search", error.Error.Scope);
        Assert.Equal(native, NativeJson.Save(project));
    }

    [Fact]
    public void Literal_search_keeps_marks_as_exact_scalar_queries()
    {
        var project = ProjectWith(("generated", "α\u0301β"));

        var hit = Assert.Single(SearchService.Search(project, "\u0301", "literal").Hits);

        Assert.Equal(new ScalarRange(1, 2), hit.Match);
        Assert.Equal(3, hit.ScalarLength);
    }

    [Theory]
    [InlineData("α\u0301ς", "ΆΣ")]
    [InlineData("α\u0301σ", "ΆΣ")]
    [InlineData("\U00010428\u0301β", "\U00010400Β")]
    public void Base_search_ignores_simple_case_and_preserves_scalar_range(string stored, string query)
    {
        var project = ProjectWith(("generated", stored));
        var native = NativeJson.Save(project);
        var hit = Assert.Single(SearchService.Search(project, query, "base").Hits);

        Assert.Equal(new ScalarRange(0, 3), hit.Match);
        Assert.Equal(3, hit.ScalarLength);
        Assert.Empty(SearchService.Search(project, query, "literal").Hits);
        Assert.Equal(native, NativeJson.Save(project));
    }

    [Fact]
    public void Current_diplomatic_search_uses_the_bound_head_and_retains_scalar_ranges()
    {
        var project = ProjectWith(("ln1", "history"));
        var page = project.Objects[0].Surfaces[0];
        var original = page.Revisions.Single();
        var current = original with
        {
            Id = new(EntityKind.TranscriptionRevision, "rev-current"),
            Text = "📖α\u0301ς",
            CreatedAt = original.CreatedAt.AddSeconds(1),
        };
        var unbound = original with
        {
            Id = new(EntityKind.TranscriptionRevision, "rev-unbound"),
            CreatedAt = original.CreatedAt.AddSeconds(2),
        };
        var raw = unbound with { Id = new(EntityKind.TranscriptionRevision, "rev-raw"), Layer = TextLayer.L0RawRecognition };
        var editorial = unbound with { Id = new(EntityKind.TranscriptionRevision, "rev-edition"), Layer = TextLayer.L2Editorial };
        project = WithSurfaces(project, page with
        {
            Lines = [page.Lines.Single() with { DiplomaticRevisionId = current.Id }],
            Revisions = [original, current, unbound, raw, editorial],
        });
        var before = NativeJson.Save(project);

        Assert.Equal(new[] { original.Id, unbound.Id, raw.Id, editorial.Id },
            SearchService.Search(project, "history").Hits.Select(hit => hit.RevisionId));
        Assert.Empty(SearchService.Search(project, "history", "literal", SearchService.CurrentDiplomaticScope).Hits);
        var literal = Assert.Single(SearchService.Search(project, "📖α\u0301", "literal", SearchService.CurrentDiplomaticScope).Hits);
        var folded = Assert.Single(SearchService.Search(project, "ΆΣ", "base", SearchService.CurrentDiplomaticScope).Hits);
        Assert.Equal(current.Id, literal.RevisionId);
        Assert.Equal(new ScalarRange(0, 3), literal.Match);
        Assert.Equal(new ScalarRange(1, 4), folded.Match);
        Assert.Equal(4, folded.ScalarLength);
        Assert.Equal(before, NativeJson.Save(project));
    }

    [Theory]
    [InlineData("no-head")]
    [InlineData("missing")]
    [InlineData("other-line")]
    [InlineData("other-layer")]
    [InlineData("duplicate")]
    [InlineData("blank")]
    [InlineData("space")]
    public void Invalid_or_empty_current_readings_do_not_fall_back_to_history(string binding)
    {
        var project = ProjectWith(("ln1", "history"));
        var page = project.Objects[0].Surfaces[0];
        var history = page.Revisions.Single();
        var head = history with { Id = new(EntityKind.TranscriptionRevision, "rev-head") };
        head = binding switch
        {
            "other-line" => head with { ScopeId = new(EntityKind.Line, "ln-other") },
            "other-layer" => head with { Layer = TextLayer.L0RawRecognition },
            "blank" => head with { Text = "" },
            "space" => head with { Text = "  " },
            _ => head,
        };
        var line = page.Lines.Single() with { DiplomaticRevisionId = binding == "no-head" ? null : head.Id };
        project = WithSurfaces(project, page with
        {
            Lines = [line],
            Revisions = binding switch
            {
                "no-head" or "missing" => [history],
                "duplicate" => [history, head, head],
                _ => [history, head],
            },
        });

        Assert.Empty(SearchService.Search(project, "history", "literal", SearchService.CurrentDiplomaticScope).Hits);
        Assert.Contains(SearchService.Search(project, "history").Hits, hit => hit.RevisionId == history.Id);
    }

    [Fact]
    public void Current_diplomatic_search_requires_a_unique_revision_on_the_lines_current_page()
    {
        var project = ProjectWith(("ln1", "moved"));
        var origin = project.Objects[0].Surfaces[0];
        var destination = origin with { Id = new(EntityKind.Surface, "surf-destination") };
        var unplaced = origin with { Lines = [] };
        var stale = WithSurfaces(project, unplaced, destination with { Revisions = [] });
        var moved = WithSurfaces(project, unplaced with { Revisions = [] }, destination);
        var duplicate = WithSurfaces(project, unplaced, destination);
        var duplicateLine = WithSurfaces(project, origin with { Revisions = [] }, destination);

        Assert.Empty(SearchService.Search(stale, "moved", "literal", SearchService.CurrentDiplomaticScope).Hits);
        Assert.Equal(origin.Id, Assert.Single(SearchService.Search(stale, "moved").Hits).SurfaceId);
        Assert.Equal(destination.Id,
            Assert.Single(SearchService.Search(moved, "moved", "literal", SearchService.CurrentDiplomaticScope).Hits).SurfaceId);
        Assert.Empty(SearchService.Search(duplicate, "moved", "literal", SearchService.CurrentDiplomaticScope).Hits);
        Assert.Empty(SearchService.Search(duplicateLine, "moved", "literal", SearchService.CurrentDiplomaticScope).Hits);
    }

    [Fact]
    public void Workspace_search_retains_project_identity_and_exact_current_unicode_matches()
    {
        var first = ProjectWith(("shared-line", "📖α\u0301ς")) with
        {
            Id = new(EntityKind.Collection, "first"), Name = "First",
        };
        var second = ProjectWith(("shared-line", "ΑΣ")) with
        {
            Id = new(EntityKind.Collection, "second"), Name = "Second",
        };
        var result = SearchService.SearchWorkspace([first, second], "ΑΣ", "base");

        Assert.Equal(2, result.TotalHits);
        Assert.False(result.Truncated);
        Assert.Equal(new[] { first.Id, second.Id }, result.Hits.Select(row => row.ProjectId));
        Assert.Equal(new[] { "First", "Second" }, result.Hits.Select(row => row.ProjectName));
        Assert.Equal(result.Hits[0].Hit.LineId, result.Hits[1].Hit.LineId);
        Assert.Equal(new ScalarRange(1, 4), result.Hits[0].Hit.Match);
        Assert.Single(SearchService.SearchWorkspace([first, second], "ΑΣ").Hits);
    }

    [Fact]
    public void Workspace_search_counts_all_matches_but_applies_one_global_hit_limit()
    {
        var first = ProjectWith(Enumerable.Range(0, 120).Select(i => ($"line-{i}", "word")).ToArray()) with
        {
            Id = new(EntityKind.Collection, "first"),
        };
        var second = ProjectWith(Enumerable.Range(0, 110).Select(i => ($"line-{i}", "word")).ToArray()) with
        {
            Id = new(EntityKind.Collection, "second"),
        };

        var result = SearchService.SearchWorkspace([first, second], "word");

        Assert.Equal(230, result.TotalHits);
        Assert.True(result.Truncated);
        Assert.Equal(200, result.Hits.Count);
        Assert.All(result.Hits.Take(120), row => Assert.Equal(first.Id, row.ProjectId));
        Assert.All(result.Hits.Skip(120), row => Assert.Equal(second.Id, row.ProjectId));
    }

    private static NativeProject WithSurfaces(NativeProject project, params NativeSurface[] surfaces) =>
        project with { Objects = [project.Objects[0] with { Surfaces = surfaces }] };
}
