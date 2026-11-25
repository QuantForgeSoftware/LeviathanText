using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

public sealed class ImportAnnotationKindCommandTests
{
    [Theory]
    [InlineData("not an index", null, "invalid annotation sequence index")]
    [InlineData("2147483648", null, "invalid annotation sequence index")]
    [InlineData("-1", null, "SequenceIndex must be non-negative.")]
    [InlineData("0", 0, null)]
    [InlineData("2147483647", 2147483647, null)]
    [InlineData(null, null, null)]
    [InlineData("", null, null)]
    [InlineData("   ", null, null)]
    public void Import_refuses_an_invalid_explicit_sequence_index_without_losing_it(
        string? cell, int? expectedIndex, string? refusal)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-annotation-index-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            const string header = "line_id,kind,start,end,sequence_id,order_basis";
            const string row = "ln-generated,CorrectionSequence,0,1,generated-sequence,Explicit";
            var source = cell is null ? $"{header}\n{row}\n" : $"{header},sequence_index\n{row},{cell}\n";
            File.WriteAllText(csv, source);
            using (var store = new LocalStore(database)) store.SaveProject(Fixture());
            var before = Row(database);
            var databaseBytes = File.ReadAllBytes(database);

            var (exit, output, error) = Import(database, csv);

            Assert.Equal(0, exit);
            var after = Row(database);
            var annotations = NativeJson.Load(after.Json).Objects[0].Surfaces[0].Annotations;
            if (refusal is not null)
            {
                Assert.True(after.Version == before.Version && annotations.Count == 0,
                    $"Expected no append. Actual version delta {after.Version - before.Version}, annotations "
                    + string.Join(", ", annotations.Select(a => $"{a.SequenceId}/{a.SequenceIndex?.ToString() ?? "null"}/{a.OrderBasis}")));
                Assert.Equal(before, after);
                Assert.Equal(databaseBytes, File.ReadAllBytes(database));
                Assert.Contains("applied 0 annotation(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Contains(refusal, error, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(before.Version + 1, after.Version);
                var annotation = Assert.Single(annotations);
                Assert.Equal(expectedIndex, annotation.SequenceIndex);
                Assert.Equal("generated-sequence", annotation.SequenceId);
                Assert.Equal(AnnotationOrderBasis.Explicit, annotation.OrderBasis);
                Assert.Contains("applied 1 annotation(s), skipped 0 row(s)", output, StringComparison.Ordinal);
            }
            Assert.Equal(source, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("compound")]
    [InlineData("undefined")]
    [InlineData("mixed")]
    public void Import_checks_a_single_defined_kind_before_saving(string scenario)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-annotation-kind-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            var source = "line_id,kind,start,end\n" + (scenario == "undefined"
                ? "ln-generated,99,0,1\n"
                : "ln-generated,\"Unclear,Illegible\",0,1\n");
            if (scenario == "mixed")
                source += "ln-generated,uNcLeAr,0,1\nln-generated,2,0,1\nln-generated,not-a-kind,0,1\n";
            File.WriteAllText(csv, source);
            using (var store = new LocalStore(database)) store.SaveProject(Fixture());
            var bytes = File.ReadAllBytes(database);
            var (version, _) = Row(database);
            var (exit, output, error) = Import(database, csv);

            var (actualVersion, json) = Row(database);
            var annotations = NativeJson.Load(json).Objects[0].Surfaces[0].Annotations;
            var expected = scenario == "mixed" ? new[] { AnnotationKind.Unclear, AnnotationKind.Illegible } : [];
            Assert.True(exit == 0 && actualVersion == version + expected.Length
                && annotations.Select(annotation => annotation.Kind).SequenceEqual(expected),
                $"Actual exit {exit}, version delta {actualVersion - version}, annotations "
                + string.Join(", ", annotations.Select(annotation => $"{annotation.Kind}/{annotation.GapExtent}")));
            Assert.Contains("unknown annotation kind", error, StringComparison.Ordinal);
            if (scenario == "mixed")
                Assert.Contains("applied 2 annotation(s), skipped 2 row(s)", output, StringComparison.Ordinal);
            else
            {
                Assert.Contains("applied 0 annotation(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Equal(bytes, File.ReadAllBytes(database));
            }
            Assert.Equal(source, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("invalid", null)]
    [InlineData("\"Unknown,Explicit\"", null)]
    [InlineData("99", null)]
    [InlineData(null, AnnotationOrderBasis.Explicit)]
    [InlineData("", AnnotationOrderBasis.Explicit)]
    [InlineData("   ", AnnotationOrderBasis.Explicit)]
    [InlineData("unknown", AnnotationOrderBasis.Unknown)]
    [InlineData("explicit", AnnotationOrderBasis.Explicit)]
    [InlineData("InFeRrEd", AnnotationOrderBasis.Inferred)]
    [InlineData("2", AnnotationOrderBasis.Inferred)]
    public void Import_checks_explicit_order_basis_before_applying_defaults(string? basis, AnnotationOrderBasis? expected)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-annotation-basis-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            const string header = "line_id,kind,start,end,sequence_id,sequence_index";
            const string row = "ln-generated,CorrectionSequence,0,1,generated-sequence,1";
            var source = basis is null ? $"{header}\n{row}\n" : $"{header},order_basis\n{row},{basis}\n";
            File.WriteAllText(csv, source);
            using (var store = new LocalStore(database)) store.SaveProject(Fixture());
            var bytes = File.ReadAllBytes(database);
            var (version, _) = Row(database);

            var (exit, output, error) = Import(database, csv);

            var (actualVersion, json) = Row(database);
            var annotations = NativeJson.Load(json).Objects[0].Surfaces[0].Annotations;
            Assert.Equal(0, exit);
            if (expected is null)
            {
                Assert.True(actualVersion == version && annotations.Count == 0,
                    $"Expected no commit. Actual version delta {actualVersion - version}, order basis "
                    + string.Join(", ", annotations.Select(annotation => annotation.OrderBasis)));
                Assert.Contains("unknown annotation order basis", error, StringComparison.Ordinal);
                Assert.Contains("applied 0 annotation(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Equal(bytes, File.ReadAllBytes(database));
            }
            else
            {
                Assert.Equal(version + 1, actualVersion);
                var annotation = Assert.Single(annotations);
                Assert.Equal(expected, annotation.OrderBasis);
                Assert.Equal("generated-sequence", annotation.SequenceId);
                Assert.Equal(1, annotation.SequenceIndex);
                Assert.Contains("applied 1 annotation(s), skipped 0 row(s)", output, StringComparison.Ordinal);
            }
            Assert.Equal(source, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("invalid", null)]
    [InlineData("\"Known,Unknown\"", null)]
    [InlineData("99", null)]
    [InlineData(null, GapExtent.Unknown)]
    [InlineData("", GapExtent.Unknown)]
    [InlineData("   ", GapExtent.Unknown)]
    [InlineData("kNoWn", GapExtent.Known)]
    [InlineData("unknown", GapExtent.Unknown)]
    [InlineData("0", GapExtent.Known)]
    [InlineData("2", GapExtent.Unknown)]
    public void Import_checks_explicit_gap_extent_before_applying_defaults(string? extent, GapExtent? expected)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-annotation-extent-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            const string header = "line_id,kind,start,end";
            const string row = "ln-generated,Lost,0,1";
            var source = extent is null ? $"{header}\n{row}\n" : $"{header},gap_extent\n{row},{extent}\n";
            File.WriteAllText(csv, source);
            using (var store = new LocalStore(database)) store.SaveProject(Fixture());
            var bytes = File.ReadAllBytes(database);
            var (version, _) = Row(database);

            var (exit, output, error) = Import(database, csv);

            var (actualVersion, json) = Row(database);
            var annotations = NativeJson.Load(json).Objects[0].Surfaces[0].Annotations;
            Assert.Equal(0, exit);
            if (expected is null)
            {
                Assert.True(actualVersion == version && annotations.Count == 0,
                    $"Expected no commit. Actual version delta {actualVersion - version}, gap extent "
                    + string.Join(", ", annotations.Select(annotation => annotation.GapExtent)));
                Assert.Contains("unknown annotation gap extent", error, StringComparison.Ordinal);
                Assert.Contains("applied 0 annotation(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Equal(bytes, File.ReadAllBytes(database));
            }
            else
            {
                Assert.Equal(version + 1, actualVersion);
                var annotation = Assert.Single(annotations);
                Assert.Equal(AnnotationKind.Lost, annotation.Kind);
                Assert.Equal(expected, annotation.GapExtent);
                Assert.Contains("applied 1 annotation(s), skipped 0 row(s)", output, StringComparison.Ordinal);
            }
            Assert.Equal(source, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("stale", "superseded revision")]
    [InlineData("retracted", "annotation row is retracted")]
    [InlineData("current", null)]
    public void Exported_annotation_rows_respect_original_anchor_and_retraction(string scenario, string? rejection)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-annotation-export-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            var project = Fixture();
            var lineId = project.Objects[0].Surfaces[0].Lines[0].Id;
            var annotationId = new EntityId(EntityKind.Annotation, "generated-original");
            using (var store = new LocalStore(database))
            {
                store.SaveProject(project);
                var service = new TranscriptionService(store);
                project = service.AddAnnotation(store.LoadProject(project.Id)!, lineId, new Annotation
                {
                    Id = annotationId, Kind = AnnotationKind.Unclear, AnchoredRevisionId = default,
                    Range = new ScalarRange(0, 1), Description = "generated evidence",
                }).Project;
                if (scenario == "stale")
                    project = service.AppendLineRevision(project, lineId, TextLayer.L1Diplomatic, "γδ",
                        new AgentRef { Id = "generated", IsModel = false }).Project;
                if (scenario == "retracted")
                    project = service.RetractAnnotation(project, annotationId, "generated", "generated retraction").Project;
            }
            var originalSurface = project.Objects[0].Surfaces[0];
            var originalAnnotation = Assert.Single(originalSurface.Annotations);
            Assert.Equal(0, Program.Main(["--store", database, "export", "annotations", "col-generated", csv]));
            var csvBytes = File.ReadAllBytes(csv);
            var csvText = File.ReadAllText(csv);
            Assert.Contains($",{originalAnnotation.AnchoredRevisionId},{(scenario == "retracted" ? "true" : "false")},",
                csvText, StringComparison.Ordinal);
            var before = Row(database);
            var databaseBytes = File.ReadAllBytes(database);

            var (exit, output, error) = Import(database, csv);

            var after = Row(database);
            var surface = NativeJson.Load(after.Json).Objects[0].Surfaces[0];
            Assert.Equal(0, exit);
            Assert.Equal(originalSurface.AnnotationRetractions.Select(retraction => retraction.Id),
                surface.AnnotationRetractions.Select(retraction => retraction.Id));
            Assert.Equal(originalAnnotation, surface.Annotations[0]);
            if (rejection is not null)
            {
                Assert.True(before == after && surface.Annotations.Count == 1,
                    $"Expected no commit. Actual version delta {after.Version - before.Version}, anchors "
                    + string.Join(", ", surface.Annotations.Select(annotation => annotation.AnchoredRevisionId)));
                Assert.Contains(rejection, error, StringComparison.Ordinal);
                Assert.Contains("applied 0 annotation(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Equal(databaseBytes, File.ReadAllBytes(database));
            }
            else
            {
                Assert.Equal(before.Version + 1, after.Version);
                Assert.Equal(2, surface.Annotations.Count);
                Assert.NotEqual(annotationId, surface.Annotations[1].Id);
                Assert.Equal(originalAnnotation.AnchoredRevisionId, surface.Annotations[1].AnchoredRevisionId);
                Assert.Contains("applied 1 annotation(s), skipped 0 row(s)", output, StringComparison.Ordinal);
            }
            Assert.Equal(csvBytes, File.ReadAllBytes(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void Exported_estimated_gap_round_trips_its_count_and_exact_anchor()
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-estimated-gap-roundtrip-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            var project = Fixture();
            var line = project.Objects[0].Surfaces[0].Lines[0];
            Annotation original;
            using (var store = new LocalStore(database))
            {
                store.SaveProject(project);
                var seeded = new TranscriptionService(store).AddAnnotation(store.LoadProject(project.Id)!, line.Id,
                    new Annotation
                    {
                        Id = new EntityId(EntityKind.Annotation, "generated-estimate"),
                        Kind = AnnotationKind.Lost,
                        AnchoredRevisionId = line.DiplomaticRevisionId!.Value,
                        Range = new ScalarRange(1, 1),
                        GapExtent = GapExtent.Estimated,
                        EstimatedScalarCount = 2,
                        Description = "generated, \"estimate\"",
                    });
                original = seeded.Annotation;
            }
            var before = Row(database);
            var bytes = File.ReadAllBytes(database);
            Assert.Equal(0, Program.Main(["--store", database, "export", "annotations", "col-generated", csv]));
            var exported = File.ReadAllBytes(csv);
            Assert.Equal(bytes, File.ReadAllBytes(database));

            var (exit, output, error) = Import(database, csv);

            var after = Row(database);
            Assert.True(exit == 0 && after.Version == before.Version + 1,
                $"Expected one exact annotation append. Actual version delta {after.Version - before.Version}, {output} {error}");
            var columns = LineTextImport.ParseCsv(File.ReadAllText(csv));
            Assert.Equal("estimated_scalar_count", columns[0][^1]);
            Assert.Equal("2", columns[1][^1]);
            var expected = NativeJson.Load(before.Json);
            var actual = NativeJson.Load(after.Json);
            var obj = actual.Objects[0];
            var surface = obj.Surfaces[0];
            Assert.Equal(2, surface.Annotations.Count);
            Assert.Equal(original, surface.Annotations[0]);
            var returned = surface.Annotations[1];
            Assert.NotEqual(original.Id, returned.Id);
            Assert.Equal(original, returned with { Id = original.Id });
            var restored = actual with { Objects = [obj with { Surfaces = [surface with { Annotations = [original] }] }] };
            Assert.Equal(NativeJson.Save(expected), NativeJson.Save(restored));
            Assert.Equal(exported, File.ReadAllBytes(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("Estimated", "2", 2, null)]
    [InlineData("Estimated", "0", 0, null)]
    [InlineData("Estimated", null, null, "must carry EstimatedScalarCount")]
    [InlineData("Estimated", "", null, "must carry EstimatedScalarCount")]
    [InlineData("Unknown", null, null, null)]
    [InlineData("Unknown", "   ", null, null)]
    [InlineData("Unknown", "no estimate", null, "invalid estimated scalar count")]
    [InlineData("Unknown", "2147483648", null, "invalid estimated scalar count")]
    public void Import_preserves_legacy_and_refuses_malformed_explicit_estimate(
        string extent, string? cell, int? expectedCount, string? refusal)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-estimated-gap-input-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            const string header = "line_id,kind,start,end,gap_extent";
            var row = $"ln-generated,Lost,0,0,{extent}";
            var source = cell is null ? $"{header}\n{row}\n" : $"{header},estimated_scalar_count\n{row},{cell}\n";
            File.WriteAllText(csv, source);
            using (var store = new LocalStore(database)) store.SaveProject(Fixture());
            var before = Row(database);
            var databaseBytes = File.ReadAllBytes(database);

            var (exit, output, error) = Import(database, csv);

            Assert.Equal(0, exit);
            var after = Row(database);
            if (refusal is not null)
            {
                Assert.Equal(before, after);
                Assert.Equal(databaseBytes, File.ReadAllBytes(database));
                Assert.Contains("applied 0 annotation(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Contains(refusal, error, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(before.Version + 1, after.Version);
                var annotation = Assert.Single(NativeJson.Load(after.Json).Objects[0].Surfaces[0].Annotations);
                Assert.Equal(expectedCount, annotation.EstimatedScalarCount);
                Assert.Contains("applied 1 annotation(s), skipped 0 row(s)", output, StringComparison.Ordinal);
            }
            Assert.Equal(source, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("anchored_revision", "", "invalid anchored revision")]
    [InlineData("anchored_revision", "ln-generated", "invalid anchored revision")]
    [InlineData("anchored_revision", "broken", "invalid anchored revision")]
    [InlineData("retracted", "", "invalid annotation retracted flag")]
    [InlineData("retracted", "unknown", "invalid annotation retracted flag")]
    [InlineData("retracted", "1", "invalid annotation retracted flag")]
    public void Malformed_exported_evidence_does_not_apply(string column, string value, string reason)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-annotation-evidence-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "annotations.csv");
            File.WriteAllText(csv, $"line_id,kind,start,end,{column}\nln-generated,Unclear,0,1,{value}\n");
            using (var store = new LocalStore(database)) store.SaveProject(Fixture());
            var before = Row(database);
            var bytes = File.ReadAllBytes(database);
            var (exit, output, error) = Import(database, csv);
            var after = Row(database);
            Assert.True(exit == 0 && before == after,
                $"Expected a skipped row. Actual exit {exit}, version delta {after.Version - before.Version}.");
            Assert.Contains(reason, error, StringComparison.Ordinal);
            Assert.Contains("applied 0 annotation(s), skipped 1 row(s)", output, StringComparison.Ordinal);
            Assert.Equal(bytes, File.ReadAllBytes(database));
        }
        finally { root.Delete(recursive: true); }
    }

    private static (int Exit, string Output, string Error) Import(string database, string csv)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var previousOut = Console.Out;
        var previousError = Console.Error;
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            var exit = Program.Main(["--store", database, "import", "annotations", "col-generated", csv]);
            return (exit, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(previousOut);
            Console.SetError(previousError);
        }
    }

    private static (long Version, string Json) Row(string path)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT version, json FROM projects WHERE id = 'col-generated'";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        return (reader.GetInt64(0), reader.GetString(1));
    }

    private static NativeProject Fixture()
    {
        var line = new EntityId(EntityKind.Line, "generated");
        var revision = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "generated"), ScopeId = line,
            Layer = TextLayer.L1Diplomatic, Text = "αβ", CreatedAt = DateTimeOffset.UnixEpoch,
            Author = new AgentRef { Id = "generated", IsModel = false },
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [], Regions = [],
                    Lines = [new NativeLine { Id = line, FrameRef = default, RegionId = default, DiplomaticRevisionId = revision.Id }],
                    Revisions = [revision],
                }],
            }],
        };
    }
}
