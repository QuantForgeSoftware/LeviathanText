using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Recognition;
using Microsoft.ML.OnnxRuntime;

namespace LeviathanText.Training;

/// <summary>Opens a LeviathanText training checkpoint or a local NOMIKOS inference package.</summary>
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

    public static LineRecognitionPackage Load(string directory, bool allowPrivateAdaptation = false)
    {
        var pinnedNomikos = NomikosModelPackage.IsPresent(directory);
        if (pinnedNomikos || NomikosAdaptationPackage.IsPresent(directory))
        {
            try
            {
                if (!pinnedNomikos)
                {
                    if (!allowPrivateAdaptation)
                        throw new InvalidDataException("Private NOMIKOS adaptations require an explicitly selected local package.");
                    return NomikosAdaptationPackage.Load(directory);
                }

                var model = new NomikosCalamariRecognizer(NomikosModelPackage.ReadWeights(directory));
                var profile = LinePreprocessingProfile.NomikosCalamari();
                return new(model, model, profile, profile, NomikosCalamariRecognizer.ModelId,
                    NomikosCalamariRecognizer.ModelId, NomikosCalamariRecognizer.WeightsSha256, model.CodecHash)
                { Attribution = NomikosCalamariRecognizer.Attribution };
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or
                UnauthorizedAccessException or OnnxRuntimeException)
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
