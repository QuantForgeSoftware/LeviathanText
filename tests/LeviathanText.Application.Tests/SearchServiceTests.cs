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
}
