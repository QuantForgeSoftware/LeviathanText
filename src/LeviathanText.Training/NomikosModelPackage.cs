using LeviathanText.Recognition;

namespace LeviathanText.Training;

/// <summary>Installs the publisher's fixed ONNX release into the local model catalog.</summary>
public static class NomikosModelPackage
{
    public const string ProjectUrl = "https://github.com/kkkamur07/nomikos";
    public const string SourceRevision = "38e6a0a15c4d1652bc8f0cc7551ada9a07289696";
    private const string DownloadUrl = NomikosCalamariRecognizer.ModelUrl + "/resolve/" + NomikosCalamariRecognizer.Revision + "/best.onnx";

    internal static bool IsPresent(string directory) =>
        File.Exists(Path.Combine(directory, NomikosCalamariRecognizer.WeightsFile))
        && !File.Exists(Path.Combine(directory, RecognitionModelLoader.ManifestFileName))
        && !Directory.EnumerateFiles(directory, "*.best.json").Any();

    internal static byte[] ReadWeights(string directory)
    {
        ModelPackageLimits.EnsurePackageDirectory(directory);
        ModelPackageLimits.EnsureNoExecutablePayloads(directory);
        var path = Path.Combine(directory, NomikosCalamariRecognizer.WeightsFile);
        ModelPackageLimits.EnsurePackageFile(path, NomikosCalamariRecognizer.WeightsLength, "NOMIKOS weights");
        using var source = File.OpenRead(path);
        if (source.Length != NomikosCalamariRecognizer.WeightsLength)
            throw new InvalidDataException("Unexpected length for the NOMIKOS ONNX weights.");
        var bytes = new byte[NomikosCalamariRecognizer.WeightsLength];
        source.ReadExactly(bytes);
        return bytes;
    }

    public static async Task<string> InstallAsync(string root, string? localFile = null, CancellationToken cancellation = default)
    {
        var destination = Path.Combine(Path.GetFullPath(root), NomikosCalamariRecognizer.PackageName);
        if (Directory.Exists(destination))
        {
            VerifyInstalled(destination);
            return destination;
        }

        // Only the complete directory becomes visible to the one-level catalog.
        var staging = Path.Combine(root, ".installing", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            using var client = new HttpClient();
            using var source = localFile is null
                ? await client.GetStreamAsync(DownloadUrl, cancellation)
                : File.OpenRead(localFile);
            var bytes = new byte[NomikosCalamariRecognizer.WeightsLength];
            await source.ReadExactlyAsync(bytes, cancellation);
            var extra = new byte[1];
            if (await source.ReadAsync(extra, cancellation) != 0)
                throw new InvalidDataException("Unexpected trailing bytes in the NOMIKOS ONNX weights.");
            NomikosCalamariRecognizer.VerifyWeights(bytes);
            await File.WriteAllBytesAsync(Path.Combine(staging, NomikosCalamariRecognizer.WeightsFile), bytes, cancellation);
            await File.WriteAllTextAsync(Path.Combine(staging, "NOTICE.txt"), $"""
                Nomikos
                Copyright 2026 Astha Gupta and Krrish Agarwalla

                {NomikosCalamariRecognizer.Attribution}
                Model {NomikosCalamariRecognizer.ModelId}
                Original weights: {DownloadUrl}
                SHA-256: {NomikosCalamariRecognizer.WeightsSha256}
                Upstream project and Apache-2.0 license: {ProjectUrl}/tree/{SourceRevision}
                The Hugging Face checkpoint release does not declare a separate license.
                LeviathanText provides the local .NET inference integration.
                """ + Environment.NewLine, cancellation);
            using var license = typeof(NomikosModelPackage).Assembly.GetManifestResourceStream("Nomikos.ProjectLicense")!;
            await using (var output = File.Create(Path.Combine(staging, "LICENSE")))
                await license.CopyToAsync(output, cancellation);
            try { Directory.Move(staging, destination); }
            catch (IOException) when (Directory.Exists(destination)) { VerifyInstalled(destination); }
            return destination;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }

    private static void VerifyInstalled(string directory)
    {
        if (!IsPresent(directory))
            throw new InvalidDataException($"An existing directory at {directory} is not the installed NOMIKOS package.");
        NomikosCalamariRecognizer.VerifyWeights(ReadWeights(directory));
        foreach (var name in new[] { "NOTICE.txt", "LICENSE" })
        {
            var path = Path.Combine(directory, name);
            ModelPackageLimits.EnsurePackageFile(path, ModelPackageLimits.MaxMetadataBytes, name);
            if (!File.Exists(path)) throw new InvalidDataException($"Installed NOMIKOS package is missing {name}.");
        }
    }
}
