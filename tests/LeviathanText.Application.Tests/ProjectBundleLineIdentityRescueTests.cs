using System.IO.Compression;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectBundleLineIdentityRescueTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Local_line_identity_ambiguity_preserves_the_native_bundle(bool duplicateOnSameSurface)
    {
        var project = SampleProjectBuilder.Build();
        var obj = project.Objects[0];
        var original = obj.Surfaces[0];
        var line = original.Lines[0];
        var revision = original.Revisions.First(item => item.ScopeId == line.Id) with { Layer = TextLayer.L1Diplomatic };
        line = line with { DiplomaticRevisionId = revision.Id };
        var first = original with
        {
            Lines = duplicateOnSameSurface ? [line, line] : [line],
            Revisions = [revision],
            Annotations = [],
            ReviewDecisions =
            [
                new ReviewDecision { Id = "first", Reviewer = "first", LineId = line.Id, RevisionId = revision.Id,
                    Outcome = ReviewOutcome.Accept, At = DateTimeOffset.UnixEpoch },
                new ReviewDecision { Id = "second", Reviewer = "second", LineId = line.Id, RevisionId = revision.Id,
                    Outcome = ReviewOutcome.Dispute, At = DateTimeOffset.UnixEpoch.AddSeconds(1) },
            ],
        };
        var other = original with
        {
            Id = new(EntityKind.Surface, "other"), Captures = [], Regions = [],
            Lines = [line with { DiplomaticRevisionId = null, RegionId = default, FrameRef = default }],
            Revisions = [], Annotations = [], ReviewDecisions = [],
        };
        var changed = project with { Objects = [obj with { Surfaces = duplicateOnSameSurface ? [first] : [first, other] }] };
        var expected = NativeJson.Save(changed);
        var directory = Directory.CreateTempSubdirectory("lt-bundle-local-lines-");
        try
        {
            var target = Path.Combine(directory.FullName, "project.zip");
            File.WriteAllText(target, "prior destination");
            ProjectBundle.Export(changed, target);

            using var archive = ZipFile.OpenRead(target);
            Assert.Equal(expected, Read(archive, "project.json"));
            using var manifest = JsonDocument.Parse(Read(archive, "manifest.json"));
            if (duplicateOnSameSurface)
            {
                Assert.Equal("native-rescue", manifest.RootElement.GetProperty("exportMode").GetString());
                var reason = Assert.Single(manifest.RootElement.GetProperty("exportReasons").EnumerateArray());
                Assert.Equal("line-id", reason.GetProperty("kind").GetString());
                Assert.Equal(line.Id.ToString(), reason.GetProperty("id").GetString());
                Assert.Equal(2, reason.GetProperty("count").GetInt32());
                Assert.Equal(new[] { "exports-omitted.json", "integrity.json", "manifest.json", "project.json" },
                    archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));
            }
            else
            {
                Assert.False(manifest.RootElement.TryGetProperty("exportMode", out _));
                Assert.Contains("first=Accept|second=Dispute", Read(archive, "adjudication.csv"), StringComparison.Ordinal);
            }
            Assert.Equal(expected, NativeJson.Save(changed));
            Assert.Single(directory.GetFiles());
        }
        finally { directory.Delete(recursive: true); }
    }

    private static string Read(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
