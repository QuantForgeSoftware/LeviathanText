using LeviathanText.Recognition;
using LeviathanText.Training;

namespace LeviathanText.Cli;

/// <summary>An explicitly chosen native model and its original training contract.</summary>
internal sealed record TrainingInitializationSource(LoadedRecognitionModel Package,
    LinePreprocessingProfile PreprocessingProfile, string Digest) : IDisposable
{
    public static TrainingInitializationSource Open(string directory)
    {
        var loaded = RecognitionModelLoader.Load(directory, [ModelTasks.Recognition]);
        try
        {
            if (loaded.Manifest is not { Architecture: "CrnnModel", TokenizerProfile: "grapheme-ctc" } manifest ||
                manifest.CheckpointDigest is not { Length: 64 } || !manifest.CheckpointDigest.All(char.IsAsciiHexDigit) ||
                loaded.DatasetPreprocessingProfile is not { } preprocessing ||
                manifest.LabelSetHash != loaded.Metadata.LabelSetHash || manifest.NumClasses != loaded.Model.NumClasses ||
                manifest.HiddenSize != loaded.Model.HiddenSize || manifest.InputHeightPixels != loaded.Model.InputHeightPixels ||
                manifest.WidthDownsampleFactor != loaded.Model.WidthDownsampleFactor || manifest.Dropout != loaded.Model.Dropout)
                throw new InvalidDataException("Fine-tuning requires a verified native checkpoint with its architecture, alphabet and preprocessing contract.");
            if (TrainingRunManifestWriter.FileDigest(CheckpointStore.ModelPath(directory, manifest.ModelName, ".best")) !=
                manifest.CheckpointDigest)
                throw new InvalidDataException("The initialization checkpoint changed while opening the native package.");
            return new TrainingInitializationSource(loaded, preprocessing, manifest.CheckpointDigest);
        }
        catch
        {
            loaded.Model.Dispose();
            throw;
        }
    }

    public void Dispose() => Package.Model.Dispose();
}
