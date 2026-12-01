using LeviathanText.Contracts;
using LeviathanText.Recognition;

namespace LeviathanText.Training;

/// <summary>Opens either a LeviathanText training checkpoint or the pinned NOMIKOS inference package.</summary>
public static class OcrModelLoader
{
    public const string NeonJobDigest = "hosted:" + GeminiNeonSettings.ModelId;

    public static IOcrLineModel OpenJobInput(string digest, string scope)
    {
        if (digest == NeonJobDigest) return new GeminiNeonRecognizer(GeminiNeonSettings.Require());
        if (!digest.StartsWith("pkg:", StringComparison.Ordinal))
            throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = scope,
                Message = "Recognition requires a local package or the configured hosted model." });
        var directory = digest["pkg:".Length..];
        if (!Directory.Exists(directory))
            throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = directory,
                RemedyHint = RemedyHint.ReRunStage, Message = "Model package directory does not exist on this worker host." });
        return Load(directory);
    }

    public static LineRecognitionPackage Load(string directory)
    {
        if (NomikosModelPackage.IsPresent(directory))
        {
            try
            {
                var model = new NomikosCalamariRecognizer(NomikosModelPackage.ReadWeights(directory));
                var profile = LinePreprocessingProfile.NomikosCalamari();
                return new(model, model, profile, profile, NomikosCalamariRecognizer.ModelId,
                    NomikosCalamariRecognizer.ModelId, NomikosCalamariRecognizer.WeightsSha256, model.CodecHash)
                { Attribution = NomikosCalamariRecognizer.Attribution };
            }
            catch (InvalidDataException ex)
            {
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.ModelIncompatible, Scope = directory, Message = ex.Message,
                    RemedyHint = RemedyHint.ReRunStage,
                });
            }
        }

        var loaded = RecognitionModelLoader.Load(directory);
        var name = loaded.Manifest?.ModelName ?? RecognitionModelLoader.FindModelName(directory);
        return new(loaded.CreateRecognizer(), loaded.Model, loaded.PreprocessingProfile,
            loaded.DatasetPreprocessingProfile, name, loaded.Manifest?.ModelName,
            loaded.Manifest?.CheckpointDigest, loaded.Metadata.LabelSetHash);
    }
}
