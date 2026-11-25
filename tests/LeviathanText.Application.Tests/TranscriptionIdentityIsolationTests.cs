using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Application.Tests;

public sealed class TranscriptionIdentityIsolationTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-transcription-identity-").FullName;
    static readonly AgentRef Author = new() { Id = "generated", IsModel = false };
    static EntityId Id(EntityKind kind, string suffix) => new(kind, suffix);
    static NativeSurface Surface(string suffix)
    {
        var line = new NativeLine { Id = Id(EntityKind.Line, suffix), RegionId = default, FrameRef = default,
            DiplomaticRevisionId = Id(EntityKind.TranscriptionRevision, suffix) };
        return new NativeSurface { Id = Id(EntityKind.Surface, suffix), Kind = "generated", Captures = [], Regions = [], Lines = [line],
            Revisions = [new TextRevision { Id = line.DiplomaticRevisionId!.Value, ScopeId = line.Id,
                Layer = TextLayer.L1Diplomatic, Text = "αβ", Author = Author, CreatedAt = DateTimeOffset.UnixEpoch }],
            Annotations = [new Annotation { Id = Id(EntityKind.Annotation, suffix), Kind = AnnotationKind.Unclear,
                AnchoredRevisionId = line.DiplomaticRevisionId.Value, Range = new ScalarRange(0, 1) }] };
    }
    (LocalStore Store, NativeProject Project, string File) Seed(string mode)
    {
        var selected = Surface("selected"); var other = Surface("other"); var revision = selected.Revisions[0];
        switch (mode)
        {
            case "duplicate-surface": other = other with { Id = selected.Id }; break;
            case "duplicate-line-local": selected = selected with { Lines = [selected.Lines[0], selected.Lines[0]] }; break;
            case "duplicate-line-global": other = other with { Lines = [other.Lines[0] with { Id = selected.Lines[0].Id }] }; break;
            case "duplicate-revision-local": selected = selected with { Revisions = [revision, revision with { Text = "OTHER" }] }; break;
            case "duplicate-revision-global": other = other with { Revisions = [other.Revisions[0], revision with { Text = "OTHER" }] }; break;
            case "wrong-revision-scope": selected = selected with { Revisions = [revision with { ScopeId = other.Lines[0].Id }] }; break;
            case "wrong-revision-layer": selected = selected with { Revisions = [revision with { Layer = TextLayer.L2Editorial }] }; break;
            case "missing-current": selected = selected with { Revisions = [] }; break;
            case "duplicate-annotation-local": selected = selected with { Annotations = [selected.Annotations[0], selected.Annotations[0] with { Description = "OTHER" }] }; break;
            case "duplicate-annotation-global": other = other with { Annotations = [other.Annotations[0], selected.Annotations[0] with { Description = "OTHER" }] }; break;
            case "duplicate-expansion-local":
            case "duplicate-expansion-global":
                var expansion = revision with { Id = Id(EntityKind.TranscriptionRevision, "expansion"), Layer = TextLayer.L2Editorial, Text = "α\u0313😀" };
                selected = selected with { Revisions = [revision, expansion] };
                if (mode.EndsWith("local", StringComparison.Ordinal)) selected = selected with { Revisions = [.. selected.Revisions, expansion with { Text = "OTHER" }] };
                else other = other with { Revisions = [.. other.Revisions, expansion with { Text = "OTHER" }] };
                break;
            case "duplicate-parent-local":
            case "duplicate-parent-global":
                var current = revision with { Id = Id(EntityKind.TranscriptionRevision, "current"), ParentRevisionId = revision.Id, Text = "αβγ" };
                selected = selected with { Revisions = [revision, current], Lines = [selected.Lines[0] with { DiplomaticRevisionId = current.Id }] };
                if (mode.EndsWith("local", StringComparison.Ordinal)) selected = selected with { Revisions = [.. selected.Revisions, revision with { Text = "OTHER" }] };
                else other = other with { Revisions = [.. other.Revisions, revision with { Text = "OTHER" }] };
                break;
        }
        var project = new NativeProject { Id = Id(EntityKind.Collection, "generated"), Name = "Generated isolation", Objects = [new NativeObject {
            Id = Id(EntityKind.PhysicalObject, "generated"), Surfaces = [selected, other] }] };
        var file = Path.Combine(root, Guid.NewGuid().ToString("N") + ".db"); var store = new LocalStore(file);
        store.SaveProject(project); return (store, store.LoadProject(project.Id)!, file);
    }
    static Annotation NewAnnotation(NativeProject project) => new() { Id = Id(EntityKind.Annotation, "new"), Kind = AnnotationKind.Unclear,
        AnchoredRevisionId = project.Objects[0].Surfaces[0].Lines[0].DiplomaticRevisionId!.Value, Range = new ScalarRange(0, 1) };
    static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    static void Proof(string key, byte[] before, byte[] after, NativeProject old, NativeProject current, Exception? error)
    {
        var output = Environment.GetEnvironmentVariable("TRANSCRIPTION_IDENTITY_PROOF_OUT"); if (string.IsNullOrEmpty(output)) return;
        var directory = Path.Combine(output, key); Directory.CreateDirectory(directory);
        void Write(string name, byte[] bytes) { using var stream = new FileStream(Path.Combine(directory, name), FileMode.CreateNew); stream.Write(bytes); }
        Write("before.db", before); Write("after.db", after);
        Write("before.native.json", System.Text.Encoding.UTF8.GetBytes(NativeJson.Save(old)));
        Write("after.native.json", System.Text.Encoding.UTF8.GetBytes(NativeJson.Save(current)));
        Write("receipt.json", JsonSerializer.SerializeToUtf8Bytes(new { errorType = error?.GetType().Name ?? "success", code = (error as LeviathanException)?.Error.Code.ToString(),
            beforeSha256 = Hash(before), afterSha256 = Hash(after), databaseUnchanged = before.AsSpan().SequenceEqual(after), versionBefore = old.Version, versionAfter = current.Version,
            otherSurfaceEvidencePreserved = NativeJson.Save(old with { Objects = [old.Objects[0] with { Surfaces = [old.Objects[0].Surfaces[1]] }] })
                == NativeJson.Save(current with { Version = old.Version, Objects = [current.Objects[0] with { Surfaces = [current.Objects[0].Surfaces[1]] }] }) }));
    }
    void Refusal(string mode, string action, Action<TranscriptionService, NativeProject> invoke)
    {
        var (store, project, file) = Seed(mode); using (store)
        {
            var before = File.ReadAllBytes(file); var text = NativeJson.Save(project);
            var error = Record.Exception(() => invoke(new TranscriptionService(store), project));
            var after = File.ReadAllBytes(file); var current = store.LoadProject(project.Id)!;
            Proof(mode + "-" + action, before, after, project, current, error);
            Assert.True(error is LeviathanException, $"Expected typed precommit refusal; actual={error?.GetType().Name ?? "success"}; databaseUnchanged={before.AsSpan().SequenceEqual(after)}");
            Assert.Equal(ErrorCode.StageContractViolation, ((LeviathanException)error!).Error.Code);
            Assert.Equal(before, after); Assert.Equal(text, NativeJson.Save(current));
        }
    }
    public static TheoryData<string, string> LineActions
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var mode in new[] { "duplicate-surface", "duplicate-line-local", "duplicate-line-global", "duplicate-revision-local", "duplicate-revision-global", "wrong-revision-scope", "wrong-revision-layer", "missing-current" })
                foreach (var action in new[] { "append", "merge", "annotation" }) data.Add(mode, action);
            return data;
        }
    }
    [Theory, MemberData(nameof(LineActions))]
    public void Ambiguous_line_surface_or_current_reading_cannot_publish(string mode, string action) => Refusal(mode, action, (service, project) =>
    {
        var line = project.Objects[0].Surfaces[0].Lines[0];
        if (action == "append") service.AppendLineRevision(project, line.Id, TextLayer.L1Diplomatic, "GENERATED", Author);
        else if (action == "merge") service.AppendLineRevisionMerged(project, line.Id, TextLayer.L1Diplomatic, "GENERATED", Author, line.DiplomaticRevisionId);
        else service.AddAnnotation(project, line.Id, NewAnnotation(project));
    });
    [Theory]
    [InlineData("duplicate-surface")] [InlineData("duplicate-annotation-local")] [InlineData("duplicate-annotation-global")]
    public void Retraction_cannot_select_ambiguous_annotation_or_replace_multiple_surfaces(string mode) => Refusal(mode, "retract", (service, project) =>
        service.RetractAnnotation(project, project.Objects[0].Surfaces[0].Annotations[0].Id, "generated"));
    [Fact]
    public void New_annotation_identity_cannot_duplicate_retained_evidence() => Refusal("healthy", "duplicate-new", (service, project) =>
        service.AddAnnotation(project, project.Objects[0].Surfaces[0].Lines[0].Id, NewAnnotation(project) with { Id = project.Objects[0].Surfaces[1].Annotations[0].Id }));
    [Theory]
    [InlineData("duplicate-expansion-local")] [InlineData("duplicate-expansion-global")]
    public void Abbreviation_cannot_choose_one_duplicate_expansion(string mode) => Refusal(mode, "expansion", (service, project) =>
        service.AddAnnotation(project, project.Objects[0].Surfaces[0].Lines[0].Id, NewAnnotation(project) with {
            Kind = AnnotationKind.Abbreviation, ExpansionRevisionId = Id(EntityKind.TranscriptionRevision, "expansion"),
            ExpansionRange = new ScalarRange(0, 3), ExpansionText = "α\u0313😀" }));
    [Theory]
    [InlineData("duplicate-parent-local")] [InlineData("duplicate-parent-global")]
    public void Merge_cannot_choose_one_duplicate_ancestor(string mode) => Refusal(mode, "ancestor", (service, project) =>
        service.AppendLineRevisionMerged(project, project.Objects[0].Surfaces[0].Lines[0].Id, TextLayer.L1Diplomatic, "δαβ", Author, Id(EntityKind.TranscriptionRevision, "selected")));
    [Theory]
    [InlineData("append")] [InlineData("l2")] [InlineData("merge")] [InlineData("annotation")] [InlineData("retract")]
    public void Healthy_operations_preserve_other_surface_and_append_one_scoped_result(string action)
    {
        var (store, project, _) = Seed("healthy"); using (store)
        {
            var service = new TranscriptionService(store); var surface = project.Objects[0].Surfaces[0]; var line = surface.Lines[0];
            var other = NativeJson.Save(project with { Objects = [project.Objects[0] with { Surfaces = [project.Objects[0].Surfaces[1]] }] });
            if (action == "append" || action == "l2") service.AppendLineRevision(project, line.Id, action == "l2" ? TextLayer.L2Editorial : TextLayer.L1Diplomatic, "GENERATED", Author);
            else if (action == "merge") service.AppendLineRevisionMerged(project, line.Id, TextLayer.L1Diplomatic, "GENERATED", Author, line.DiplomaticRevisionId);
            else if (action == "annotation") service.AddAnnotation(project, line.Id, NewAnnotation(project));
            else service.RetractAnnotation(project, surface.Annotations[0].Id, "generated");
            var current = store.LoadProject(project.Id)!; Assert.Equal(project.Version + 1, current.Version);
            Assert.Equal(other, NativeJson.Save(current with { Version = project.Version, Objects = [current.Objects[0] with { Surfaces = [current.Objects[0].Surfaces[1]] }] }));
        }
    }
    [Fact]
    public void Targeted_history_never_mixes_a_misplaced_other_surface_revision()
    {
        var (store, project, file) = Seed("healthy"); using (store)
        {
            var obj = project.Objects[0]; var selected = obj.Surfaces[0]; var other = obj.Surfaces[1];
            project = project with { Objects = [obj with { Surfaces = [selected, other with { Revisions = [.. other.Revisions,
                selected.Revisions[0] with { Id = Id(EntityKind.TranscriptionRevision, "misplaced"), Text = "OTHER-PAGE" }] }] }] };
            store.SaveProject(project); project = store.LoadProject(project.Id)!; var before = File.ReadAllBytes(file);
            var history = new TranscriptionService(store).RevisionHistory(project, selected.Lines[0].Id, TextLayer.L1Diplomatic);
            Assert.Equal("αβ", Assert.Single(history).Text);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }
    public void Dispose() => Directory.Delete(root, recursive: true);
}
