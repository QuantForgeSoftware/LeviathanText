namespace LeviathanText.Layout;

/// <summary>Geometry-only selection and ordering in the original image frame.</summary>
public sealed record TargetLeafReadingOrder(double? RightFraction, double? HeaderTopFraction)
{
    public const string Method = "target-leaf-reading-order-v1";

    public readonly record struct LineBounds(double Left, double Top, double Bottom);

    /// <summary>
    /// Excludes whole rows whose left edge is outside the chosen leaf. Promotes rows
    /// centered in the header band, preserving relative order in both groups.
    /// </summary>
    public IReadOnlyList<T> Apply<T>(IReadOnlyList<T> source, int width, int height, Func<T, LineBounds> bounds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Validate(RightFraction, nameof(RightFraction));
        Validate(HeaderTopFraction, nameof(HeaderTopFraction));
        if (RightFraction is null && HeaderTopFraction is null) return source;

        var headers = new List<T>();
        var body = new List<T>();
        foreach (var line in source)
        {
            var box = bounds(line);
            if (RightFraction is { } right && box.Left >= right * width) continue;
            var centerY = box.Top / 2 + box.Bottom / 2;
            if (HeaderTopFraction is { } header && centerY < header * height)
                headers.Add(line);
            else
                body.Add(line);
        }
        headers.AddRange(body);
        return headers;
    }

    private static void Validate(double? fraction, string name)
    {
        if (fraction.HasValue && !(fraction > 0 && fraction <= 1))
            throw new ArgumentOutOfRangeException(name, "Use a fraction greater than zero and at most one.");
    }
}
