using System.Globalization;
using LeviathanText.Formats;
using LeviathanText.Layout;

namespace LeviathanText.Cli;

internal static class ImageLayoutOptions
{
    internal static TargetLeafReadingOrder? Read(string[] args)
    {
        var right = Fraction(args, "--target-leaf-right");
        var header = Fraction(args, "--header-top");
        return right is null && header is null ? null : new(right, header);
    }

    private static double? Fraction(string[] args, string flag)
    {
        if (args.Skip(4).Any(value => value.StartsWith(flag + "=", StringComparison.Ordinal)))
            throw new ArgumentException($"Use {flag} followed by a fraction.");
        var index = Array.IndexOf(args, flag, 4);
        if (index < 0) return null;
        if (index == args.Length - 1 || Array.LastIndexOf(args, flag) != index
            || !double.TryParse(args[index + 1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            || !(value > 0 && value <= 1))
            throw new ArgumentException($"Supply one {flag} fraction greater than zero and at most one.");
        return value;
    }

    internal static TargetLeafReadingOrder.LineBounds Bounds(NativeLine line)
    {
        var shape = line.Polygon.Count >= 3 ? line.Polygon : line.Baseline;
        return new(shape.Min(point => point.X), shape.Min(point => point.Y), shape.Max(point => point.Y));
    }

    internal static object? Receipt(TargetLeafReadingOrder? options, int inputLines, int selectedLines) =>
        options is null ? null : new
        {
            method = TargetLeafReadingOrder.Method,
            targetLeafRightFraction = options.RightFraction,
            headerTopFraction = options.HeaderTopFraction,
            inputLines,
            selectedLines,
        };
}
