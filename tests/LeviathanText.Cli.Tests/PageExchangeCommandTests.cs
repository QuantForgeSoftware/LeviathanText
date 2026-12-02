using System.Xml.Linq;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class PageExchangeCommandTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("lt-page-exchange-");
    private static readonly XNamespace Page = "http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15";

    [Fact]
    public void Exports_only_selected_machine_readings_under_original_ids_and_preserves_default_L1()
    {
        var storePath = Path.Combine(_directory.FullName, "store.db");
        var markup = Path.Combine(_directory.FullName, "source.xml");
        var longId = "line-" + new string('x', 75);
        File.WriteAllText(markup, $$"""
            <PcGts xmlns="{{Page}}"><Page imageFilename="source.jpg" imageWidth="50" imageHeight="50">
              <TextRegion id="region_original" custom="structure {type: paragraph;}"><Coords points="0,0 50,0 50,50 0,50"/>
                <TextLine id="{{longId}}" custom="structure {type: title;}"><Coords points="3,2 47,2 47,10 3,10"/><Baseline points="3,9 47,9"/>
                  <TextEquiv><Unicode>κριτικόν</Unicode></TextEquiv>
                </TextLine>
                <TextLine id="line_blank"><Coords points="3,12 47,12 47,20 3,20"/><Baseline points="3,19 47,19"/></TextLine>
                <TextLine id="line_missing"><Coords points="3,22 47,22 47,30 3,30"/><Baseline points="3,29 47,29"/></TextLine>
              </TextRegion>
            </Page></PcGts>
            """);

        const string model = "test/neon@frozen";
        var observed = DateTimeOffset.Parse("2026-12-01T01:00:00Z");
        NativeProject project;
        NativeSurface surface;
        using (var store = new LocalStore(storePath))
        {
            var projects = new ProjectService(store);
            project = projects.Create("PAGE exchange");
            var (owner, _) = new InterchangeService(projects).ImportPage(project, markup);
            surface = owner.Surfaces[0];
            surface = surface with
            {
                Revisions = [.. surface.Revisions, Reading("older", 0, "old", model, 0),
                    Reading("selected", 0, " Ἀ· ", model, 1), Reading("other", 0, "other", "another-model", 2),
                    Reading("blank", 1, "", model, 1)],
            };
            project = projects.Load(project.Id) with { Objects = [owner with { Surfaces = [surface] }] };
            projects.Save(project);
        }

        string[] command = ["--store", storePath, "export", "page", project.Id.ToString(), surface.Id.ToString()];
        Assert.Equal(0, Run(command, out var ordinaryXml));
        var ordinary = XDocument.Parse(ordinaryXml);
        Assert.Equal("source.jpg", (string?)ordinary.Descendants(Page + "Page").Single().Attribute("imageFilename"));
        Assert.Equal("κριτικόν", ordinary.Descendants(Page + "Unicode").Single().Value);
        Assert.Equal(surface.Lines[0].Id.Suffix, (string?)ordinary.Descendants(Page + "TextLine").First().Attribute("id"));
        Assert.NotNull(ordinary.Descendants(Page + "TextLine").First().Attribute("custom"));

        Assert.Equal(0, Run([.. command, "--escriptorium", "registered leaf.jpg", "--raw-model", model], out var exchangeXml));
        var exchange = XDocument.Parse(exchangeXml, LoadOptions.PreserveWhitespace);
        Assert.Equal("registered leaf.jpg", (string?)exchange.Descendants(Page + "Page").Single().Attribute("imageFilename"));
        Assert.Equal("region_original", (string?)exchange.Descendants(Page + "TextRegion").Single().Attribute("id"));
        Assert.Empty(exchange.Descendants().Attributes("custom"));
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        Assert.Equal($"{Page} {Page}/pagecontent.xsd", (string?)exchange.Root?.Attribute(xsi + "schemaLocation"));
        var lines = exchange.Descendants(Page + "TextLine").ToArray();
        Assert.Equal([longId, "line_blank", "line_missing"], lines.Select(line => (string?)line.Attribute("id")));
        Assert.Equal("3,9 47,9", (string?)lines[0].Element(Page + "Baseline")?.Attribute("points"));
        Assert.Equal(" Ἀ· ", lines[0].Descendants(Page + "Unicode").Single().Value);
        Assert.Equal("", lines[1].Descendants(Page + "Unicode").Single().Value);
        Assert.Empty(lines[2].Descendants(Page + "Unicode"));
        var imported = PageXml.Import(exchangeXml, surface.Captures[0].Id, surface.Captures[0].Frame.ImageChecksum);
        Assert.Equal(2, imported.Revisions.Count);
        Assert.All(imported.Revisions, revision =>
        {
            Assert.Equal(TextLayer.L0RawRecognition, revision.Layer);
            Assert.Equal(model, revision.Author.ModelIdentity);
        });
        Assert.All(imported.Lines, line => Assert.Null(line.DiplomaticRevisionId));

        Assert.Equal(1, Run([.. command, "--escriptorium", "subdir/leaf.jpg", "--raw-model", model], out var pathOutput));
        Assert.Empty(pathOutput);
        Assert.Equal(1, Run([.. command, "--escriptorium", "leaf.jpg", "--raw-model", "unknown"], out var modelOutput));
        Assert.Empty(modelOutput);

        // Importers predating the collision-resistant IDs truncated the base before the capture token.
        var token = surface.Captures[0].Id.Suffix[^8..];
        var legacyId = new EntityId(EntityKind.Line, longId[..(63 - token.Length - 1)] + "-" + token);
        var currentId = surface.Lines[0].Id;
        Assert.NotEqual(currentId, legacyId);
        var legacySurface = surface with
        {
            Lines = [surface.Lines[0] with { Id = legacyId }, .. surface.Lines.Skip(1)],
            Revisions = surface.Revisions.Select(revision => revision.ScopeId == currentId
                ? revision with { ScopeId = legacyId } : revision).ToArray(),
        };
        SaveSurface(legacySurface);
        Assert.Equal(0, Run([.. command, "--escriptorium", "leaf.jpg", "--raw-model", model], out var legacyXml));
        var legacyLine = XDocument.Parse(legacyXml).Descendants(Page + "TextLine").First();
        Assert.Equal(longId, (string?)legacyLine.Attribute("id"));
        Assert.Equal(" Ἀ· ", legacyLine.Descendants(Page + "Unicode").Single().Value);

        var editedLine = surface.Lines[0] with { Baseline = [new PointD(3, 8), new PointD(47, 8)] };
        SaveSurface(surface with { Lines = [editedLine, .. surface.Lines.Skip(1)] });
        Assert.Equal(1, Run([.. command, "--escriptorium", "leaf.jpg", "--raw-model", model], out var editedOutput));
        Assert.Empty(editedOutput);

        void SaveSurface(NativeSurface updated)
        {
            using var store = new LocalStore(storePath);
            var projects = new ProjectService(store);
            var saved = projects.Load(project.Id);
            var owner = saved.Objects.Single();
            projects.Save(saved with { Objects = [owner with { Surfaces = [updated] }] });
        }

        TextRevision Reading(string id, int line, string value, string identity, int seconds) => new()
        {
            Id = new EntityId(EntityKind.TranscriptionRevision, id), ScopeId = surface.Lines[line].Id,
            Layer = TextLayer.L0RawRecognition,
            Author = new AgentRef { Id = "test-model", IsModel = true, ModelIdentity = identity },
            CreatedAt = observed.AddSeconds(seconds), Text = value,
        };
    }

    private static int Run(string[] args, out string output)
    {
        var original = Console.Out;
        using var writer = new StringWriter();
        try
        {
            Console.SetOut(writer);
            return Program.Main(args);
        }
        finally
        {
            Console.SetOut(original);
            output = writer.ToString();
        }
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
