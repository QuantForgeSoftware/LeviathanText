using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Recognition;

namespace LeviathanText.Training;

/// <summary>Metadata for one discovered model package. Inspecting does not load weights.</summary>
public sealed record ModelPackageInfo(
    string Name,
    string Directory,
    string ModelName,
    string Task,
    int PackageFormatVersion,
    int NumClasses,
    long HiddenSize,
    double BestValidationCer,
    DateTimeOffset ModifiedAt)
{
    public string? Attribution { get; init; }
    public string? Source { get; init; }
    public string? TrainingReceiptSha256 { get; init; }
}

/// <summary>
/// Bounded, read-only model catalog. A broken or future-format package is skipped rather
/// than making the whole catalog unusable; callers that want a hard failure should use
/// <see cref="RecognitionModelLoader.Load"/> for one named package.
/// </summary>
public static class ModelPackageCatalog
{
    public static IReadOnlyList<ModelPackageInfo> List(
        string root,
        IReadOnlyCollection<string>? tasks = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        if (!Directory.Exists(root)) return [];

        var result = new List<ModelPackageInfo>();
        foreach (var directory in Directory.GetDirectories(root).OrderBy(path => path, StringComparer.Ordinal))
        {
            var info = Inspect(directory, tasks);
            if (info is not null) result.Add(info);
        }
        return result;
    }

    public static ModelPackageInfo? Find(
        string root,
        string name,
        IReadOnlyCollection<string>? tasks = null)
    {
        if (!ModelPackageLimits.IsPackageLocalName(name))
            return null;
        return Inspect(Path.Combine(root, name), tasks);
    }

    /// <summary>Bind a queued recognition request to its installed weights, labels and preprocessing.</summary>
    public static string RecognitionFingerprint(ModelPackageInfo package)
    {
        ModelPackageLimits.EnsurePackageDirectory(package.Directory);
        if (NomikosModelPackage.IsPresent(package.Directory))
        {
            // Loading the published ONNX package verifies this fixed publisher hash.
            return NomikosCalamariRecognizer.WeightsSha256;
        }
        if (NomikosAdaptationPackage.IsPresent(package.Directory))
            return NomikosAdaptationPackage.Fingerprint(package.Directory);

        string manifest = Path.Combine(package.Directory, RecognitionModelLoader.ManifestFileName);
        string metadata = CheckpointStore.MetadataPath(package.Directory, package.ModelName, ".best");
        string weights = CheckpointStore.ModelPath(package.Directory, package.ModelName, ".best");
        ModelPackageLimits.EnsurePackageFile(manifest, ModelPackageLimits.MaxManifestBytes, "run manifest");
        ModelPackageLimits.EnsurePackageFile(metadata, ModelPackageLimits.MaxMetadataBytes, "checkpoint metadata");
        ModelPackageLimits.EnsurePackageFile(weights, ModelPackageLimits.MaxModelBytes, "model weights");
        string metadataDigest = TrainingRunManifestWriter.FileDigest(metadata);
        string weightsDigest = TrainingRunManifestWriter.FileDigest(weights);
        if (metadataDigest.Length == 0 || weightsDigest.Length == 0)
            throw new InvalidDataException("The installed checkpoint and its metadata must both be available.");
        string digests = string.Join('\n', TrainingRunManifestWriter.FileDigest(manifest), metadataDigest, weightsDigest);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(digests)));
    }

    private static ModelPackageInfo? Inspect(string directory, IReadOnlyCollection<string>? tasks)
    {
        try
        {
            ModelPackageLimits.EnsurePackageDirectory(directory);
            if (!Directory.Exists(directory)) return null;
            ModelPackageLimits.EnsureNoExecutablePayloads(directory);
            var manifestPath = Path.Combine(directory, RecognitionModelLoader.ManifestFileName);
            ModelPackageLimits.EnsurePackageFile(manifestPath, ModelPackageLimits.MaxManifestBytes, "run manifest");
            TrainingRunManifest? manifest = null;
            if (File.Exists(manifestPath))
            {
                manifest = TrainingRunManifestWriter.Read(manifestPath);
                if (manifest.PackageFormatVersion > ModelPackageFormat.Current) return null;
            }
            var task = string.IsNullOrWhiteSpace(manifest?.Task) ? ModelTasks.Recognition : manifest.Task;
            if (tasks is not null && !tasks.Contains(task, StringComparer.OrdinalIgnoreCase)) return null;

            if (NomikosModelPackage.IsPresent(directory))
            {
                var weights = Path.Combine(directory, NomikosCalamariRecognizer.WeightsFile);
                ModelPackageLimits.EnsurePackageFile(weights, NomikosCalamariRecognizer.WeightsLength, "NOMIKOS weights");
                if (new FileInfo(weights).Length != NomikosCalamariRecognizer.WeightsLength) return null;
                return new ModelPackageInfo(Path.GetFileName(directory), directory, NomikosCalamariRecognizer.ModelId,
                    task, ModelPackageFormat.Legacy, 259, 200, 0.156, Directory.GetLastWriteTimeUtc(directory))
                {
                    Attribution = NomikosCalamariRecognizer.Attribution,
                    Source = NomikosCalamariRecognizer.ModelUrl + "/tree/" + NomikosCalamariRecognizer.Revision,
                };
            }
            if (string.Equals(task, ModelTasks.Recognition, StringComparison.OrdinalIgnoreCase) &&
                NomikosAdaptationPackage.IsPresent(directory))
            {
                var adaptation = NomikosAdaptationPackage.Describe(directory);
                return new ModelPackageInfo(Path.GetFileName(directory), directory, adaptation.ModelId,
                    task, adaptation.FormatVersion, adaptation.Classes, 200, 0, Directory.GetLastWriteTimeUtc(directory))
                {
                    Attribution = $"{adaptation.ModelId} (local adaptation of {NomikosCalamariRecognizer.Attribution})",
                    Source = NomikosCalamariRecognizer.ModelUrl + "/tree/" + NomikosCalamariRecognizer.Revision,
                    TrainingReceiptSha256 = adaptation.TrainingReceiptSha256.ToLowerInvariant(),
                };
            }

            var modelName = manifest?.ModelName;
            if (string.IsNullOrWhiteSpace(modelName))
            {
                var metadataFiles = Directory.GetFiles(directory, "*.best.json");
                if (metadataFiles.Length != 1) return null;
                modelName = Path.GetFileName(metadataFiles[0])[..^".best.json".Length];
            }

            if (!ModelPackageLimits.IsPackageLocalName(modelName)) return null;
            ModelPackageLimits.EnsurePackageFile(
                CheckpointStore.MetadataPath(directory, modelName, ".best"),
                ModelPackageLimits.MaxMetadataBytes, "checkpoint metadata");
            var metadata = CheckpointStore.ReadMetadata(directory, modelName, ".best");
            if (metadata.Labels.Count == 0) return null;
            var modelPath = CheckpointStore.ModelPath(directory, modelName, ".best");
            ModelPackageLimits.EnsurePackageFile(modelPath, ModelPackageLimits.MaxModelBytes, "model weights");
            if (!File.Exists(modelPath)) return null;
            var labels = new Recognition.LabelSet(metadata.Labels);
            if (!string.Equals(CheckpointStore.LabelSetHash(labels), metadata.LabelSetHash, StringComparison.Ordinal))
                return null;

            return new ModelPackageInfo(
                Path.GetFileName(directory),
                directory,
                modelName,
                task,
                manifest?.PackageFormatVersion ?? 0,
                labels.NumClasses,
                metadata.HiddenSize,
                metadata.BestValidationCer,
                Directory.GetLastWriteTimeUtc(directory));
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
