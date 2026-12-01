using SkiaSharp;

namespace LeviathanText.Recognition;

/// <summary>A loaded line recognizer, its input contract, and its provenance. The caller owns its lifetime.</summary>
public sealed class LineRecognitionPackage(
    ICtcRecognizer recognizer, IDisposable runtime, LinePreprocessingProfile profile,
    LinePreprocessingProfile? datasetProfile, string modelName, string? declaredName,
    string? checkpointDigest, string labelSetHash) : IOcrLineModel
{
    public ICtcRecognizer Recognizer { get; } = recognizer;
    public LinePreprocessingProfile PreprocessingProfile { get; } = profile;
    public LinePreprocessingProfile? DatasetPreprocessingProfile { get; } = datasetProfile;
    public string ModelName { get; } = modelName;
    public string? DeclaredName { get; } = declaredName;
    public string? CheckpointDigest { get; } = checkpointDigest;
    public string LabelSetHash { get; } = labelSetHash;
    public string? Attribution { get; init; }
    public string? TrainingReceiptDigest { get; init; }
    public LineImage PrepareLine(SKBitmap crop) => LinePreprocessor.Apply(crop, PreprocessingProfile);
    public string InputContractHash => LabelSetHash;
    public string TransformDescription => PreprocessingProfile.Describe();
    public string Version(string legacyFallback) =>
        CheckpointDigest is { Length: >= 12 } digest ? digest[..12] : legacyFallback;
    public void RequireStandardGeometry() => PreprocessingProfile.RequireStandardGeometry();
    public IOcrLineBatch StartBatch(CancellationToken cancellation = default) =>
        new CtcLineBatch(Recognizer, PreprocessingProfile, cancellation);
    public void Dispose() => runtime.Dispose();
}
