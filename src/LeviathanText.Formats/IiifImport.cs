using System.Text.Json;

namespace LeviathanText.Formats;

/// <summary>
/// Bounded IIIF Presentation 2 and 3 import (project-plan §3: bounded IIIF workflow — preserve
/// source/canvas identifiers, attribution and available views; keep cached projects
/// usable offline). Only canvas/image structure is mapped; IIIF hosting is out of scope.
/// Multiple views of one surface stay separate captures — coordinates are never merged
/// without registration.
/// </summary>
public static class IiifImport
{
    public const int MaxBrowserCanvases = 1000;

    public sealed record CanvasRecord(
        string CanvasId,
        string? CanvasLabel,
        IReadOnlyList<ImageRecord> Images)
    {
        public string? Attribution { get; init; }
        public string? RightsUri { get; init; }
    }

    public sealed record ImageRecord(string ImageUrl, string? ServiceUrl);

    public sealed record ManifestResult(
        string? ManifestId,
        string? ManifestLabel,
        string? RightsStatement,
        IReadOnlyList<CanvasRecord> Canvases)
    {
        public string? RightsUri { get; init; }
    }

    public static ManifestResult ParseManifest(string json) => ParseManifest(json, browserUpload: false);

    public static ManifestResult ParseBrowserManifest(string json) => ParseManifest(json, browserUpload: true);

    private static ManifestResult ParseManifest(string json, bool browserUpload)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("A IIIF manifest must be a JSON object.");

        var context = root.GetPropertySafe("@context");
        if (DeclaresPresentation2(context)
            || context.ValueKind == JsonValueKind.Undefined && TextOf(root, "@type") == "sc:Manifest")
            return ParsePresentation2(root, browserUpload);
        if (context.ValueKind == JsonValueKind.String && !context.GetString()!.Contains("presentation/3"))
            throw new InvalidDataException("Only IIIF Presentation 2 and 3 manifests are accepted.");
        if (browserUpload && (TextOf(root, "type") != "Manifest" || context.ValueKind != JsonValueKind.Undefined
            && !HasContext(context, "http://iiif.io/api/presentation/3/context.json",
                "https://iiif.io/api/presentation/3/context.json")))
            throw new InvalidDataException("Choose a IIIF Presentation 2 or 3 manifest file.");

        var canvases = new List<CanvasRecord>();
        var items = root.GetPropertySafe("items");
        if (items.ValueKind == JsonValueKind.Array)
        {
            CheckBrowserCanvasLimit(items, browserUpload);
            foreach (var canvas in items.EnumerateArray())
            {
                var canvasId = TextOf(canvas, "id");
                var canvasLabel = LabelOf(canvas);
                var images = new List<ImageRecord>();

                foreach (var page in ItemsOf(canvas))
                foreach (var annotation in ItemsOf(page))
                {
                    var body = annotation.GetPropertySafe("body");
                    if (TextOf(body, "type") != "Image") continue;
                    var imageUrl = ImageUrl(TextOf(body, "id"), browserUpload, presentation2: false);
                    if (imageUrl is null) continue;
                    var service = body.GetPropertySafe("service");
                    if (service.ValueKind == JsonValueKind.Array)
                        service = service.EnumerateArray().FirstOrDefault();
                    var serviceUrl = TextOf(service, "id") ?? TextOf(service, "@id");
                    images.Add(new ImageRecord(imageUrl, ServiceUrl(serviceUrl, browserUpload, presentation2: false)));
                }

                if (canvasId is not null)
                    canvases.Add(new CanvasRecord(canvasId, canvasLabel, images)
                    {
                        Attribution = RequiredStatementOf(canvas),
                        RightsUri = RightsUriOf(canvas),
                    });
            }
        }

        return new ManifestResult(TextOf(root, "id"), LabelOf(root), RequiredStatementOf(root), canvases)
        {
            RightsUri = RightsUriOf(root),
        };
    }

    private static IEnumerable<JsonElement> ItemsOf(JsonElement element)
    {
        var items = element.GetPropertySafe("items");
        return items.ValueKind == JsonValueKind.Array ? items.EnumerateArray() : [];
    }

    private static bool DeclaresPresentation2(JsonElement context) => HasContext(context,
        "http://iiif.io/api/presentation/2/context.json", "https://iiif.io/api/presentation/2/context.json");

    private static bool HasContext(JsonElement context, string http, string https)
    {
        bool Matches(JsonElement entry) => entry.ValueKind == JsonValueKind.String
            && (entry.GetString() == http || entry.GetString() == https);
        return context.ValueKind == JsonValueKind.Array
            ? context.EnumerateArray().Any(Matches)
            : Matches(context);
    }

    private static ManifestResult ParsePresentation2(JsonElement root, bool browserUpload)
    {
        if (TextOf(root, "@type") != "sc:Manifest")
            throw new InvalidDataException("Only IIIF Presentation 2 manifests with an embedded default sequence are accepted.");
        var sequences = root.GetPropertySafe("sequences");
        var first = sequences.ValueKind == JsonValueKind.Array ? sequences.EnumerateArray().FirstOrDefault() : default;
        var embedded = first.GetPropertySafe("canvases");
        if (embedded.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("The IIIF Presentation 2 manifest has no embedded default canvas sequence.");
        CheckBrowserCanvasLimit(embedded, browserUpload);

        var canvases = new List<CanvasRecord>();
        foreach (var canvas in embedded.EnumerateArray())
        {
            if (TextOf(canvas, "@id") is not { Length: > 0 } id || TextOf(canvas, "@type") != "sc:Canvas")
                continue;
            var images = new List<ImageRecord>();
            var annotations = canvas.GetPropertySafe("images");
            if (annotations.ValueKind == JsonValueKind.Array)
            {
                foreach (var annotation in annotations.EnumerateArray())
                {
                    if (TextOf(annotation, "motivation") != "sc:painting" || TextOf(annotation, "on") != id)
                        continue;
                    var resource = annotation.GetPropertySafe("resource");
                    if (TextOf(resource, "@type") != "dctypes:Image"
                        || ImageUrl(TextOf(resource, "@id"), browserUpload, presentation2: true) is not { } url)
                        continue;
                    var service = resource.GetPropertySafe("service");
                    if (service.ValueKind == JsonValueKind.Array)
                        service = service.EnumerateArray().FirstOrDefault();
                    images.Add(new ImageRecord(url, ServiceUrl(TextOf(service, "@id"), browserUpload, presentation2: true)));
                }
            }
            canvases.Add(new CanvasRecord(id, LegacyDisplayValue(canvas.GetPropertySafe("label")), images)
            {
                Attribution = LegacyDisplayValue(canvas.GetPropertySafe("attribution")),
                RightsUri = HttpUrl(TextOf(canvas, "license")),
            });
        }
        return new ManifestResult(TextOf(root, "@id"), LegacyDisplayValue(root.GetPropertySafe("label")),
            LegacyDisplayValue(root.GetPropertySafe("attribution")), canvases)
        {
            RightsUri = HttpUrl(TextOf(root, "license")),
        };
    }

    private static string? LegacyDisplayValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
            return value.GetString();
        if (value.ValueKind != JsonValueKind.Array)
            return TextOf(value, "@value");
        string? fallback = null;
        foreach (var entry in value.EnumerateArray())
        {
            var label = entry.ValueKind == JsonValueKind.String ? entry.GetString() : TextOf(entry, "@value");
            if (string.IsNullOrWhiteSpace(label))
                continue;
            if (string.Equals(TextOf(entry, "@language"), "en", StringComparison.OrdinalIgnoreCase))
                return label;
            fallback ??= label;
        }
        return fallback;
    }

    private static string? TextOf(JsonElement element, string name)
    {
        var value = element.GetPropertySafe(name);
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static string? HttpUrl(string? text) => Uri.TryCreate(text, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 ? text : null;

    private static string? ImageUrl(string? text, bool browserUpload, bool presentation2) =>
        browserUpload ? RequireBrowserHttpUrl(text) : presentation2 ? HttpUrl(text) : text;

    private static string? ServiceUrl(string? text, bool browserUpload, bool presentation2) =>
        text is null ? null : ImageUrl(text, browserUpload, presentation2);

    private static string RequireBrowserHttpUrl(string? text)
    {
        if (text is null || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0
            || uri.Host.Length == 0 || !uri.IsWellFormedOriginalString())
            throw new InvalidDataException("IIIF images and image services must use absolute HTTP or HTTPS URLs without credentials.");
        return text;
    }

    private static void CheckBrowserCanvasLimit(JsonElement canvases, bool browserUpload)
    {
        if (browserUpload && canvases.GetArrayLength() > MaxBrowserCanvases)
            throw new InvalidDataException($"Choose a IIIF manifest with up to {MaxBrowserCanvases} canvases.");
    }

    private static string? LabelOf(JsonElement element) => FirstDisplayValue(element.GetPropertySafe("label"));

    private static string? RequiredStatementOf(JsonElement element) =>
        FirstDisplayValue(element.GetPropertySafe("requiredStatement").GetPropertySafe("value"));

    private static string? RightsUriOf(JsonElement element) =>
        TextOf(element, "rights") is { } rights && Uri.TryCreate(rights, UriKind.Absolute, out _) ? rights : null;

    // The bounded native fields hold one string. Prefer English, then an unlocalized value,
    // then the first supplied translation when those languages are absent.
    private static string? FirstDisplayValue(JsonElement localized)
    {
        if (localized.ValueKind == JsonValueKind.Array) return FirstString(localized);
        if (localized.ValueKind != JsonValueKind.Object) return null;
        return FirstString(localized.GetPropertySafe("en")) ?? FirstString(localized.GetPropertySafe("none"))
            ?? localized.EnumerateObject().Select(language => FirstString(language.Value)).FirstOrDefault(value => value is not null);

        static string? FirstString(JsonElement array) => array.ValueKind == JsonValueKind.Array
            && array.GetArrayLength() > 0
            && array[0].ValueKind == JsonValueKind.String
            ? array[0].GetString()
            : null;
    }

    private static JsonElement GetPropertySafe(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;
}
