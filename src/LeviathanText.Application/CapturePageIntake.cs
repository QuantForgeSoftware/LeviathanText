using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

public sealed partial class InterchangeService
{
    public static NativeCapture RequirePageUploadTarget(NativeProject project, EntityId surfaceId, EntityId captureId) =>
        ResolvePageUploadTarget(project, surfaceId, captureId).Capture;

    public (NativeObject Object, NativeSurface Surface, long Version, string AttachmentSha256, IReadOnlyList<PageXml.ImportIssue> Issues)
        ImportPageOnCapture(NativeProject project, EntityId surfaceId, EntityId captureId,
            CaptureDisplayDescriptor display, string xml, string attachmentName)
    {
        var (owner, surface, capture, filename) = ResolvePageUploadTarget(project, surfaceId, captureId);
        if (display.ProjectId != project.Id.ToString() || display.SurfaceId != surfaceId.ToString()
            || display.CaptureId != captureId.ToString() || display.SourceFrameRef != capture.Frame.ImageRef.ToString()
            || display.Orientation != "raw" || display.RecordedChecksumStatus != "verified"
            || display.RecordedSourceChecksum != capture.Frame.ImageChecksum
            || !string.Equals(display.ObservedSourceChecksum.Digest, capture.Frame.ImageChecksum.Digest, StringComparison.OrdinalIgnoreCase)
            || display.SourceWidth != capture.WidthPx || display.SourceHeight != capture.HeightPx)
            throw new InvalidDataException("Reload the source preview before attaching PAGE XML.");
        if (!ValidPageBasename(attachmentName) || Encoding.UTF8.GetByteCount(xml) > TeiXml.MaxAttachmentBytes)
            throw new InvalidDataException("Supply a PAGE XML file of up to 2 MiB with a filename and no path.");

        var parsed = PageXml.Import(xml, capture.Frame.ImageRef, capture.Frame.ImageChecksum, bindSingleImage: true);
        ValidatePositionedPage(parsed, filename, display.SourceWidth, display.SourceHeight);
        var imported = AttachPositionedPage(owner, surface, capture, parsed, xml, attachmentName);
        long version = projects.Save(project with { Objects = project.Objects.Select(obj => obj.Id == owner.Id ? imported : obj).ToArray() });
        return (imported, imported.Surfaces.Single(), version, imported.Metadata["page:sourceSha256"], parsed.Unsupported);
    }

    public static void ValidatePositionedPage(PageXml.PageImportResult parsed, string filename, int width, int height)
    {
        if (!string.Equals(parsed.ImageFilename, filename, StringComparison.Ordinal)
            || parsed.WidthPx != width || parsed.HeightPx != height)
            throw new InvalidDataException("PAGE imageFilename, imageWidth and imageHeight must match this uploaded source image.");

        bool Fits(PointD point) => point.X >= 0 && point.Y >= 0 && point.X <= width && point.Y <= height;
        if (parsed.Lines.Count == 0 || parsed.Regions.Any(region => region.Polygon.Count < 3 || !region.Polygon.All(Fits))
            || parsed.Lines.Any(line => (line.Polygon.Count < 3 && line.Baseline.Count < 2)
                || line.Polygon.Count is 1 or 2 || line.Baseline.Count == 1
                || !line.Polygon.All(Fits) || !line.Baseline.All(Fits)))
            throw new InvalidDataException("PAGE needs positioned text lines and geometry within the source image bounds.");
    }

    private static NativeObject AttachPositionedPage(NativeObject owner, NativeSurface surface, NativeCapture capture,
        PageXml.PageImportResult parsed, string xml, string attachmentName)
    {
        var (regions, lines, revisions) = ScopeImportedIds(parsed.Regions, parsed.Lines, parsed.Revisions, ImportScopeToken(capture.Id));
        var updated = surface with { Regions = regions, Lines = lines, Revisions = revisions };
        string hash = PageAttachmentHash(xml);
        return owner with
        {
            Metadata = new Dictionary<string, string>(owner.Metadata) { ["page:sourceSha256"] = hash },
            Attachments = [.. owner.Attachments, new NativeAttachment
            {
                Id = $"att-{Guid.NewGuid().ToString("N")[..12]}", Name = attachmentName, MediaType = "application/xml",
                Sha256 = hash, Content = xml, Role = "original-page-markup",
            }],
            Surfaces = [updated],
        };
    }

    public static (NativeObject Object, NativeSurface Surface, IReadOnlyList<PageXml.ImportIssue> Issues)?
        ConfirmPageOnCapture(NativeProject project, EntityId surfaceId, EntityId captureId,
            string attachmentSha256, string attachmentName)
    {
        var (owner, surface, capture, filename) = ResolvePageCapture(project, surfaceId, captureId);
        if (!ValidPageBasename(attachmentName) || owner.Metadata.GetValueOrDefault("page:sourceSha256") != attachmentSha256)
            return null;
        var originals = owner.Attachments.Where(item => item.Role == "original-page-markup").ToArray();
        if (originals.Length != 1) return null;
        var original = originals[0];
        if (original.Name != attachmentName || original.Sha256 != attachmentSha256 || Encoding.UTF8.GetByteCount(original.Content) > TeiXml.MaxAttachmentBytes
            || PageAttachmentHash(original.Content) != attachmentSha256)
            return null;

        var parsed = PageXml.Import(original.Content, capture.Frame.ImageRef, capture.Frame.ImageChecksum, bindSingleImage: true);
        if (parsed.ImageFilename != filename || parsed.WidthPx != capture.WidthPx || parsed.HeightPx != capture.HeightPx
            || parsed.Lines.Count == 0 || parsed.Regions.Count != surface.Regions.Count || parsed.Lines.Count != surface.Lines.Count)
            return null;

        var (regions, lines, _) = ScopeImportedIds(parsed.Regions, parsed.Lines, parsed.Revisions, ImportScopeToken(capture.Id));
        if (!surface.Regions.Zip(regions).All(pair => SameRegion(pair.First, pair.Second))
            || !surface.Lines.Zip(lines).All(pair => SameLine(pair.First, pair.Second)))
            return null;
        return (owner, surface, parsed.Unsupported);

        static bool SameRegion(NativeRegion current, NativeRegion imported) => current.Id == imported.Id
            && current.FrameRef == imported.FrameRef && current.ReadingOrderIndex == imported.ReadingOrderIndex
            && current.Direction == imported.Direction && current.Script == imported.Script
            && current.Polygon.SequenceEqual(imported.Polygon);

        static bool SameLine(NativeLine current, NativeLine imported) => current.Id == imported.Id
            && current.RegionId == imported.RegionId && current.FrameRef == imported.FrameRef
            && current.Direction == imported.Direction && current.Script == imported.Script
            && current.Polygon.SequenceEqual(imported.Polygon) && current.Baseline.SequenceEqual(imported.Baseline);
    }

    private static (NativeObject Owner, NativeSurface Surface, NativeCapture Capture, string Filename) ResolvePageUploadTarget(
        NativeProject project, EntityId surfaceId, EntityId captureId)
    {
        var target = ResolvePageCapture(project, surfaceId, captureId);
        var (owner, surface, _, _) = target;
        if (surface.Regions.Count != 0 || surface.Lines.Count != 0 || surface.Revisions.Count != 0
            || surface.ReviewDecisions.Count != 0 || surface.Annotations.Count != 0 || surface.AnnotationRetractions.Count != 0
            || surface.GeometryEdits.Count != 0 || owner.Metadata.ContainsKey("page:sourceSha256")
            || owner.Attachments.Any(item => item.Role == "original-page-markup"))
            throw new InvalidDataException("This page already has a layout or history. Attach PAGE XML to a blank image page.");
        return target;
    }

    private static (NativeObject Owner, NativeSurface Surface, NativeCapture Capture, string Filename) ResolvePageCapture(
        NativeProject project, EntityId surfaceId, EntityId captureId)
    {
        var surface = NativeImageTarget.Surface(project, surfaceId);
        var capture = NativeImageTarget.Capture(project, surface, "PAGE upload requires a source capture.");
        var owner = project.Objects.Single(obj => obj.Surfaces.Any(candidate => candidate.Id == surfaceId));
        var filename = surface.ExternalRefs.GetValueOrDefault(UploadFilenameRef);
        if (owner.Surfaces.Count != 1 || project.Objects.Count(obj => obj.Id == owner.Id) != 1
            || surface.Captures.Count != 1 || capture.Id != captureId || capture.Frame.ImageRef != captureId
            || capture.WidthPx is not > 0 || capture.HeightPx is not > 0
            || filename is null || !ValidPageBasename(filename))
            throw new InvalidDataException("Choose the only source capture on a page created with Upload page images.");
        return (owner, surface, capture, filename);
    }

    private static bool ValidPageBasename(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 255
        && name is not ("." or "..") && name.IndexOfAny(['/', '\\']) < 0 && !name.Any(char.IsControl);
}
