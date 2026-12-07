using System.Globalization;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;

namespace LeviathanText.Application;

public sealed record PageSourceArchiveMember(int Position, string ImageFilename, string ImageMember, string PageMember,
    int Width, int Height, int RegionCount, int LineCount, string ImageSha256, string PageMemberSha256, string PageXmlSha256);

public sealed record PageSourceArchiveManifest(string ArchiveSha256, string Format, string? MetsSha256,
    IReadOnlyList<PageSourceArchiveMember> Pages);

public sealed record PreparedArchivePage(NativeCapture Capture, PageXml.PageImportResult Layout, string Xml);

public sealed partial class InterchangeService
{
    private const string ArchiveChecksum = "page-archive:sourceSha256";
    private const string ArchiveManifest = "page-archive:manifestSha256";
    private const string ArchivePosition = "page-archive:position";
    private const string ArchiveManifestRole = "page-source-archive-manifest";

    public static (string Content, string Sha256) DescribePageSourceArchive(PageSourceArchiveManifest manifest)
    {
        string original = ContractJson.ToJson(manifest);
        return (original, PageAttachmentHash(original));
    }

    public (long Version, IReadOnlyList<NativeObject> Objects) ImportPageSourceArchive(NativeProject project,
        PageSourceArchiveManifest manifest, IReadOnlyList<PreparedArchivePage> admitted, string? originalMets)
    {
        var (manifestContent, manifestHash) = DescribePageSourceArchive(manifest);
        var added = new List<NativeObject>(admitted.Count);
        var identities = project.Objects.SelectMany(ArchivePageIdentities).ToHashSet();
        foreach (var (member, page) in manifest.Pages.Zip(admitted))
        {
            var capture = page.Capture;
            var surface = new NativeSurface
            {
                Id = NewId(EntityKind.Surface, project, "surf"),
                Kind = "codex-page",
                ExternalRefs = new Dictionary<string, string> { [UploadFilenameRef] = member.ImageFilename },
                Captures = [capture],
                Regions = [],
                Lines = [],
            };
            var owner = new NativeObject
            {
                Id = NewId(EntityKind.PhysicalObject, project, "obj"),
                Metadata = new Dictionary<string, string>
                {
                    [ArchiveChecksum] = manifest.ArchiveSha256,
                    [ArchiveManifest] = manifestHash,
                    [ArchivePosition] = member.Position.ToString(CultureInfo.InvariantCulture),
                },
                Attachments = member.Position == 1 ? [new NativeAttachment
                {
                    Id = $"att-{Guid.NewGuid().ToString("N")[..12]}", Name = "page-source-manifest.json",
                    MediaType = "application/json", Content = manifestContent, Sha256 = manifestHash, Role = ArchiveManifestRole,
                }, .. SavedMets()] : [],
                Surfaces = [surface],
            };
            var imported = AttachPositionedPage(owner, surface, capture, page.Layout, page.Xml, Path.GetFileName(member.PageMember));
            if (!ArchivePageIdentities(imported).All(identities.Add))
                throw new InvalidDataException("The archive would introduce an ambiguous workspace identity. Preview it again before importing.");
            added.Add(imported);
        }
        if (added.Count != manifest.Pages.Count || added.Count != admitted.Count || added.Count == 0)
            throw new InvalidDataException("Import requires every page and image in the approved archive.");
        long version = projects.Save(project with { Objects = [.. project.Objects, .. added] });
        return (version, added);

        IEnumerable<NativeAttachment> SavedMets()
        {
            if (originalMets is not null && manifest.MetsSha256 is { } checksum)
                yield return new NativeAttachment
                {
                    Id = $"att-{Guid.NewGuid().ToString("N")[..12]}", Name = "METS.xml", MediaType = "application/xml",
                    Content = originalMets, Sha256 = checksum, Role = "original-page-archive-mets",
                };
        }
    }

    /// <summary>Confirm an exact archive retry against its retained manifest, sources and original PAGE bindings.</summary>
    public static IReadOnlyList<NativeObject>? FindPageSourceArchive(NativeProject project, PageSourceArchiveManifest manifest)
    {
        var registered = project.Objects.Where(obj => obj.Metadata.GetValueOrDefault(ArchiveChecksum) == manifest.ArchiveSha256).ToArray();
        if (registered.Length == 0) return null;
        var (content, hash) = DescribePageSourceArchive(manifest);
        if (registered.Length != manifest.Pages.Count) throw ArchiveReceiptUnavailable();
        var ordered = new List<NativeObject>(registered.Length);
        foreach (var page in manifest.Pages)
        {
            var matches = registered.Where(obj => obj.Metadata.GetValueOrDefault(ArchivePosition)
                == page.Position.ToString(CultureInfo.InvariantCulture)).Take(2).ToArray();
            if (matches.Length != 1) throw ArchiveReceiptUnavailable();
            var owner = matches[0];
            if (owner.Metadata.GetValueOrDefault(ArchiveManifest) != hash
                || owner.Metadata.GetValueOrDefault("page:sourceSha256") != page.PageXmlSha256
                || owner.Surfaces.Count != 1 || owner.Surfaces[0].Captures.Count != 1)
                throw ArchiveReceiptUnavailable();
            var surface = owner.Surfaces[0];
            var capture = surface.Captures[0];
            if (surface.ExternalRefs.GetValueOrDefault(UploadFilenameRef) != page.ImageFilename
                || capture.Frame.ImageRef != capture.Id || capture.Frame.ImageChecksum is not { Algorithm: "sha256" } checksum
                || checksum.Digest != page.ImageSha256 || capture.WidthPx != page.Width || capture.HeightPx != page.Height)
                throw ArchiveReceiptUnavailable();
            var markup = owner.Attachments.Where(item => item.Role == "original-page-markup").Take(2).ToArray();
            if (markup.Length != 1 || markup[0].Sha256 != page.PageXmlSha256 || PageAttachmentHash(markup[0].Content) != page.PageXmlSha256
                || markup[0].Name != Path.GetFileName(page.PageMember))
                throw ArchiveReceiptUnavailable();
            ordered.Add(owner);
        }
        var retained = ordered[0].Attachments.Where(item => item.Role == ArchiveManifestRole).Take(2).ToArray();
        if (retained.Length != 1 || retained[0].Sha256 != hash || retained[0].Content != content)
            throw ArchiveReceiptUnavailable();
        var retainedMets = ordered[0].Attachments.Where(item => item.Role == "original-page-archive-mets").Take(2).ToArray();
        if (manifest.MetsSha256 is { } mets && (retainedMets.Length != 1 || retainedMets[0].Sha256 != mets
            || PageAttachmentHash(retainedMets[0].Content) != mets)) throw ArchiveReceiptUnavailable();
        return ordered;
    }

    private static IEnumerable<EntityId> ArchivePageIdentities(NativeObject owner)
    {
        yield return owner.Id;
        foreach (var surface in owner.Surfaces)
        {
            yield return surface.Id;
            foreach (var capture in surface.Captures) yield return capture.Id;
            foreach (var region in surface.Regions) yield return region.Id;
            foreach (var line in surface.Lines) yield return line.Id;
            foreach (var revision in surface.Revisions) yield return revision.Id;
        }
    }

    public static LeviathanException ArchiveReceiptUnavailable() => new(new LeviathanError
    {
        Code = ErrorCode.RevisionConflict, Scope = "page-source-archive",
        Message = "This archive was registered, but one or more saved page associations or source files changed. Check the collection.",
    });
}
