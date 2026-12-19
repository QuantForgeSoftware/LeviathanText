using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>
/// Shared source-bound layout recovery choice used by project layout detection and
/// the CLI recovery commands. A candidate replaces the original only when the image
/// supports it; otherwise the original layout is retained and the reason is logged.
/// </summary>
public static class GuardedLayoutChoice
{
    public const string ContrastFallbackMethod = "contrast-fallback-v1";
    public const string SlopedBodyMethod = "sloped-body-recovery-v1";
    public const string Method = "guarded-layout-choice-v1";

    public sealed record Decision(
        LayoutResult Layout,
        string Reason,
        bool Changed,
        bool NeedsReview = false,
        BodyProfileLineRecovery.SlopedRun? SlopedProposal = null);

    public static Decision Choose(
        SKBitmap page,
        LayoutResult primary,
        LayoutResult? contrast = null,
        bool allowPaperGrid = true,
        bool allowContrast = true,
        string? unavailableReason = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(primary);
        string fallbackReason = unavailableReason ?? "original-layout-retained";
        if (page.Width <= 0 || page.Height <= 0)
            return new(primary, "invalid-frame", false);
        var sourcePrimary = primary;
        primary = ForegroundRowSupport.Filter(page, primary);
        bool primaryFiltered = !ReferenceEquals(primary, sourcePrimary);
        if (contrast is not null)
            contrast = ForegroundRowSupport.Filter(page, contrast);

        if (allowPaperGrid)
        {
            var existing = primary.Lines.Select(line => new SKRectI(line.Left, line.Top, line.Right, line.Bottom)).ToArray();
            var proposal = BodyProfileLineRecovery.ProposePaperSupportedGrid(page, existing, out string paperReason);
            if (proposal is not null)
            {
                var layout = ApplyPaperGrid(primary, proposal);
                return new(layout, $"used-{BodyProfileLineRecovery.PaperGridMethod}:{paperReason}", true, false, proposal);
            }
            if (paperReason == "parallel-writing-detected")
                fallbackReason = paperReason;
            else if (existing.Length < 12 && fallbackReason == "original-layout-retained")
                fallbackReason = "insufficient-rows-for-paper-grid";
            else if (fallbackReason == "original-layout-retained")
                fallbackReason = $"paper-grid:{paperReason}";
        }

        if (allowContrast && contrast is not null)
        {
            if (!LayoutContrast.HasSupportedPaperArea(page, out double lit))
                return new(primary, $"kept-original:contrast-rejected-low-paper-area({lit:0.00})", primaryFiltered);
            if (contrast.Lines.Count < primary.Lines.Count + 4 || primary.Lines.Count >= .85 * contrast.Lines.Count)
                return new(primary, $"kept-original:contrast-rejected-insufficient-row-gain({primary.Lines.Count}->{contrast.Lines.Count})", primaryFiltered);
            if (contrast.Lines.Count == 0 || contrast.Lines.Any(line =>
                    line.Left < 0 || line.Top < 0 || line.Right > page.Width || line.Bottom > page.Height ||
                    line.Right <= line.Left || line.Bottom <= line.Top))
                return new(primary, "kept-original:contrast-candidate-invalid-frame", primaryFiltered);
            var tag = ContrastFallbackMethod;
            var layout = contrast with
            {
                Method = $"{primary.Method}+{tag}",
                ParametersHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{primary.ParametersHash}:{contrast.ParametersHash}:{tag}")))
            };
            return new(layout, $"used-{tag}", true);
        }
        if (allowContrast && contrast is null && unavailableReason is not null)
            return new(primary, $"kept-original:{unavailableReason}", primaryFiltered);
        return new(primary, $"kept-original:{fallbackReason}", primaryFiltered);
    }

    /// <summary>Drop unsupported weak run/border rows on paper-supported frames; preserve titles and isolated rows.</summary>
    public static LayoutResult FilterForegroundRows(SKBitmap page, LayoutResult layout) =>
        ForegroundRowSupport.Filter(page, layout);

    public static LayoutResult ApplySlopedRun(LayoutResult primary, BodyProfileLineRecovery.SlopedRun proposal)
    {
        var lines = proposal.Lines.Select((rect, order) => new DetectedLine
        {
            Id = new EntityId(EntityKind.Region, $"sloped{rect.Top:x}-{rect.Bottom:x}"),
            Left = rect.Left,
            Top = rect.Top,
            Right = rect.Right,
            Bottom = rect.Bottom,
            OrderIndex = order,
        }).ToArray();
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{primary.ParametersHash}:{SlopedBodyMethod}:{proposal.Lines.Count}:" +
            $"{proposal.Correction.SourceBand}:{proposal.Correction.AnchorX:R}:{proposal.Correction.VerticalPixelsPerColumn:R}")));
        return primary with
        {
            Lines = lines,
            Method = $"{primary.Method}+{SlopedBodyMethod}",
            ParametersHash = hash,
        };
    }

    public static LayoutResult ApplyPaperGrid(LayoutResult primary, BodyProfileLineRecovery.SlopedRun proposal)
    {
        var lines = proposal.Lines.Select((rect, order) => new DetectedLine
        {
            Id = new EntityId(EntityKind.Region, $"paper{rect.Top:x}-{rect.Bottom:x}"),
            Left = rect.Left,
            Top = rect.Top,
            Right = rect.Right,
            Bottom = rect.Bottom,
            OrderIndex = order,
        }).ToArray();
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{primary.ParametersHash}:{BodyProfileLineRecovery.PaperGridMethod}:{proposal.Lines.Count}:" +
            $"{proposal.Correction.SourceBand}:{proposal.Correction.AnchorX:R}:{proposal.Correction.VerticalPixelsPerColumn:R}")));
        return primary with
        {
            Lines = lines,
            Method = $"{primary.Method}+{BodyProfileLineRecovery.PaperGridMethod}",
            ParametersHash = hash,
        };
    }
}
