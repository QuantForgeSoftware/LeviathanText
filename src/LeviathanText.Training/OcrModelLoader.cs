using LeviathanText.Contracts;
using LeviathanText.Recognition;

namespace LeviathanText.Training;

/// <summary>Opens either a LeviathanText training checkpoint or the pinned NOMIKOS inference package.</summary>
public static class OcrModelLoader
{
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
