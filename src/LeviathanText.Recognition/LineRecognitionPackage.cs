using SkiaSharp;

namespace LeviathanText.Recognition;

/// <summary>A loaded line recognizer, its input contract, and its provenance. The caller owns its lifetime.</summary>
public sealed class LineRecognitionPackage(
    ICtcRecognizer recognizer, IDisposable runtime, LinePreprocessingProfile profile,
    LinePreprocessingProfile? datasetProfile, string modelName, string? declaredName,
    string? checkpointDigest, string labelSetHash) : IDisposable
{
    public ICtcRecognizer Recognizer { get; } = recognizer;
    public LinePreprocessingProfile PreprocessingProfile { get; } = profile;
    public LinePreprocessingProfile? DatasetPreprocessingProfile { get; } = datasetProfile;
    public string ModelName { get; } = modelName;
    public string? DeclaredName { get; } = declaredName;
    public string? CheckpointDigest { get; } = checkpointDigest;
    public string LabelSetHash { get; } = labelSetHash;
    public string? Attribution { get; init; }
    public LineImage PrepareLine(SKBitmap crop) => LinePreprocessor.Apply(crop, PreprocessingProfile);
    public void Dispose() => runtime.Dispose();
}
