using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Recognition;

namespace LeviathanText.Training;

/// <summary>A private NOMIKOS adaptation, supplied explicitly as a local inference package.</summary>
internal static class NomikosAdaptationPackage
{
    private const string ManifestName = "nomikos-adaptation.json";
    private const string TrainingReceiptName = "training-receipt.json";
    private const string WeightsName = "adapted-nomikos.onnx";
    private const int MaxWeightsBytes = 64 * 1024 * 1024;

    private sealed record Manifest(int FormatVersion, string ModelId, string BaseWeightsSha256,
        string WeightsSha256, string TrainingReceiptSha256, int Classes);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static bool IsPresent(string directory)
    {
        var manifest = new FileInfo(Path.Combine(directory, ManifestName));
        return manifest.Exists || manifest.LinkTarget is not null;
    }

    internal static LineRecognitionPackage Load(string directory)
    {
        ModelPackageLimits.EnsurePackageDirectory(directory);
        ModelPackageLimits.EnsureNoExecutablePayloads(directory);
        var manifestBytes = ReadPackageFile(directory, ManifestName, ModelPackageLimits.MaxManifestBytes);
        var manifest = JsonSerializer.Deserialize<Manifest>(manifestBytes, JsonOptions);
        if (manifest is null || manifest.FormatVersion != 1 ||
            !ModelPackageLimits.IsPackageLocalName(manifest.ModelId) || manifest.ModelId.Length > 100 ||
            manifest.ModelId.Equals(NomikosCalamariRecognizer.ModelId, StringComparison.OrdinalIgnoreCase) ||
            !NomikosCalamariRecognizer.WeightsSha256.Equals(manifest.BaseWeightsSha256, StringComparison.OrdinalIgnoreCase) ||
            !IsSha256(manifest.WeightsSha256) || !IsSha256(manifest.TrainingReceiptSha256) ||
            manifest.Classes is < 2 or > 4096)
            throw new InvalidDataException("The NOMIKOS adaptation manifest must identify its version, model, base checkpoint, weights, training receipt and class count.");

        var receipt = ReadPackageFile(directory, TrainingReceiptName, ModelPackageLimits.MaxManifestBytes);
        if (!manifest.TrainingReceiptSha256.Equals(
            Convert.ToHexStringLower(SHA256.HashData(receipt)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The NOMIKOS training receipt does not match the private package manifest.");

        var bytes = ReadPackageFile(directory, WeightsName, MaxWeightsBytes);
        var model = NomikosCalamariRecognizer.OpenAdaptation(bytes, manifest.WeightsSha256, manifest.Classes);
        var profile = LinePreprocessingProfile.NomikosCalamari();
        return new(model, model, profile, profile, manifest.ModelId, manifest.ModelId,
            manifest.WeightsSha256.ToLowerInvariant(), model.CodecHash)
        {
            TrainingReceiptDigest = manifest.TrainingReceiptSha256.ToLowerInvariant(),
            Attribution = $"{NomikosCalamariRecognizer.Attribution}. Local adaptation, training receipt SHA-256 {manifest.TrainingReceiptSha256.ToLowerInvariant()}.",
        };
    }

    private static byte[] ReadPackageFile(string directory, string file, long limit)
    {
        var path = Path.Combine(directory, file);
        ModelPackageLimits.EnsurePackageFile(path, limit, file);
        using var input = File.OpenRead(path);
        if (input.Length <= 0 || input.Length > limit)
            throw new InvalidDataException($"{file} is empty or exceeds the private package limit.");
        var bytes = new byte[checked((int)input.Length)];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1)
            throw new InvalidDataException($"{file} changed while the private package was read.");
        return bytes;
    }

    private static bool IsSha256(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
}
