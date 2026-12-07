using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Recognition;

/// <summary>Recognition of original line crops, with the input and model identity recorded in L0.</summary>
public interface IOcrLineModel : IDisposable
{
    string ModelName { get; }
    string? DeclaredName { get; }
    string? Attribution { get; }
    string InputContractHash { get; }
    string TransformDescription { get; }
    LineCropper.CropParameters? PolygonCrop => null;
    string Version(string legacyFallback);
    void RequireStandardGeometry();
    IOcrLineBatch StartBatch(CancellationToken cancellation = default);
}

/// <summary>Add consumes the pixels before returning. The caller keeps ownership of the bitmap.</summary>
public interface IOcrLineBatch
{
    void Add(SKBitmap crop);
    IReadOnlyList<RecognitionResult> Complete();
}

public sealed class CtcLineBatch(ICtcRecognizer recognizer, LinePreprocessingProfile profile,
    CancellationToken cancellation) : IOcrLineBatch
{
    private readonly List<LineImage> _lines = [];

    public void Add(SKBitmap crop)
    {
        cancellation.ThrowIfCancellationRequested();
        _lines.Add(LinePreprocessor.Apply(crop, profile));
    }

    public IReadOnlyList<RecognitionResult> Complete()
    {
        cancellation.ThrowIfCancellationRequested();
        if (_lines.Count == 0) return [];
        return recognizer is NomikosCalamariRecognizer nomikos
            ? nomikos.RecognizeBatch(_lines, cancellation)
            : recognizer.Recognize(_lines);
    }
}
