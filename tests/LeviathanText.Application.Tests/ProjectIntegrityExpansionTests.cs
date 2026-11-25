using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectIntegrityExpansionTests
{
    static readonly EntityId Line = new(EntityKind.Line, "generated");
    static readonly EntityId Anchor = new(EntityKind.TranscriptionRevision, "l1");
    static readonly EntityId Expansion = new(EntityKind.TranscriptionRevision, "l2");
    static NativeProject Fixture(Func<NativeSurface, NativeSurface>? change = null)
    {
        var revision = new TextRevision { Id = Anchor, ScopeId = Line, Layer = TextLayer.L1Diplomatic, Text = "αβ",
            Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch };
        var surface = new NativeSurface { Id = new(EntityKind.Surface, "generated"), Kind = "generated", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = Line, RegionId = default, FrameRef = default, DiplomaticRevisionId = Anchor }],
            Revisions = [revision, revision with { Id = Expansion, Layer = TextLayer.L2Editorial, Text = "xα\u0313\u0301😀y" }],
            Annotations = [new Annotation { Id = new(EntityKind.Annotation, "generated"), Kind = AnnotationKind.Abbreviation,
                AnchoredRevisionId = Anchor, Range = new ScalarRange(0, 1), ExpansionRevisionId = Expansion,
                ExpansionRange = new ScalarRange(1, 5), ExpansionText = "α\u0313\u0301😀" }] };
        return new NativeProject { Id = new(EntityKind.Collection, "generated"), Name = "Generated audit", Objects = [new NativeObject {
            Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [change?.Invoke(surface) ?? surface] }] };
    }
    static NativeSurface Annotation(NativeSurface surface, Func<Annotation, Annotation> change) => surface with { Annotations = [change(surface.Annotations[0])] };
    [Fact]
    public void Exact_Nfd_Greek_and_astral_expansion_is_healthy_and_audit_preserves_json()
    {
        var project = Fixture(); var json = NativeJson.Save(project);
        Assert.Empty(ProjectIntegrity.Audit(project)); Assert.Equal(json, NativeJson.Save(project));
    }
    [Theory]
    [InlineData("missing-link", "incomplete-expansion-link")]
    [InlineData("missing-range", "incomplete-expansion-link")]
    [InlineData("wrong-layer", "expansion-scope-mismatch")]
    [InlineData("wrong-scope", "expansion-scope-mismatch")]
    [InlineData("outside", "expansion-out-of-range")]
    [InlineData("empty", "expansion-out-of-range")]
    [InlineData("nfc-mismatch", "expansion-text-mismatch")]
    [InlineData("null-text", "expansion-text-mismatch")]
    [InlineData("duplicate-target", "ambiguous-expansion")]
    public void Stored_expansion_contract_gaps_are_reported_without_repair(string change, string code)
    {
        var project = Fixture(surface => change switch {
            "missing-link" => Annotation(surface, a => a with { ExpansionRevisionId = null }),
            "missing-range" => Annotation(surface, a => a with { ExpansionRange = null }),
            "wrong-layer" => surface with { Revisions = [surface.Revisions[0], surface.Revisions[1] with { Layer = TextLayer.L0RawRecognition }] },
            "wrong-scope" => surface with { Revisions = [surface.Revisions[0], surface.Revisions[1] with { ScopeId = surface.Id }] },
            "outside" => Annotation(surface, a => a with { ExpansionRange = new ScalarRange(1, 7) }),
            "empty" => Annotation(surface, a => a with { ExpansionRange = new ScalarRange(5, 5) }),
            "nfc-mismatch" => Annotation(surface, a => a with { ExpansionText = "ἄ😀" }),
            "null-text" => Annotation(surface, a => a with { ExpansionText = null }),
            "duplicate-target" => surface with { Revisions = [.. surface.Revisions, surface.Revisions[1] with { Text = "Different generated" }] },
            _ => throw new ArgumentException(change) });
        var before = NativeJson.Save(project); var issues = ProjectIntegrity.Audit(project);
        Assert.Single(issues, issue => issue.Code == code); Assert.Equal(before, NativeJson.Save(project));
        Assert.Contains(code, ProjectIntegrity.ToJson(issues)); Assert.Contains(code, ProjectIntegrity.ToCsv(issues));
        if (change == "duplicate-target") Assert.DoesNotContain(issues, issue => issue.Code is "expansion-text-mismatch" or "expansion-out-of-range");
    }
    [Fact]
    public void Missing_expansion_target_keeps_existing_dangling_finding()
    {
        var issues = ProjectIntegrity.Audit(Fixture(s => s with { Revisions = [s.Revisions[0]] }));
        Assert.Contains(issues, issue => issue.Code == "dangling-expansion");
        Assert.DoesNotContain(issues, issue => issue.Code is "expansion-scope-mismatch" or "expansion-out-of-range" or "expansion-text-mismatch");
    }
    [Fact]
    public void Duplicate_anchor_never_selects_one_scope_for_expansion_validation()
    {
        var issues = ProjectIntegrity.Audit(Fixture(s => s with { Revisions = [.. s.Revisions,
            s.Revisions[0] with { ScopeId = s.Id }] }));
        Assert.Contains(issues, issue => issue.Code == "ambiguous-expansion");
        Assert.DoesNotContain(issues, issue => issue.Code is "expansion-scope-mismatch" or "expansion-text-mismatch");
    }
    [Fact]
    public void Missing_anchor_does_not_invent_an_expansion_source_scope()
    {
        var issues = ProjectIntegrity.Audit(Fixture(s => s with { Revisions = [s.Revisions[1]] }));
        Assert.Contains(issues, issue => issue.Code == "dangling-annotation-anchor");
        Assert.DoesNotContain(issues, issue => issue.Code is "expansion-scope-mismatch" or "expansion-text-mismatch");
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Forensic_null_confidence_containers_report_without_throwing_or_rewriting(bool nullEntry)
    {
        var project = Fixture(surface => surface with { Revisions = [surface.Revisions[0], surface.Revisions[1] with {
            GraphemeConfidences = nullEntry ? [null!] : null! }] });
        var json = NativeJson.Save(project); var loaded = NativeJson.Load(json);
        Assert.Single(ProjectIntegrity.Audit(loaded), issue => issue.Code == "invalid-confidence-container");
        Assert.Equal(json, NativeJson.Save(loaded));
    }
    [Theory]
    [InlineData(6, false)] [InlineData(7, true)]
    public void Confidence_ranges_use_scalar_length_including_combining_marks_and_astral(int end, bool outside)
    {
        var project = Fixture(surface => surface with { Revisions = [surface.Revisions[0], surface.Revisions[1] with {
            GraphemeConfidences = [new GraphemeConfidenceSpan { Range = new ScalarRange(0, end), Confidence = Confidence.Of(.5, ConfidenceScale.RawModelProbability) }] }] });
        var before = NativeJson.Save(project); var issues = ProjectIntegrity.Audit(project);
        Assert.Equal(outside, issues.Any(issue => issue.Code == "confidence-out-of-range"));
        Assert.Equal(before, NativeJson.Save(project));
    }
}
