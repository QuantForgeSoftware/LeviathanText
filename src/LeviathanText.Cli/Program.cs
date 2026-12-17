using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Core.Unicode;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Layout;
using LeviathanText.Infrastructure;
using LeviathanText.Recognition;
using LeviathanText.Training;
using SkiaSharp;
using System.Globalization;
using System.Security.AccessControl;

namespace LeviathanText.Cli;

/// <summary>
/// Local CLI (todo Phase 1: batch processing + CLI; no web server required).
/// Store location: --store argument, LEVIATHAN_STORE environment variable, or
/// ~/.leviathantext/store.db.
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (LeviathanException ex)
        {
            Console.Error.WriteLine($"error: {ex.Error}");
            return 2;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static (string Id, (string Grapheme, int Count)[] Unknown)[] DevelopmentVocabularyGaps(
        IReadOnlyList<LabeledLine> lines, IReadOnlySet<string> trainingLabels) =>
        lines.Select((line, index) =>
        {
            var unknown = Graphemes.Enumerate(line.Text).Select(g => g.Text)
                .Where(g => !trainingLabels.Contains(g)).GroupBy(g => g, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => (Grapheme: g.Key, Count: g.Count())).ToArray();
            return (Id: line.SourceId ?? $"dev[{index}]", Unknown: unknown);
        }).Where(line => line.Unknown.Length != 0).ToArray();

    private static int ImportLineText(string storePath, string[] args)
    {
        var layer = TextLayer.L1Diplomatic;
        var layerSupplied = false;
        for (var i = 4; i < args.Length; i++)
        {
            if (args[i].StartsWith("--layer=", StringComparison.Ordinal))
                throw new ArgumentException("Use --layer followed by a single defined text layer.");
            if (args[i] != "--layer") continue;
            if (layerSupplied) throw new ArgumentException("--layer may be supplied only once.");
            if (++i == args.Length || args[i].Contains(',')
                || !Enum.TryParse(args[i], ignoreCase: true, out layer) || !Enum.IsDefined(layer))
                throw new ArgumentException("--layer requires a single defined text layer.");
            layerSupplied = true;
        }

        using var store = new LocalStore(storePath);
        var project = new ProjectService(store).Load(EntityId.Parse(args[2], EntityKind.Collection));
        var authorIndex = Array.IndexOf(args, "--author");
        var author = authorIndex >= 0 && authorIndex + 1 < args.Length ? args[authorIndex + 1] : "csv-import";
        var result = LineTextImport.Import(project, File.ReadAllText(args[3]), layer, author,
            new TranscriptionService(store), store);
        foreach (var row in result.Rows.Where(row => !row.Applied).Take(10))
            Console.Error.WriteLine($"skipped {row.LineId}: {row.Reason}");
        Console.WriteLine($"applied {result.Applied} revision(s), skipped {result.Skipped} row(s), layer {layer}");
        return 0;
    }

    private static int InventoryMigration(string[] rest)
    {
        var outIndex = Array.IndexOf(rest, "--out");
        var limitIndex = Array.IndexOf(rest, "--limit");
        var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length
            ? int.Parse(rest[limitIndex + 1])
            : MigrationInventory.DefaultMaxFiles;
        var report = MigrationInventory.Scan(rest[2], limit,
            computeHashes: Array.IndexOf(rest, "--no-hash") < 0);
        var output = rest.Contains("--csv")
            ? MigrationInventory.ToCsv(report) : MigrationInventory.ToJson(report);
        if (outIndex >= 0 && outIndex + 1 < rest.Length) File.WriteAllText(rest[outIndex + 1], output);
        else Console.Write(output);
        Console.Error.WriteLine($"inventoried {report.FileCount} file(s), {report.TotalBytes} byte(s): " +
            string.Join(", ", report.Counts.Select(c => $"{c.Key}={c.Value}")));
        foreach (var note in report.Notes.Take(10)) Console.Error.WriteLine($"note: {note}");
        return 0;
    }

    private static int WriteBackup(LocalStore store, string storePath, string target)
    {
        var destination = Path.GetFullPath(target);
        if (Path.Exists(destination) || new DirectoryInfo(destination).LinkTarget is not null)
        {
            Console.Error.WriteLine("backup target already exists; choose a new directory");
            return 1;
        }

        var sourceImages = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(storePath))!, "images");
        var files = Directory.Exists(sourceImages) ? Directory.GetFiles(sourceImages) : [];
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (files.Any(file => !TryAddBackupImageName(Path.GetFileName(file), names)
            || new FileInfo(file).LinkTarget is not null))
        {
            Console.Error.WriteLine("image cache contains invalid, duplicate, or linked file names");
            return 1;
        }

        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(destination))!;
        var stage = Path.Combine(parent, $".lt-backup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stage);
        try
        {
            var database = Path.Combine(stage, "store.db");
            store.BackupTo(database);
            LocalStore.VerifyBackupDatabase(database);
            var entries = new List<object>();
            if (files.Length > 0)
            {
                var imageTarget = Path.Combine(stage, "images");
                Directory.CreateDirectory(imageTarget);
                foreach (var file in files)
                {
                    var name = Path.GetFileName(file);
                    var copy = Path.Combine(imageTarget, name);
                    File.Copy(file, copy);
                    entries.Add(new { name, sha256 = Sha256File(copy), size = new FileInfo(copy).Length });
                }
            }
            var manifest = new
            {
                createdAt = DateTimeOffset.UtcNow.ToString("O"),
                storeChecksum = Sha256File(database),
                images = entries,
            };
            File.WriteAllText(Path.Combine(stage, "backup-manifest.json"),
                System.Text.Json.JsonSerializer.Serialize(manifest, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            Directory.Move(stage, destination);
            Console.WriteLine($"backup written: {target} ({entries.Count} images)");
            return 0;
        }
        finally
        {
            RemoveBackupStage(stage);
        }
    }

    private static int RestoreBackup(string storePath, string[] rest)
    {
        var source = rest[1];
        string? destination = null;
        var force = false;
        for (var i = 2; i < rest.Length; i++)
        {
            if (rest[i] == "--into" && destination is null && i + 1 < rest.Length
                && !rest[i + 1].StartsWith("--", StringComparison.Ordinal))
                destination = rest[++i];
            else if (rest[i] == "--force" && !force)
                force = true;
            else
                throw new ArgumentException("Use restore <backup> [--into <store>] [--force].");
        }
        var targetDb = Path.GetFullPath(destination ?? storePath);

        var manifestPath = Path.Combine(source, "backup-manifest.json");
        if (!File.Exists(manifestPath)) { Console.Error.WriteLine("no backup-manifest.json in the backup"); return 1; }
        using var manifestDocument = System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifestPath));
        var manifest = manifestDocument.RootElement;
        var images = new List<(string Name, string? Digest)>();
        var imageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in manifest.GetProperty("images").EnumerateArray())
        {
            var name = property.GetProperty("name").GetString();
            if (!TryAddBackupImageName(name, imageNames))
            {
                Console.Error.WriteLine("backup manifest contains an invalid or duplicate image name");
                return 1;
            }
            images.Add((name!, property.GetProperty("sha256").GetString()));
        }
        var sourceImages = Path.Combine(source, "images");
        if (images.Count > 0 && new DirectoryInfo(sourceImages).LinkTarget is not null)
            throw new IOException("Backup image directory is a symbolic link.");

        var targetDirectory = Path.GetDirectoryName(targetDb)!;
        var imagesTarget = Path.Combine(targetDirectory, "images");
        var sourceRoot = ResolveRestoreDirectory(Path.GetFullPath(source));
        if (IsInsideBackup(sourceRoot, ResolveRestoreDirectory(targetDirectory))
            || (images.Count > 0 && IsInsideBackup(sourceRoot, ResolveRestoreDirectory(imagesTarget))))
        {
            Console.Error.WriteLine("restore target is inside the backup; choose a separate destination");
            return 1;
        }
        if (IsObstructedFile(targetDb) || new[] { "-wal", "-shm", "-journal" }.Any(suffix => Path.Exists(targetDb + suffix))
            || (images.Count > 0 && (File.Exists(imagesTarget) || new DirectoryInfo(imagesTarget).LinkTarget is not null
                || images.Any(image => IsObstructedFile(Path.Combine(imagesTarget, image.Name))))))
        {
            Console.Error.WriteLine("restore target is obstructed, linked, or has SQLite sidecar files");
            return 1;
        }
        if (File.Exists(targetDb) && !force)
        {
            Console.Error.WriteLine($"target store exists ({targetDb}); pass --force to overwrite");
            return 1;
        }

        var stage = Path.Combine(targetDirectory, $".lt-restore-{Guid.NewGuid():N}");
        var incoming = Path.Combine(stage, "incoming");
        var prior = Path.Combine(stage, "prior");
        Directory.CreateDirectory(incoming);
        var keepStage = false;
        try
        {
            var database = Path.Combine(stage, "store.db");
            CopyVerifiedBackupFile(Path.Combine(source, "store.db"), database,
                manifest.GetProperty("storeChecksum").GetString());
            LocalStore.VerifyBackupDatabase(database);

            var changes = new List<(string Incoming, string Target, string? Prior)>();
            if (images.Count > 0)
            {
                Directory.CreateDirectory(prior);
                foreach (var image in images)
                {
                    var imageSource = Path.Combine(sourceImages, image.Name);
                    var imageIncoming = Path.Combine(incoming, image.Name);
                    var imageTarget = Path.Combine(imagesTarget, image.Name);
                    CopyVerifiedBackupFile(imageSource, imageIncoming, image.Digest);
                    var imagePrior = File.Exists(imageTarget) ? Path.Combine(prior, image.Name) : null;
                    if (imagePrior is not null) File.Copy(imageTarget, imagePrior);
                    changes.Add((imageIncoming, imageTarget, imagePrior));
                }
                Directory.CreateDirectory(imagesTarget);
            }

            var applied = 0;
            try
            {
                foreach (var change in changes)
                {
                    File.Move(change.Incoming, change.Target, overwrite: change.Prior is not null);
                    applied++;
                }
                File.Move(database, targetDb, overwrite: force);
            }
            catch (Exception publishError) when (publishError is IOException or UnauthorizedAccessException)
            {
                try
                {
                    for (var i = applied - 1; i >= 0; i--)
                    {
                        var change = changes[i];
                        if (change.Prior is { } previous) File.Move(previous, change.Target, overwrite: true);
                        else File.Delete(change.Target);
                    }
                }
                catch (Exception rollbackError) when (rollbackError is IOException or UnauthorizedAccessException)
                {
                    keepStage = true;
                    throw new IOException($"Restore rollback failed; recovery files remain in {stage}.",
                        new AggregateException(publishError, rollbackError));
                }
                throw;
            }
            Console.WriteLine($"restored: {source} -> {targetDb}");
            return 0;
        }
        finally
        {
            if (!keepStage) RemoveBackupStage(stage);
        }
    }

    private static bool IsInsideBackup(string root, string path)
    {
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        root = Path.TrimEndingDirectorySeparator(root);
        path = Path.TrimEndingDirectorySeparator(path);
        return path.Equals(root, comparison)
            || path.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, comparison);
    }

    private static string ResolveRestoreDirectory(string path, int linkDepth = 0)
    {
        if (linkDepth > 40) throw new IOException("Too many directory links in restore paths.");
        var directory = new DirectoryInfo(path);
        if (directory.Parent is not { } parent) return directory.FullName;

        var canonicalParent = ResolveRestoreDirectory(parent.FullName, linkDepth);
        var entry = new DirectoryInfo(Path.Combine(canonicalParent, directory.Name));
        if (entry.LinkTarget is null) return entry.FullName;
        var linked = entry.ResolveLinkTarget(returnFinalTarget: false)
            ?? throw new IOException("Cannot resolve restore directory link.");
        return ResolveRestoreDirectory(linked.FullName, linkDepth + 1);
    }

    private static bool IsObstructedFile(string path) =>
        Directory.Exists(path) || new FileInfo(path).LinkTarget is not null;

    private static void CopyVerifiedBackupFile(string source, string target, string? digest)
    {
        if (new FileInfo(source).LinkTarget is not null)
            throw new IOException($"Backup file is a symbolic link: {Path.GetFileName(source)}.");
        File.Copy(source, target);
        if (!string.Equals(Sha256File(target), digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Backup checksum mismatch: {Path.GetFileName(source)}.");
    }

    private static void RemoveBackupStage(string stage)
    {
        try { if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"temporary backup files remain at {stage}: {ex.Message}");
        }
    }

    private static bool TryAddBackupImageName(string? name, HashSet<string> names) =>
        !string.IsNullOrWhiteSpace(name) && !name.EndsWith('.') && !name.EndsWith(' ')
        && name.IndexOfAny(['/', '\\', ':', '\0']) < 0 && names.Add(name);

    private static int Run(string[] args)
    {
        var (storePath, rest) = ExtractStore(args);
        bool workspaceArchive = NeonBatchPreviewCommand.WorkspaceArchiveRequested(rest.Skip(2));
        if (workspaceArchive && rest is not ["recognize", "surface", _, _, ..])
            throw new ArgumentException("Use --neon-archive with recognize surface.");
        if (rest is ["models", "configure-neon", ..])
            return NeonOcrOptions.Configure(rest[2..]);
        if (rest is ["models", "install-nomikos", ..])
            return InstallNomikosCommand.Run(rest[2..]);
        if (rest is ["new-testament", ..])
            return NewTestamentCommand.Run(rest[1..]);
        if (rest.Skip(4).Contains(NewTestamentCommand.OcrOption) && rest is not ["image", ("ocr" or "segment-ocr"), _, _, ..])
            throw new ArgumentException($"Use {NewTestamentCommand.OcrOption} with image ocr and --format json.");

        // Standalone visual benchmarks never open or mutate the transcription store.
        if (rest.Length > 0 && rest[0] == "benchmark")
        {
            // Only inference needs a graceful stop to close every planned result row.
            // Offline validation/scoring retain normal console interruption; installing
            // a handler for their synchronous work would swallow Ctrl-C.
            if (rest.Length < 2 || rest[1] != "vlm")
                return VlmBenchmarkCommand.RunAsync(rest[1..]).GetAwaiter().GetResult();
            using var cancellation = new CancellationTokenSource();
            ConsoleCancelEventHandler cancel = (_, signal) =>
            {
                signal.Cancel = true;
                cancellation.Cancel();
            };
            Console.CancelKeyPress += cancel;
            try
            {
                return VlmBenchmarkCommand.RunAsync(rest[1..], cancellationToken: cancellation.Token)
                    .GetAwaiter().GetResult();
            }
            finally { Console.CancelKeyPress -= cancel; }
        }
        if (rest.Length >= 2 && rest[0] == "restore")
            return RestoreBackup(storePath, rest);

        if (rest.Length >= 3 && rest[0] == "migrate" && rest[1] == "inventory")
            return InventoryMigration(rest);

        if (rest is ["migrate", "rebind-images", ..])
        {
            const string usage = "Usage: migrate rebind-images <projectId> <old-root> <new-root> [--dry-run] [--relative-base <absolute-path>]";
            if (rest.Length < 5) throw new ArgumentException(usage);
            var dryRun = false;
            string? relativeBase = null;
            for (var i = 5; i < rest.Length; i++)
            {
                if (rest[i] == "--dry-run" && !dryRun)
                    dryRun = true;
                else if (rest[i] == "--relative-base" && relativeBase is null && i + 1 < rest.Length
                         && Path.IsPathFullyQualified(rest[i + 1]))
                    relativeBase = rest[++i];
                else
                    throw new ArgumentException(usage);
            }
            var projectId = EntityId.Parse(rest[2]);
            if (!File.Exists(storePath))
                throw new FileNotFoundException("Capture relocation requires an existing project store.", storePath);
            using var relocationStore = LocalStore.OpenExisting(storePath, readOnly: dryRun);
            var report = new CaptureRelocation(relocationStore).Rebind(projectId, rest[3], rest[4], dryRun, relativeBase);
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(report,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        if (rest is ["layout", "compare", ..])
            return LayoutCompareCommand.Run(rest[2..]);

        if (rest is ["layout", "review-fused-lines", ..])
        {
            const string usage = "Use layout review-fused-lines <projectId> <surfaceId> [--max-pixels N].";
            if (rest.Length is not (4 or 6) ||
                (rest.Length == 6 && (rest[4] != "--max-pixels" || !long.TryParse(rest[5], out _))))
                throw new ArgumentException(usage);
            long maxPixels = rest.Length == 6 ? long.Parse(rest[5]) : 12_000_000;
            using var reviewStore = LocalStore.OpenExisting(storePath, readOnly: true);
            var reviewProject = new ProjectService(reviewStore).Load(EntityId.Parse(rest[2], EntityKind.Collection));
            var reviewSurface = EntityId.Parse(rest[3], EntityKind.Surface);
            var review = FusedLineReview.Find(reviewProject, reviewSurface, maxPixels);
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                review.Select(item => new { lineId = item.LineId.ToString(), item.Position }),
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { WriteIndented = true }));
            return 0;
        }

        if (rest is ["import", "line-text", _, _, ..])
            return ImportLineText(storePath, rest);

        if (rest is ["image", "edition-draft", ..])
            return EditionDraftCommand.Run(rest[2..]);

        if (rest is ["image", "recover-layout", ..])
            return RecoverImageLayoutCommand.Run(rest[2..]);

        if (rest is ["image", "neon-preview", ..])
            return NeonBatchPreviewCommand.Run(rest[2..]);

        if (rest is ["image", "neon-replay", ..])
            return NeonBatchPreviewCommand.Run(rest[2..], replay: true);

        if (rest is ["image", "body-slope-manifest", ..])
            return LocalSlopeManifest.WriteFromRecoveredBody(rest[2..]);

        if (rest is ["image", "supplied-baseline-manifest", ..])
            return SuppliedBaselineManifest.WriteFromPage(rest[2..]);

        if (rest is ["image", "recover-paper-body", ..])
            return DenseBodyRecovery.Write(rest[2..], paper: true);
        if (rest is ["image", "recover-isolated-body", ..])
            return DenseBodyRecovery.Write(rest[2..], isolate: true);
        if (rest is ["image", "recover-dense-body", ..])
            return DenseBodyRecovery.Write(rest[2..]);

        if (rest is ["image", "recover-sloped-body", ..])
            return LocalSlopeManifest.WriteFromSlopedBody(rest[2..]);

        if (rest is ["validate", "reviewed-dataset", var datasetFile])
        {
            var dataset = ReviewedDatasetLoader.Load(datasetFile, LinePreprocessingProfile.P01Otsu(CrnnModel.InputHeight));
            var vocabulary = dataset.Lines.Train.SelectMany(line => Graphemes.Enumerate(line.Text).Select(g => g.Text))
                .ToHashSet(StringComparer.Ordinal);
            var absent = DevelopmentVocabularyGaps(dataset.Lines.Dev, vocabulary);
            Console.WriteLine(LeviathanText.Contracts.Serialization.ContractJson.ToJson(new
            {
                dataset.Manifest.Format, dataset.ManifestSha256,
                sourcePages = dataset.Manifest.Pages.Count,
                trainingLines = dataset.Lines.Train.Count,
                developmentLines = dataset.Lines.Dev.Count,
                lockedLinesLoaded = 0,
                developmentLinesWithOutOfVocabularyGraphemes = absent.Length,
                developmentOutOfVocabularyOccurrences = absent.Sum(row => row.Unknown.Sum(item => item.Count)),
            }));
            return 0;
        }

        if (rest.Contains(SuppliedBaselineManifest.Option) || rest.Contains(SuppliedBaselineManifest.RetryOption))
        {
            if (rest is not ["image", "ocr", _, _, ..])
                throw new ArgumentException($"Use {SuppliedBaselineManifest.Option} with image ocr and PAGE XML.");
            return ImageOcr(rest);
        }

        using var store = new LocalStore(storePath);
        var projects = new ProjectService(store);
        var interchange = new InterchangeService(projects);

        if (rest.Length == 0) return Help();

        switch (rest[0])
        {
            case "help": return Help();

            case "image" when rest.Length >= 4 && rest[1] == "binarize":
                return ImageBinarize(rest[2], rest[3]);

            case "image" when rest.Length >= 4 && rest[1] == "segment":
                return ImageSegment(rest);

            case "image" when rest.Length >= 4 && rest[1] == "ocr":
                return ImageOcr(rest);

            case "image" when rest.Length >= 4 && rest[1] == "segment-ocr":
            {
                var forwarded = new List<string>(rest);
                if (!forwarded.Contains("--mode"))
                {
                    forwarded.Add("--mode");
                    forwarded.Add("segment");
                }
                return ImageOcr([.. forwarded]);
            }

            case "image" when rest.Length >= 4 && rest[1] == "dewarp":
                return ImageDewarp(rest);

            case "backup" when rest.Length >= 2:
                return WriteBackup(store, storePath, rest[1]);

            case "migrate" when rest.Length >= 4 && rest[1] == "import":
            {
                var limitIndex = Array.IndexOf(rest, "--limit");
                var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length
                    ? int.Parse(rest[limitIndex + 1])
                    : 0;
                var (projectId, rows) = MigrationImport.Import(projects, interchange, rest[2], rest[3], limit);
                var csv = MigrationImport.ToCsv(rows);
                var outIndex = Array.IndexOf(rest, "--out");
                if (outIndex >= 0 && outIndex + 1 < rest.Length)
                {
                    File.WriteAllText(rest[outIndex + 1], csv);
                    Console.Error.WriteLine($"ledger written: {rest[outIndex + 1]}");
                }
                foreach (var row in rows.Where(r => r.Status is "skipped" or "failed").Take(20))
                    Console.Error.WriteLine($"{row.Status}: {row.Source}: {row.Note}");
                if (rest.Contains("--audit"))
                {
                    var project = projects.Load(projectId);
                    var issues = ProjectIntegrity.Audit(project);
                    var overlaps = CorpusOverlap.Audit(project);
                    var auditDirectory = outIndex >= 0 && outIndex + 1 < rest.Length
                        ? Path.GetDirectoryName(Path.GetFullPath(rest[outIndex + 1]))!
                        : Directory.GetCurrentDirectory();
                    Directory.CreateDirectory(auditDirectory);
                    File.WriteAllText(Path.Combine(auditDirectory, "integrity.json"),
                        ProjectIntegrity.ToJson(issues));
                    File.WriteAllText(Path.Combine(auditDirectory, "overlap.json"),
                        CorpusOverlap.ToJson(overlaps));
                    Console.Error.WriteLine($"audit: {issues.Count} integrity issue(s), {overlaps.Count} overlap(s)");
                }
                Console.WriteLine($"project {projectId}; {MigrationImport.Summary(rows)}");
                return rows.Any(r => r.Status == "failed") ? 1 : 0;
            }

            case "project" when rest.Length >= 3 && rest[1] == "audit":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var issues = ProjectIntegrity.Audit(project);
                if (rest.Contains("--csv")) Console.Write(ProjectIntegrity.ToCsv(issues));
                else if (rest.Contains("--json")) Console.WriteLine(ProjectIntegrity.ToJson(issues));
                else
                {
                    foreach (var issue in issues)
                        Console.WriteLine($"{issue.Code}\t{issue.Scope}\t{issue.Message}");
                    Console.WriteLine($"{issues.Count} integrity issue(s)");
                }
                return issues.Count == 0 ? 0 : 1;
            }

            case "project" when rest.Length >= 2 && rest[1] == "new":
            {
                var name = rest.Length >= 3 ? rest[2] : throw new ArgumentException("Usage: project new <name>");
                var project = projects.Create(name);
                Console.WriteLine(project.Id);
                return 0;
            }

            case "project" when rest.Length >= 2 && rest[1] == "list":
            {
                foreach (var (id, name) in projects.List())
                    Console.WriteLine($"{id}\t{name}");
                return 0;
            }

            case "import" when rest.Length >= 4 && rest[1] == "iiif":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                bool manuscriptPages = rest.Skip(4).Contains("--pages");
                var (imported, manifest, warnings) = interchange.ImportIiif(project, rest[3], manuscriptPages);
                if (manuscriptPages)
                    Console.WriteLine($"imported object {imported.Id}, pages {imported.Surfaces.Count}, " +
                                      $"captures {imported.Surfaces.Sum(surface => surface.Captures.Count)}");
                else
                    Console.WriteLine($"imported object {imported.Id}, surface {imported.Surfaces[0].Id}, " +
                                      $"captures {imported.Surfaces[0].Captures.Count}");
                if (manifest.ManifestLabel is not null) Console.WriteLine($"manifest: {manifest.ManifestLabel}");
                if (manifest.RightsStatement is not null) Console.WriteLine($"attribution: {manifest.RightsStatement}");
                if (manifest.RightsUri is not null) Console.WriteLine($"declared rights: {manifest.RightsUri}");
                foreach (var warning in warnings) Console.WriteLine($"note: {warning}");
                return 0;
            }

            case "import" when rest.Length >= 4 && rest[1] == "dir":
            {
                // Collection-scale import: every PAGE XML in a directory, through the
                // bounded-queue pipeline (memory stays bounded; failures are reported
                // per file and do not stop the run).
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var directory = rest[3];
                var files = Directory.GetFiles(directory, "*.xml").OrderBy(f => f, StringComparer.Ordinal).ToList();
                if (files.Count == 0) { Console.Error.WriteLine("no PAGE XML files found"); return 1; }

                var current = project;
                var results = StreamingPipeline.RunAsync(
                    files.Select(file => (new EntityId(EntityKind.Line, ExternalIds.Sanitize(Path.GetFileNameWithoutExtension(file))), (Func<CancellationToken, Task>)(_ =>
                    {
                        var (imported, _) = interchange.ImportPage(current, file);
                        current = projects.Load(current.Id);
                        return Task.CompletedTask;
                    }))),
                    maxDegreeOfParallelism: 1).GetAwaiter().GetResult();

                var ok = results.Count(r => r.Succeeded);
                Console.WriteLine($"imported {ok}/{files.Count} PAGE files");
                foreach (var failure in results.Where(r => !r.Succeeded).Take(5))
                    Console.Error.WriteLine($"failed: {failure.ItemId}: {failure.Error}");
                return ok == files.Count ? 0 : 1;
            }

            case "import" when rest.Length >= 4 && rest[1] == "pdf":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                string? Flag(string name) =>
                    Array.IndexOf(rest, name) is var index && index >= 0 && index + 1 < rest.Length ? rest[index + 1] : null;
                var kind = Flag("--kind") ?? "page";
                var dpi = Flag("--dpi") is { } d ? int.Parse(d) : PdfRenderer.DefaultDpi;
                var maxPages = Flag("--max-pages") is { } m ? int.Parse(m) : PdfRenderer.MaxPages;
                var extractText = Array.IndexOf(rest, "--text") >= 0;
                var outputDirectory = Flag("--out") ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".leviathantext", "pdf", project.Id.Suffix,
                    $"{Path.GetFileNameWithoutExtension(rest[3])}-{Guid.NewGuid().ToString("N")[..8]}");

                var (imported, pages, warnings) = interchange.ImportPdf(project, rest[3], outputDirectory, kind, dpi, maxPages, extractText);
                Console.WriteLine($"imported object {imported.Id}, surfaces {imported.Surfaces.Count}, " +
                                  $"lines {imported.Surfaces.Sum(s => s.Lines.Count)}, page images in {outputDirectory}");
                foreach (var page in pages.Take(3))
                    Console.WriteLine($"  page {page.PageNumber}: {page.WidthPx}x{page.HeightPx} {page.ImagePath}");
                if (pages.Count > 3) Console.WriteLine($"  … {pages.Count - 3} more page(s)");
                foreach (var warning in warnings) Console.WriteLine($"note: {warning}");
                return 0;
            }

            case "import" when rest.Length >= 4 && rest[1] == "image":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var kind = rest.Length >= 6 && rest[4] == "--kind" ? rest[5] : "page";
                var imported = interchange.ImportImage(project, rest[3], kind);
                Console.WriteLine($"imported object {imported.Id}, surface {imported.Surfaces[0].Id} (no layout; draw or detect lines)");
                return 0;
            }

            case "import" when rest.Length >= 5 && rest[1] == "epidoc-dir":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var limitIndex = Array.IndexOf(rest, "--limit");
                var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length ? int.Parse(rest[limitIndex + 1]) : 0;
                var (imported, skipped, missing, notes) = interchange.ImportEpiDocDirectory(project, rest[3], rest[4], limit: limit);
                foreach (var note in notes) Console.Error.WriteLine($"skipped: {note}");
                if (missing.Count > 0) Console.Error.WriteLine($"missing images (first {missing.Count}): {string.Join(", ", missing)}");
                Console.WriteLine($"imported {imported} EpiDoc record(s); skipped {skipped} (missing image or parse error)");
                return imported > 0 ? 0 : 1;
            }

            case "import" when rest.Length >= 4 && rest[1] == "annotations":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var result = AnnotationCsvImport.Import(project, File.ReadAllText(rest[3]),
                    new TranscriptionService(store), store);
                foreach (var row in result.Rows.Where(r => !r.Applied).Take(10))
                    Console.Error.WriteLine($"skipped {row.LineId} ({row.Kind}): {row.Reason}");
                Console.WriteLine($"applied {result.Applied} annotation(s), skipped {result.Skipped} row(s)");
                return 0;
            }

            case "import" when rest.Length >= 5 && rest[1] == "tei":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var kind = rest.Length >= 7 && rest[5] == "--kind" ? rest[6] : "page";
                var pageIndex = Array.IndexOf(rest, "--page");
                var page = pageIndex >= 0 && pageIndex + 1 < rest.Length ? rest[pageIndex + 1] : null;
                if (Array.IndexOf(rest, "--skip-duplicates") >= 0)
                {
                    var source = File.ReadAllText(rest[3]);
                    var duplicate = interchange.FindTeiDuplicate(project, source, page);
                    if (duplicate is not null)
                    {
                        Console.WriteLine($"skipped duplicate source: object {duplicate.Id}, " +
                                          $"surface {duplicate.Surfaces[0].Id}");
                        return 0;
                    }
                }
                var (imported, notes, imageUrl) = interchange.ImportTei(project, rest[3], rest[4], kind, page);
                foreach (var note in notes)
                    Console.Error.WriteLine($"{note.Severity}: {note.Element}: {note.Description}");
                Console.WriteLine($"imported {imported.Surfaces[0].Lines.Count} TEI line(s) with " +
                                  $"{imported.Surfaces[0].Revisions.Count(r => r.Layer == TextLayer.L2Editorial)} L2 reading(s); " +
                                  $"surface {imported.Surfaces[0].Id}; source attachment: {imported.Attachments.Count}; " +
                                  $"image URL: {imageUrl ?? "none"}");
                return 0;
            }

            case "import" when rest.Length >= 5 && rest[1] == "epidoc":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var kind = rest.Length >= 7 && rest[5] == "--kind" ? rest[6] : "inscription-face";
                var (imported, notes, imageUrl) = interchange.ImportEpiDoc(project, rest[3], rest[4], kind);
                foreach (var note in notes)
                    Console.Error.WriteLine($"{note.Severity}: {note.Element}: {note.Description}");
                Console.WriteLine($"imported {imported.Surfaces[0].Lines.Count} reference line(s) as L2; " +
                                  $"surface {imported.Surfaces[0].Id}; draw geometry in the editor (image URL: {imageUrl ?? "none"})");
                return 0;
            }

            case "import" when rest.Length >= 5 && rest[1] is "alto" or "hocr" or "abbyy":
            {
                // Legacy OCR migration: bounded ALTO/hOCR subset + the page image.
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var kind = rest.Length >= 7 && rest[5] == "--kind" ? rest[6] : "page";
                var (imported, unsupported) = interchange.ImportLegacyLayout(project, rest[3], rest[4], rest[1], kind);
                foreach (var issue in unsupported)
                    Console.Error.WriteLine($"unsupported: {issue.Element}: {issue.Description}");
                Console.WriteLine($"imported object {imported.Id}, surface {imported.Surfaces[0].Id}");
                return 0;
            }

            case "import" when rest.Length >= 4 && rest[1] == "page":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var kind = rest.Length >= 6 && rest[4] == "--kind" ? rest[5] : "page";
                var (imported, unsupported) = interchange.ImportPage(project, rest[3], kind);
                Console.WriteLine($"imported object {imported.Id}, surface {imported.Surfaces[0].Id}, lines {imported.Surfaces[0].Lines.Count}");
                foreach (var issue in unsupported)
                    Console.WriteLine($"unsupported: {issue.Element}: {issue.Description}");
                return 0;
            }

            case "export" when rest.Length >= 3 && rest[1] == "training":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var document = TrainingDataExport.Export(project);
                Console.WriteLine(TrainingDataExport.ToJson(document));
                Console.Error.WriteLine($"clean={document.CleanLines} uncertain={document.UncertainLines} excluded={document.ExcludedLines}");
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "diplomatic":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var (text, report) = interchange.ExportDiplomatic(project, EntityId.Parse(rest[3], EntityKind.Surface));
                Console.WriteLine(text);
                Console.Error.WriteLine(report);
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "page":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var surfaceId = EntityId.Parse(rest[3], EntityKind.Surface);
                var xml = rest[4..] switch
                {
                    [] => interchange.ExportPage(project, surfaceId),
                    ["--standard-layout", var filename] => interchange.ExportStandardPageLayout(project, surfaceId, filename),
                    ["--escriptorium", var filename, "--raw-model", var model] =>
                        interchange.ExportPageForEScriptorium(project, surfaceId, filename, model),
                    _ => throw new ArgumentException("Use export page <projectId> <surfaceId> [--standard-layout <filename> | --escriptorium <filename> --raw-model <identity>]."),
                };
                Console.WriteLine(xml);
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "annotations":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                File.WriteAllText(rest[3], AnnotationCsv.Export(project));
                Console.WriteLine($"wrote {rest[3]} (annotation CSV; native project remains authoritative)");
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "lines":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                File.WriteAllText(rest[3], LineCsv.Export(project));
                Console.WriteLine($"wrote {rest[3]} (CSV; native project remains authoritative)");
                return 0;
            }

            case "export" when rest.Length >= 3 && rest[1] == "bundle":
            {
                if (rest.Length < 4) { Console.Error.WriteLine("usage: export bundle <projectId> <out.zip>"); return 1; }
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var result = ProjectBundle.Export(project, rest[3], rest.Contains("--images"));
                Console.WriteLine($"bundle: {result.Path} ({result.FileCount} files, {result.SizeBytes} bytes)");
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "alto":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                Console.WriteLine(interchange.ExportAlto(project, EntityId.Parse(rest[3], EntityKind.Surface)));
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "abbyy":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                Console.WriteLine(interchange.ExportAbbyy(project, EntityId.Parse(rest[3], EntityKind.Surface)));
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "hocr":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                Console.WriteLine(interchange.ExportHocr(project, EntityId.Parse(rest[3], EntityKind.Surface)));
                return 0;
            }

            case "export" when rest.Length >= 3 && rest[1] == "word-boundaries":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var csv = WordBoundaryCsv.Export(project);
                var outIndex = Array.IndexOf(rest, "--out");
                if (outIndex >= 0 && outIndex + 1 < rest.Length) File.WriteAllText(rest[outIndex + 1], csv);
                else Console.Write(csv);
                return 0;
            }

            case "export" when rest.Length >= 3 && rest[1] == "crosswalk":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var csv = rest.Contains("--lines")
                    ? ProvenanceCrosswalk.ToLineCsv(ProvenanceCrosswalk.BuildLines(project))
                    : rest.Contains("--fragments")
                        ? ProvenanceCrosswalk.ToFragmentCsv(ProvenanceCrosswalk.BuildFragments(project))
                        : ProvenanceCrosswalk.ToCsv(ProvenanceCrosswalk.Build(project));
                var outIndex = Array.IndexOf(rest, "--out");
                if (outIndex >= 0 && outIndex + 1 < rest.Length)
                {
                    File.WriteAllText(rest[outIndex + 1], csv);
                    Console.WriteLine($"crosswalk written: {rest[outIndex + 1]}");
                }
                else Console.WriteLine(csv);
                return 0;
            }

            case "export" when rest.Length >= 5 && rest[1] == "searchable-pdf" && rest.Contains("--all"):
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var (pdf, report) = interchange.ExportSearchablePdfProject(project,
                    $"LeviathanText {project.Name}");
                File.WriteAllBytes(rest[3], pdf);
                if (!report.IsLossless) Console.Error.WriteLine(report);
                Console.WriteLine($"searchable project PDF written: {rest[3]} ({pdf.Length} bytes)");
                return 0;
            }

            case "export" when rest.Length >= 5 && rest[1] == "searchable-pdf":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var surfaceId = EntityId.Parse(rest[3], EntityKind.Surface);
                var (pdf, report) = interchange.ExportSearchablePdf(project, surfaceId);
                File.WriteAllBytes(rest[4], pdf);
                if (!report.IsLossless) Console.Error.WriteLine(report);
                Console.WriteLine($"searchable PDF written: {rest[4]} ({pdf.Length} bytes)");
                return 0;
            }

            case "export" when rest.Length >= 3 && rest[1] == "edition-html"
                && (rest.Length == 3 || rest[3] == "--out" || rest.Contains("--all")):
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var result = EditionHtml.ExportProject(project, project.Name);
                var outIndex = Array.IndexOf(rest, "--out");
                if (outIndex >= 0 && outIndex + 1 < rest.Length) File.WriteAllText(rest[outIndex + 1], result.Html);
                else Console.Write(result.Html);
                if (!result.Report.IsLossless) Console.Error.WriteLine(result.Report);
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "edition-html":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var surfaceId = EntityId.Parse(rest[3], EntityKind.Surface);
                var result = EditionHtml.Export(project, surfaceId,
                    $"{project.Name} — {surfaceId}");
                var outIndex = Array.IndexOf(rest, "--out");
                if (outIndex >= 0 && outIndex + 1 < rest.Length) File.WriteAllText(rest[outIndex + 1], result.Html);
                else Console.Write(result.Html);
                if (!result.Report.IsLossless) Console.Error.WriteLine(result.Report);
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "tei":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var surfaceId = EntityId.Parse(rest[3], EntityKind.Surface);
                var exported = interchange.ExportTeiWithReport(project, surfaceId, $"LeviathanText export {surfaceId}");
                Console.WriteLine(exported.Xml);
                if (!exported.Report.IsLossless) Console.Error.WriteLine(exported.Report);
                return 0;
            }

            case "search" when rest.Length >= 3:
            {
                var project = projects.Load(EntityId.Parse(rest[1], EntityKind.Collection));
                var mode = rest.Contains("--base") ? "base" : "literal";
                var result = SearchService.Search(project, rest[2], mode);
                foreach (var hit in result.Hits)
                    Console.WriteLine($"{hit.SurfaceId}\t{hit.LineId}\t{hit.Layer}\t{hit.Match.Start}..{hit.Match.End}\t{hit.Snippet}");
                Console.Error.WriteLine($"{result.TotalHits} hit(s){(result.Truncated ? " (truncated)" : "")} mode={result.Mode}");
                return 0;
            }

            case "audit" when rest.Length >= 2 && rest[1] == "list":
            {
                var limitIndex = Array.IndexOf(rest, "--limit");
                var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length ? int.Parse(rest[limitIndex + 1]) : 50;
                foreach (var entry in store.LoadAuthAudit(limit))
                    Console.WriteLine($"{entry.At:O}\t{entry.Action}\t{entry.UserName ?? "-"}\t{entry.Role?.ToString() ?? "-"}\t{entry.Method} {entry.Path}\t{entry.Status}");
                return 0;
            }

            case "evaluate" when rest.Length >= 4 && rest[1] == "lines":
            {
                string? Flag(string name) =>
                    Array.IndexOf(rest, name) is var index && index >= 0 && index + 1 < rest.Length ? rest[index + 1] : null;
                var datasetDirectory = rest[2];
                var packageDirectory = Flag("--package")
                    ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = "--package", Message = "A verified model package is required." });
                var split = Flag("--split") ?? "dev";
                if (split is not ("dev" or "train"))
                    throw new LeviathanException(new LeviathanError { Code = ErrorCode.StageContractViolation, Scope = "--split", Message = "Routine evaluation supports dev or train; locked test labels are not used here." });
                var imageExtension = Flag("--image-ext") ?? ".jpg";
                var csvPath = Flag("--out") ?? "evaluation.csv";
                var jsonPath = Flag("--json") ?? Path.ChangeExtension(csvPath, ".json");
                var reportPath = Flag("--report") ?? Path.ChangeExtension(csvPath, ".md");
                var acceptancePath = Flag("--acceptance");
                LineEvaluationReport.AcceptanceCriteria? criteria = null;
                if (acceptancePath is not null)
                {
                    if (!File.Exists(acceptancePath))
                        throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = acceptancePath, Message = "Acceptance criteria file is not readable." });
                    criteria = LeviathanText.Contracts.Serialization.ContractJson
                        .FromJson<LineEvaluationReport.AcceptanceCriteria>(File.ReadAllText(acceptancePath));
                }

                using var tensorScope = TorchSharp.torch.NewDisposeScope();
                using var loaded = LoadOcrPackage(packageDirectory);
                var snapshot = P01LineDataset.LoadPartitions(datasetDirectory, DatasetPartitionAccess.TrainDev, imageExtension,
                    targetHeight: loaded.PreprocessingProfile.Height, preprocessingProfile: loaded.DatasetPreprocessingProfile);
                var lines = split == "dev" ? snapshot.Dev : snapshot.Train;
                if (lines.Count == 0)
                    throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = split, Message = $"No labeled {split} lines were found in the dataset." });

                var recognizer = loaded.Recognizer;
                var results = recognizer.Recognize(lines.Select(l => l.Image).ToList());
                if (results.Count != lines.Count)
                    throw new LeviathanException(new LeviathanError { Code = ErrorCode.StageContractViolation, Scope = "evaluation", Message = "Recognizer result count does not match the evaluated line count." });

                var pairs = lines.Select((line, index) => (line.Text, (string?)results[index].Text));
                var comparisonProfile = rest.Contains("--case-sensitive")
                    ? LeviathanText.Evaluation.TextComparisonProfile.StrictNfc
                    : LeviathanText.Evaluation.TextComparisonProfile.CaseInsensitiveNfc;
                var (rows, summary) = LineEvaluationReport.Build(pairs, comparisonProfile);
                var packageName = loaded.DeclaredName ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(packageDirectory));
                var digestInput = string.Join("\n", snapshot.WitnessSplitMap.OrderBy(p => p.Key, StringComparer.Ordinal)
                    .Select(p => $"{p.Key}={p.Value}"));
                var splitDigest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(digestInput)));

                var acceptance = criteria is null ? null : LineEvaluationReport.Check(summary, criteria);
                var reportContext = new Dictionary<string, string>
                {
                    ["package"] = Path.GetFullPath(packageDirectory),
                    ["model"] = packageName,
                    ["dataset"] = Path.GetFullPath(datasetDirectory),
                    ["split"] = split,
                    ["splitDigest"] = splitDigest,
                    ["comparisonProfile"] = comparisonProfile.ToString(),
                    ["comparisonRecipe"] = LeviathanText.Evaluation.TextComparison.Recipe(comparisonProfile),
                };
                if (acceptancePath is not null) reportContext["acceptanceCriteria"] = Path.GetFullPath(acceptancePath);
                File.WriteAllText(csvPath, LineEvaluationReport.ToCsv(rows));
                File.WriteAllText(jsonPath, LineEvaluationReport.ToJson(summary, reportContext, acceptance));
                File.WriteAllText(reportPath, LineEvaluationReport.ToMarkdown(rows, summary, reportContext, acceptance));

                var markErrorRate = summary.ReferenceScalars == 0 ? 0 : (double)summary.MarkErrors / summary.ReferenceScalars;
                var runId = $"run-{Guid.NewGuid().ToString("N")[..12]}";
                store.SaveRun(new RunRecord
                {
                    Id = runId,
                    Kind = "evaluation",
                    Name = $"{packageName}:{split}",
                    CreatedAt = DateTimeOffset.UtcNow,
                    CreatedBy = "cli",
                    DatasetDigest = splitDigest,
                    Config = new Dictionary<string, string>
                    {
                        ["package"] = Path.GetFullPath(packageDirectory),
                        ["dataset"] = Path.GetFullPath(datasetDirectory),
                        ["split"] = split,
                        ["imageExtension"] = imageExtension,
                        ["comparisonProfile"] = comparisonProfile.ToString(),
                        ["comparisonRecipe"] = LeviathanText.Evaluation.TextComparison.Recipe(comparisonProfile),
                        ["acceptance"] = acceptancePath ?? "",
                    },
                    Metrics = new Dictionary<string, double>
                    {
                        ["cer"] = summary.ScalarCer,
                        ["lines"] = summary.Lines,
                        ["referenceScalars"] = summary.ReferenceScalars,
                        ["markErrors"] = summary.MarkErrors,
                        ["markErrorRate"] = markErrorRate,
                    },
                    Artifacts = [csvPath, jsonPath, reportPath],
                    Notes = $"{split} split only; locked labels were not used. Labels are not necessarily specialist-adjudicated."
                        + (acceptance is null ? "" : $" Acceptance: {(acceptance.Passed ? "PASS" : "FAIL")}."),
                });

                Console.WriteLine($"evaluated {summary.Lines} {split} line(s): CER {summary.ScalarCer:0.###}, mark errors {summary.MarkErrors} ({markErrorRate:0.###})");
                Console.WriteLine($"csv: {csvPath}");
                Console.WriteLine($"json: {jsonPath}");
                Console.WriteLine($"report: {reportPath}");
                if (acceptance is not null)
                {
                    Console.WriteLine($"acceptance: {(acceptance.Passed ? "PASS" : "FAIL")}");
                    foreach (var check in acceptance.Checks)
                        Console.WriteLine($"  [{(check.Passed ? "x" : " ")}] {check.Name}: {check.Detail}");
                }
                Console.WriteLine($"recorded run: {runId}");
                return acceptance is { Passed: false } ? 1 : 0;
            }

            case "runs" when rest.Length >= 2 && rest[1] == "list":
            {
                var kindIndex = Array.IndexOf(rest, "--kind");
                var kind = kindIndex >= 0 && kindIndex + 1 < rest.Length ? rest[kindIndex + 1] : null;
                var limitIndex = Array.IndexOf(rest, "--limit");
                var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length ? int.Parse(rest[limitIndex + 1]) : 50;
                foreach (var run in store.LoadRuns(kind, limit))
                {
                    var metrics = string.Join(' ', run.Metrics
                        .Where(m => m.Key is "bestDevCer" or "cer" or "devF1" or "devPrecision" or "devRecall" or "markErrorRate")
                        .Select(m => $"{m.Key}={m.Value:0.###}"));
                    Console.WriteLine($"{run.Id}\t{run.Kind}\t{run.Name}\t{run.CreatedAt:O}\t{metrics}");
                }
                return 0;
            }

            case "runs" when rest.Length >= 3 && rest[1] == "show":
            {
                var run = store.LoadRun(rest[2])
                    ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[2], Message = "No such run." });
                Console.WriteLine($"id: {run.Id}\nkind: {run.Kind}\nname: {run.Name}\ncreated: {run.CreatedAt:O}");
                Console.WriteLine($"dataset digest: {run.DatasetDigest ?? "-"}");
                Console.WriteLine("config:");
                foreach (var pair in run.Config.OrderBy(p => p.Key)) Console.WriteLine($"  {pair.Key}: {pair.Value}");
                Console.WriteLine("metrics:");
                foreach (var pair in run.Metrics.OrderBy(p => p.Key)) Console.WriteLine($"  {pair.Key}: {pair.Value:0.######}");
                if (run.History.Count > 0)
                    Console.WriteLine($"history ({run.History.Count} points): {string.Join(", ", run.History.Take(10).Select(v => v.ToString("0.###")))}");
                Console.WriteLine("artifacts:");
                foreach (var artifact in run.Artifacts) Console.WriteLine($"  {artifact}");
                if (!string.IsNullOrEmpty(run.Notes)) Console.WriteLine($"notes: {run.Notes}");
                return 0;
            }

            case "models" when rest.Length >= 3 && rest[1] == "registry":
            {
                using var client = ModelRegistry.CreateHttpClient();
                client.Timeout = TimeSpan.FromSeconds(30);
                var index = ModelRegistry.FetchAsync(client, new Uri(rest[2])).GetAwaiter().GetResult();
                foreach (var entry in index.Models)
                    Console.WriteLine($"{entry.Id}\t{entry.Task}\t{entry.Name}\t{entry.DownloadUrl}\t{entry.Sha256 ?? "no-checksum"}");
                return 0;
            }

            case "models" when rest.Length >= 5 && rest[1] == "pull":
            {
                var allowHosts = new List<string>();
                for (int i = 0; i + 1 < rest.Length; i++)
                    if (rest[i] == "--allow-host") allowHosts.Add(rest[i + 1]);
                if (allowHosts.Count == 0)
                    throw new InvalidOperationException("Remote registry is untrusted; pass --allow-host <host>.");
                var trust = RegistryTrustPolicy.Allow([.. allowHosts]) with
                {
                    RequireHttps = !rest.Contains("--insecure-http"),
                };
                using var client = ModelRegistry.CreateHttpClient();
                client.Timeout = TimeSpan.FromMinutes(10);
                var index = ModelRegistry.FetchAsync(client, new Uri(rest[2]), trustPolicy: trust).GetAwaiter().GetResult();
                var entry = index.Models.FirstOrDefault(item => item.Id == rest[3])
                    ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[3], Message = "No such registry model." });
                var downloaded = ModelRegistryDownload.DownloadAsync(client, entry, rest[4], trust).GetAwaiter().GetResult();
                Console.WriteLine($"downloaded: {downloaded.Directory} ({downloaded.Sha256})");
                return 0;
            }

            case "review" when rest.Length >= 3 && rest[1] == "active":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var limitIndex = Array.IndexOf(rest, "--limit");
                var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length ? int.Parse(rest[limitIndex + 1]) : 100;
                var outIndex = Array.IndexOf(rest, "--out");
                var queue = ActiveLearningQueue.Build(project, limit);
                if (outIndex >= 0 && outIndex + 1 < rest.Length)
                {
                    File.WriteAllText(rest[outIndex + 1], ActiveLearningQueue.ToCsv(queue));
                    Console.WriteLine($"active-learning queue: {queue.Count} line(s) -> {rest[outIndex + 1]}");
                }
                else
                {
                    foreach (var entry in queue.Take(20))
                        Console.WriteLine($"{entry.Priority:0.###}\t{entry.LineId}\t{entry.Reasons}");
                    Console.Error.WriteLine($"active-learning queue: {queue.Count} line(s)");
                }
                return 0;
            }

            case "runs" when rest.Length >= 5 && rest[1] == "regress-suite":
            {
                var baseline = store.LoadRun(rest[2])
                    ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[2], Message = "No such baseline run." });
                var candidate = store.LoadRun(rest[3])
                    ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[3], Message = "No such candidate run." });
                var criteriaIndex = Array.IndexOf(rest, "--criteria");
                if (criteriaIndex < 0 || criteriaIndex + 1 >= rest.Length)
                    throw new ArgumentException("Usage: runs regress-suite <baseline> <candidate> --criteria <criteria.json>");
                var criteria = LeviathanText.Contracts.Serialization.ContractJson
                    .FromJson<List<RegressionCriterion>>(File.ReadAllText(rest[criteriaIndex + 1]));
                var report = RegressionSuite.Evaluate(baseline, candidate, criteria);
                foreach (var check in report.Checks)
                    Console.WriteLine($"{check.Metric}\tprofile={check.Profile ?? "*"}\tbaseline={check.Baseline:0.######}\tcandidate={check.Candidate:0.######}\tregression={check.Regression:0.######}\tmax={check.MaxRegression:0.######}\t{(check.Passed ? "PASS" : "FAIL")}{ (check.Reason is null ? "" : " " + check.Reason) }");
                Console.WriteLine(report.Passed ? "suite: PASS" : "suite: FAIL");
                return report.Passed ? 0 : 1;
            }

            case "runs" when rest.Length >= 5 && rest[1] == "regress":
            {
                var metric = rest[2];
                var baseline = store.LoadRun(rest[3])
                    ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[3], Message = "No such baseline run." });
                var candidate = store.LoadRun(rest[4])
                    ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[4], Message = "No such candidate run." });
                if (!baseline.Metrics.TryGetValue(metric, out var baselineValue))
                    throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[3], Message = $"Baseline has no '{metric}' metric." });
                if (!candidate.Metrics.TryGetValue(metric, out var candidateValue))
                    throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = rest[4], Message = $"Candidate has no '{metric}' metric." });

                bool higher = Array.IndexOf(rest, "--higher") >= 0;
                var toleranceIndex = Array.IndexOf(rest, "--max-regression");
                double tolerance = toleranceIndex >= 0 && toleranceIndex + 1 < rest.Length
                    ? double.Parse(rest[toleranceIndex + 1], System.Globalization.CultureInfo.InvariantCulture)
                    : 0;
                double regression = higher ? baselineValue - candidateValue : candidateValue - baselineValue;
                bool pass = regression <= tolerance + 1e-12;
                Console.WriteLine($"metric {metric}: baseline={baselineValue:0.######} candidate={candidateValue:0.######} " +
                                  $"regression={regression:0.######} tolerance={tolerance:0.######} -> {(pass ? "PASS" : "FAIL")}");
                return pass ? 0 : 1;
            }

            case "runs" when rest.Length >= 3 && rest[1] == "compare":
            {
                var metric = rest[2];
                var higherIndex = Array.IndexOf(rest, "--higher");
                bool higher = higherIndex >= 0;
                var runs = store.LoadRuns()
                    .Where(r => r.Metrics.ContainsKey(metric))
                    .OrderBy(r => higher ? -r.Metrics[metric] : r.Metrics[metric])
                    .ToList();
                foreach (var run in runs)
                    Console.WriteLine($"{run.Metrics[metric]:0.######}\t{run.Id}\t{run.Kind}\t{run.Name}");
                return runs.Count > 0 ? 0 : 1;
            }

            case "user" when rest.Length >= 3 && rest[1] == "add":
            {
                var roleIndex = Array.IndexOf(rest, "--role");
                var roleText = roleIndex >= 0 && roleIndex + 1 < rest.Length ? rest[roleIndex + 1] : "annotator";
                if (!Enum.TryParse<UserRole>(roleText, ignoreCase: true, out var role))
                {
                    Console.Error.WriteLine("role must be reader, annotator, reviewer or admin");
                    return 1;
                }
                var key = LeviathanText.Infrastructure.UserKeys.NewKey();
                var account = store.CreateUser(rest[2], role, LeviathanText.Infrastructure.UserKeys.Hash(key));
                Console.WriteLine($"created {account.Id} ({account.Name}, {account.Role})");
                Console.WriteLine($"api key (shown once): {key}");
                return 0;
            }

            case "user" when rest.Length >= 2 && rest[1] == "list":
            {
                foreach (var user in store.LoadUsers())
                    Console.WriteLine($"{user.Id}\t{user.Name}\t{user.Role}\t{(user.Disabled ? "disabled" : "active")}\t{user.CreatedAt:O}");
                return 0;
            }

            case "user" when rest.Length >= 3 && rest[1] == "disable":
            {
                store.DisableUser(rest[2]);
                Console.WriteLine($"disabled {rest[2]}");
                return 0;
            }

            case "user" when rest.Length >= 3 && rest[1] == "rotate":
            {
                var key = LeviathanText.Infrastructure.UserKeys.NewKey();
                store.UpdateUserKey(rest[2], LeviathanText.Infrastructure.UserKeys.Hash(key));
                Console.WriteLine($"rotated key for {rest[2]} (shown once): {key}");
                return 0;
            }

            case "review" when rest.Length >= 4 && rest[1] == "packet":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var output = rest[3];
                var limitIndex = Array.IndexOf(rest, "--limit");
                var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length ? int.Parse(rest[limitIndex + 1]) : 0;
                var surfaceIndex = Array.IndexOf(rest, "--surface");
                EntityId? surfaceId = surfaceIndex >= 0 && surfaceIndex + 1 < rest.Length
                    ? EntityId.Parse(rest[surfaceIndex + 1], EntityKind.Surface)
                    : null;
                var result = ReviewPacketBuilder.Build(project, output, limit, surfaceId);
                Console.WriteLine($"review packet: {result.IndexPath} ({result.LineCount} line(s), {result.Skipped} skipped)");
                Console.WriteLine($"decisions: {result.DecisionsPath}");
                return 0;
            }

            case "review" when rest.Length >= 4 && rest[1] == "preview":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var preview = ReviewDecisionImport.Preview(project, File.ReadAllText(rest[3]));
                Console.WriteLine($"decisions: agree={preview.Agree} correct={preview.Correct} " +
                                  $"unclear={preview.Unclear} not-visible={preview.NotVisible} invalid={preview.Invalid}");
                foreach (var row in preview.Rows.Where(r => !r.Applied).Take(10))
                    Console.Error.WriteLine($"invalid {row.LineId}: {row.Reason}");
                return preview.Invalid == 0 ? 0 : 1;
            }

            case "review" when rest.Length >= 4 && rest[1] == "apply":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var csv = File.ReadAllText(rest[3]);
                var reviewerIndex = Array.IndexOf(rest, "--reviewer");
                var reviewer = reviewerIndex >= 0 && reviewerIndex + 1 < rest.Length ? rest[reviewerIndex + 1] : "reviewer";
                var result = ReviewDecisionImport.Apply(project, csv, reviewer, new ReviewService(store), store);
                foreach (var row in result.Rows.Where(r => !r.Applied).Take(10))
                    Console.Error.WriteLine($"skipped {row.LineId}: {row.Decision}: {row.Reason}");
                Console.WriteLine($"applied {result.Applied} review decision(s), skipped {result.Skipped}");
                return result.Skipped == 0 ? 0 : 1;
            }

            case "review" when rest.Length >= 4 && rest[1] == "line":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var lineId = EntityId.Parse(rest[3], EntityKind.Line);
                var reviewerIndex = Array.IndexOf(rest, "--reviewer");
                var outcomeIndex = Array.IndexOf(rest, "--outcome");
                var noteIndex = Array.IndexOf(rest, "--note");
                var textIndex = Array.IndexOf(rest, "--text");
                if (reviewerIndex < 0 || reviewerIndex + 1 >= rest.Length || outcomeIndex < 0 || outcomeIndex + 1 >= rest.Length)
                {
                    Console.Error.WriteLine("usage: review line <projectId> <lineId> --reviewer <id> --outcome accept|correct|dispute [--note ...] [--text ...]");
                    return 1;
                }
                if (!Enum.TryParse<ReviewOutcome>(rest[outcomeIndex + 1], ignoreCase: true, out var outcome))
                {
                    Console.Error.WriteLine("outcome must be accept, correct or dispute");
                    return 1;
                }
                var note = noteIndex >= 0 && noteIndex + 1 < rest.Length ? rest[noteIndex + 1] : null;
                var correction = textIndex >= 0 && textIndex + 1 < rest.Length ? rest[textIndex + 1] : null;
                var (_, _, decision, revision) = new ReviewService(store).Record(project, lineId,
                    rest[reviewerIndex + 1], outcome, note, correction);
                Console.WriteLine($"recorded {decision.Outcome} by {decision.Reviewer} for {lineId}" +
                                  (revision is null ? "" : $" (new revision {revision.Id})"));
                return 0;
            }

            case "review" when rest.Length >= 3 && rest[1] == "summary":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var surfaceIndex = Array.IndexOf(rest, "--surface");
                EntityId? surfaceId = surfaceIndex >= 0 && surfaceIndex + 1 < rest.Length
                    ? EntityId.Parse(rest[surfaceIndex + 1], EntityKind.Surface)
                    : null;
                var summary = new ReviewService(store).Summarize(project, surfaceId);
                Console.WriteLine($"transcribed={summary.TranscribedLines} reviewed={summary.ReviewedLines} " +
                                  $"double-reviewed={summary.DoubleReviewedLines} disputed={summary.DisputedLines} " +
                                  $"accepted={summary.AcceptedLines} corrected={summary.CorrectedLines} " +
                                  $"needs-adjudication={summary.NeedsAdjudication}");
                foreach (var line in summary.Lines.Where(l => l.NeedsAdjudication).Take(20))
                    Console.WriteLine($"  {line.LineId}: {string.Join(", ", line.Reviewers)} -> {string.Join(", ", line.Outcomes)}");
                return 0;
            }

            case "export" when rest.Length >= 4 && rest[1] == "adjudication":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                File.WriteAllText(rest[3], new ReviewService(store).ExportAdjudicationCsv(project));
                Console.WriteLine($"wrote {rest[3]} (lines needing adjudication)");
                return 0;
            }

            case "data" when rest.Length >= 3 && rest[1] == "audit-overlap":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var overlaps = CorpusOverlap.Audit(project);
                if (rest.Contains("--json")) Console.WriteLine(CorpusOverlap.ToJson(overlaps));
                else if (rest.Contains("--csv")) Console.Write(CorpusOverlap.ToCsv(overlaps));
                else
                {
                    foreach (var overlap in overlaps)
                        Console.WriteLine($"{overlap.Kind}\t{overlap.Value}\t{overlap.Entities}\t{overlap.Note}");
                    Console.WriteLine($"{overlaps.Count} overlap(s)");
                }
                return 0;
            }

            case "data" when rest.Length >= 4 && rest[1] == "inventory-inscriptions":
            {
                var records = rest[2];
                var imageIndex = Array.IndexOf(rest, "--images");
                var images = imageIndex >= 0 && imageIndex + 1 < rest.Length ? rest[imageIndex + 1] : null;
                var limitIndex = Array.IndexOf(rest, "--limit");
                var limit = limitIndex >= 0 && limitIndex + 1 < rest.Length ? int.Parse(rest[limitIndex + 1]) : 0;
                var outIndex = Array.IndexOf(rest, "--out");
                var outFile = outIndex >= 0 && outIndex + 1 < rest.Length ? rest[outIndex + 1] : null;

                var summary = InscriptionInventory.Scan(records, images, limit);
                var csv = InscriptionInventory.ToCsv(summary.Items);
                if (outFile is not null)
                {
                    File.WriteAllText(outFile, csv);
                    Console.WriteLine($"wrote {outFile}");
                }
                else Console.Write(csv);

                Console.Error.WriteLine($"records={summary.Records} edition={summary.WithEdition} greek={summary.WithGreekText} " +
                                        $"active-graphic={summary.WithActiveGraphic} greek+graphic={summary.WithGreekAndGraphic} " +
                                        $"screen={summary.WithScreenGraphic} local-image={summary.WithLocalImage} " +
                                        $"edition-lines={summary.TotalEditionLines}");
                return 0;
            }

            case "validate" when rest.Length >= 3 && rest[1] == "manifests":
            {
                var directory = rest[2];
                var strict = rest.Contains("--strict");
                var extended = rest.Contains("--extended");
                var files = Directory.GetFiles(directory, "*.json", SearchOption.AllDirectories)
                    .OrderBy(f => f, StringComparer.Ordinal).ToList();
                int errors = 0, warnings = 0;
                foreach (var file in files)
                {
                    var issues = CorpusManifestAudit.Audit(File.ReadAllText(file), extended);
                    errors += issues.Count(i => i.Severity == CorpusManifestAudit.Severity.Error);
                    warnings += issues.Count(i => i.Severity == CorpusManifestAudit.Severity.Warning);
                    foreach (var issue in issues)
                        Console.Error.WriteLine($"{Path.GetFileName(file)}\t{issue.Severity}\t{issue.SourceId}\t{issue.Field}: {issue.Message}");
                }
                Console.WriteLine($"audited {files.Count} manifest(s): {errors} error(s), {warnings} warning(s)");
                return strict && errors > 0 ? 1 : 0;
            }

            case "validate" when rest.Length >= 3 && rest[1] == "tei":
            {
                var xml = File.ReadAllText(rest[2]);
                var result = LeviathanText.Formats.TeiXml.Import(xml);
                var issues = new List<PageXml.ImportIssue>(result.Unsupported);
                var schemaIndex = Array.IndexOf(rest, "--schema");
                var expectedHashIndex = Array.IndexOf(rest, "--expect-schema-sha256");
                var expectedHash = expectedHashIndex >= 0 && expectedHashIndex + 1 < rest.Length
                    ? rest[expectedHashIndex + 1]
                    : null;
                if (schemaIndex >= 0 && schemaIndex + 1 < rest.Length)
                {
                    var (schemaIssues, schemaHash) = LeviathanText.Formats.TeiXml.ValidateAgainstSchema(
                        xml, rest[schemaIndex + 1]);
                    issues.AddRange(schemaIssues);
                    if (expectedHash is not null
                        && !expectedHash.Equals(schemaHash, StringComparison.OrdinalIgnoreCase))
                        issues.Add(new PageXml.ImportIssue("schema-pin",
                            $"schema hash {schemaHash} does not match the pinned hash {expectedHash}",
                            PageXml.IssueSeverity.Loss));
                }
                else if (expectedHash is not null)
                {
                    issues.Add(new PageXml.ImportIssue("schema-pin",
                        "--expect-schema-sha256 requires --schema", PageXml.IssueSeverity.Loss));
                }
                foreach (var issue in issues)
                    Console.Error.WriteLine($"{issue.Severity}\t{issue.Element}\t{issue.Description}");
                var l1 = result.Revisions.Count(r => r.Layer == TextLayer.L1Diplomatic);
                var l2 = result.Revisions.Count(r => r.Layer == TextLayer.L2Editorial);
                Console.WriteLine($"lines={result.Document?.Lines.Count ?? 0}\tL1={l1}\tL2={l2}\t" +
                                  $"annotations={result.Annotations.Count}\t" +
                                  $"pageBreaks={result.Document?.PageBreaks?.Count ?? 0}\t" +
                                  $"graphics={result.Document?.Graphics.Count ?? 0}\t" +
                                  $"attachment={(result.OriginalMarkup is null ? "omitted" : "retained")}");
                var losses = issues.Count(i => i.Severity == PageXml.IssueSeverity.Loss);
                return (losses > 0 && rest.Contains("--strict"))
                    || issues.Any(issue => issue.Element == "schema-pin") ? 1 : 0;
            }

            case "validate" when rest.Length >= 3 && rest[1] == "text":
            {
                // Greek transcription-profile inspection (no rewriting): unknown scalars,
                // Latin letters and unpaired combining marks are reported per surface.
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var strict = rest.Contains("--strict");
                var report = ProfileReport.Build(project);
                foreach (var surface in report.Surfaces)
                {
                    foreach (var issue in surface.Issues)
                        Console.Error.WriteLine($"  {issue.LineId} scalar {issue.ScalarOffset}: {issue.Category} {issue.Scalar}");
                    Console.WriteLine($"{surface.SurfaceId}\tlines={surface.Lines}\tflagged={surface.Flagged}\tprofile={report.Profile}@{report.Version}");
                }
                Console.Error.WriteLine($"flagged {report.FlaggedTotal} line(s) across {report.Surfaces.Count} surface(s)");
                return strict && report.FlaggedTotal > 0 ? 1 : 0;
            }

            case "project" when rest.Length >= 4 && rest[1] == "member" && rest[2] == "list":
            {
                var project = EntityId.Parse(rest[3], EntityKind.Collection);
                _ = projects.Load(project);
                foreach (var member in store.LoadProjectMembers(project))
                    Console.WriteLine(member);
                return 0;
            }

            case "project" when rest.Length >= 5 && rest[1] == "member" && rest[2] == "add":
            {
                var project = EntityId.Parse(rest[3], EntityKind.Collection);
                _ = projects.Load(project);
                store.AddProjectMember(project, rest[4]);
                Console.WriteLine($"added {rest[4]} to {rest[3]}");
                return 0;
            }

            case "project" when rest.Length >= 5 && rest[1] == "member" && rest[2] == "remove":
            {
                var project = EntityId.Parse(rest[3], EntityKind.Collection);
                _ = projects.Load(project);
                store.RemoveProjectMember(project, rest[4]);
                Console.WriteLine($"removed {rest[4]} from {rest[3]}");
                return 0;
            }

            case "project" when rest.Length >= 3 && rest[1] == "delete":
            {
                if (!rest.Contains("--force"))
                {
                    Console.Error.WriteLine("refusing deletion without --force (this removes the project document; back up first)");
                    return 1;
                }
                projects.Delete(EntityId.Parse(rest[2], EntityKind.Collection));
                Console.WriteLine($"deleted project {rest[2]}");
                return 0;
            }

            case "jobs" when rest.Length >= 2 && rest[1] == "list":
            {
                var limit = rest.Length >= 4 && rest[2] == "--limit" ? int.Parse(rest[3]) : 20;
                foreach (var job in store.LoadJobs(limit))
                    Console.WriteLine($"{job.Id}\t{job.Type}\t{job.Status}\tretries={job.RetriesUsed}");
                return 0;
            }

            case "layout" when rest.Length >= 3 && rest[1] == "inspect":
            {
                using var model = PatchLayoutModel.Load(rest[2]);
                var metadataPath = Path.Combine(rest[2], "layout-metadata.json");
                var metadata = System.Text.Json.JsonDocument.Parse(File.ReadAllText(metadataPath)).RootElement;
                Console.WriteLine($"package: {rest[2]}");
                Console.WriteLine($"architecture: {PatchLayoutModel.Architecture} {PatchLayoutModel.ModelVersion}");
                Console.WriteLine($"trained pages: {model.TrainedPageNames.Count}; epochs: {model.EpochCount}; threshold: {model.Threshold:0.00}");
                Console.WriteLine($"final loss: {model.FinalTrainingLoss:0.###}");
                foreach (var field in new[] { "TrainingDataDigest", "WeightsDigest", "AugmentTraining" })
                    if (metadata.TryGetProperty(field, out var value))
                        Console.WriteLine($"{field}: {value}");
                return 0;
            }

            case "layout" when rest.Length >= 4 && rest[1] == "train":
            {
                // Page-level split (same convention as all pilots): every 5th page test,
                // every 6th dev; training never sees test pages. Threshold is selected on dev.
                var dataDir = rest[2];
                string? Flag(string name) =>
                    Array.IndexOf(rest, name) is var index && index >= 0 && index + 1 < rest.Length ? rest[index + 1] : null;
                var outDir = Flag("--out") ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".leviathantext", "models", "layout-patch");
                var imageExt = Flag("--image-ext");
                var epochs = Flag("--epochs") is { } e ? int.Parse(e) : 100;
                var seed = Flag("--seed") is { } s ? int.Parse(s) : 31;

                var xmlFiles = Directory.GetFiles(dataDir, "*.xml").OrderBy(f => f, StringComparer.Ordinal).ToList();
                if (xmlFiles.Count == 0) { Console.Error.WriteLine("no PAGE XML files found"); return 1; }

                string? ResolveImage(string xml) => new[]
                {
                    imageExt,
                    ".png", ".jpg", ".jpeg", ".tif", ".tiff",
                }.Where(e => e is not null)
                 .Select(e => Path.Combine(dataDir, Path.GetFileNameWithoutExtension(xml) + e))
                 .FirstOrDefault(File.Exists);

                var train = new List<LeviathanText.Layout.LayoutTrainingPage>();
                var dev = new List<LeviathanText.Layout.LayoutTrainingPage>();
                int testPages = 0;
                for (int i = 0; i < xmlFiles.Count; i++)
                {
                    var image = ResolveImage(xmlFiles[i]);
                    if (image is null) continue;
                    var imported = PageXml.Import(File.ReadAllText(xmlFiles[i]),
                        new EntityId(EntityKind.Capture, "cap"),
                        new Checksum { Algorithm = "unavailable", Digest = "pending" });
                    var bands = imported.Lines
                        .Select(l => l.Polygon.Count >= 3 ? l.Polygon : l.Baseline)
                        .Where(g => g.Count >= 2)
                        .Select(g =>
                        {
                            int top = (int)g.Min(p => p.Y);
                            int bottom = (int)g.Max(p => p.Y);
                            return (top, Math.Max(bottom, top + 1));
                        }).ToList();
                    if (bands.Count == 0) continue;

                    var page = new LeviathanText.Layout.LayoutTrainingPage(
                        Path.GetFileNameWithoutExtension(xmlFiles[i]), image, bands);
                    if (i % 5 == 0) testPages++;
                    else if (i % 6 == 1) dev.Add(page);
                    else train.Add(page);
                }

                if (train.Count == 0 || dev.Count == 0)
                {
                    Console.Error.WriteLine($"need train and dev pages (train={train.Count}, dev={dev.Count})");
                    return 1;
                }

                var options = new LeviathanText.Layout.PatchLayoutOptions
                {
                    Epochs = epochs,
                    Seed = seed,
                    AugmentTraining = !rest.Contains("--no-augment"),
                };
                var watch = System.Diagnostics.Stopwatch.StartNew();
                using var model = LeviathanText.Layout.PatchLayoutModel.Train(train, options,
                    message => Console.Error.WriteLine(message));
                watch.Stop();

                // Threshold on dev pages only.
                var devBitmaps = dev.Select(page => (page.Name, Bitmap: ImageDecoder.Decode(page.ImagePath).Bitmap, page.Bands)).ToList();
                try
                {
                    var probabilities = devBitmaps.ToDictionary(
                        page => page.Name, page => model.PredictRowProbabilities(page.Bitmap));
                    float bestThreshold = 0.5f;
                    double bestF1 = -1, bestP = 0, bestR = 0;
                    for (float threshold = 0.15f; threshold <= 0.851f; threshold += 0.05f)
                    {
                        var rows = devBitmaps.Select(page =>
                            (Witness: page.Name,
                                Detected: model.DetectFromProbabilities(page.Bitmap, probabilities[page.Name], threshold).Lines,
                                GroundTruth: (IReadOnlyList<(int Top, int Bottom)>)page.Bands)).ToList();
                        var summary = LayoutComparison.Compare(rows);
                        double f1 = summary.MeanPrecision + summary.MeanRecall == 0 ? 0
                            : 2 * summary.MeanPrecision * summary.MeanRecall / (summary.MeanPrecision + summary.MeanRecall);
                        if (f1 > bestF1) { bestF1 = f1; bestThreshold = threshold; bestP = summary.MeanPrecision; bestR = summary.MeanRecall; }
                    }
                    using var tuned = model.WithThreshold(bestThreshold);
                    tuned.Save(outDir);
                    double bestF1Value = bestP + bestR == 0 ? 0 : 2 * bestP * bestR / (bestP + bestR);
                    var layoutRunId = $"run-{Guid.NewGuid().ToString("N")[..12]}";
                    store.SaveRun(new RunRecord
                    {
                        Id = layoutRunId,
                        Kind = "layout",
                        Name = Path.GetFileName(Path.TrimEndingDirectorySeparator(outDir)),
                        CreatedAt = DateTimeOffset.UtcNow,
                        CreatedBy = "cli",
                        DatasetDigest = PatchLayoutModel.DataDigestOf(train),
                        Config = new Dictionary<string, string>
                        {
                            ["model"] = PatchLayoutModel.Architecture,
                            ["epochs"] = epochs.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["seed"] = seed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["augmentTraining"] = options.AugmentTraining.ToString(),
                            ["threshold"] = bestThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["inputHeight"] = options.InputHeight.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["maxInputWidth"] = options.MaxInputWidth.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        },
                        Metrics = new Dictionary<string, double>
                        {
                            ["devPrecision"] = bestP,
                            ["devRecall"] = bestR,
                            ["devF1"] = bestF1Value,
                            ["finalLoss"] = tuned.FinalTrainingLoss,
                            ["threshold"] = bestThreshold,
                        },
                        History = tuned.LossHistory,
                        Artifacts = [outDir],
                        Notes = "PAGE-derived layout labels; single-column training. No test pages used in training.",
                    });

                    Console.WriteLine($"trained patch layout: train={train.Count} dev={dev.Count} test(held out)={testPages} " +
                                      $"epochs={epochs} time={watch.Elapsed.TotalSeconds:0.0}s");
                    Console.WriteLine($"threshold {bestThreshold:0.00}: dev P={bestP:0.###} R={bestR:0.###}; package: {outDir}");
                    Console.WriteLine($"recorded run: {layoutRunId}");
                    return 0;
                }
                finally
                {
                    foreach (var page in devBitmaps) page.Bitmap.Dispose();
                }
            }

            case "layout" when rest.Length >= 4 && rest[1] == "detect":
            {
                string? Value(string flag)
                {
                    int index = Array.IndexOf(rest, flag, 4);
                    if (index < 0)
                        return null;
                    if (index + 1 >= rest.Length || string.IsNullOrWhiteSpace(rest[index + 1]) ||
                        rest[index + 1].StartsWith("--", StringComparison.Ordinal) || Array.LastIndexOf(rest, flag) != index)
                        throw new ArgumentException($"{flag} requires one value.");
                    return rest[index + 1];
                }

                long maxPixels = 12_000_000;
                if (Value("--max-pixels") is { } pixels && (!long.TryParse(pixels, out maxPixels) || maxPixels <= 0))
                    throw new ArgumentException("--max-pixels requires a positive integer.");
                string? modelPath = Value("--model");
                string? alternatePath = Value("--alternate-model");
                bool alternateOnFusedSlope = Array.IndexOf(rest, "--alternate-on-fused-slope", 4) >= 0;
                bool preservePrimaryRows = Array.IndexOf(rest, "--preserve-primary-rows", 4) >= 0;
                bool detectColumns = Array.IndexOf(rest, "--columns", 4) >= 0;
                bool recoverTiltedGutter = Array.IndexOf(rest, "--recover-tilted-gutter", 4) >= 0;
                bool checkFourColumns = Array.IndexOf(rest, "--check-four-columns", 4) >= 0;
                bool checkThreeColumns = Array.IndexOf(rest, "--check-three-columns", 4) >= 0;
                bool recoverColumnLines = Array.IndexOf(rest, "--recover-column-lines", 4) >= 0;
                int? columnGutterX = null;
                int[]? columnGutters = null;
                if (Value("--column-gutter") is { } gutter)
                {
                    if (!int.TryParse(gutter, out int x) || x <= 0)
                        throw new ArgumentException("--column-gutter requires a positive source-pixel x coordinate.");
                    if (!detectColumns || modelPath is null || recoverTiltedGutter)
                        throw new ArgumentException("--column-gutter requires --columns and --model and cannot be combined with --recover-tilted-gutter.");
                    columnGutterX = x;
                }
                if (Value("--column-gutters") is { } gutters)
                {
                    if (!detectColumns || modelPath is null || recoverTiltedGutter || columnGutterX is not null)
                        throw new ArgumentException("--column-gutters requires --columns and --model. Choose it alone for supplied gutters.");
                    var positions = gutters.Split(',');
                    if (positions.Length is < 2 or > 3)
                        throw new ArgumentException("--column-gutters requires two or three comma-separated source-pixel x coordinates.");
                    columnGutters = new int[positions.Length];
                    for (int i = 0; i < positions.Length; i++)
                    {
                        if (!int.TryParse(positions[i], NumberStyles.None, CultureInfo.InvariantCulture, out int position) ||
                            position <= (i == 0 ? 0 : columnGutters[i - 1]))
                            throw new ArgumentException("Supply positive gutter positions in increasing x order.");
                        columnGutters[i] = position;
                    }
                }
                if (preservePrimaryRows && !alternateOnFusedSlope)
                    throw new ArgumentException("--preserve-primary-rows requires --alternate-on-fused-slope.");
                if (recoverTiltedGutter && (!detectColumns || modelPath is null))
                    throw new ArgumentException("--recover-tilted-gutter requires --columns and --model.");
                if (checkFourColumns && (!detectColumns || modelPath is null || columnGutterX is not null || columnGutters is not null))
                    throw new ArgumentException("--check-four-columns requires --columns and --model with automatic gutters.");
                if (checkThreeColumns && (!detectColumns || modelPath is null || columnGutterX is not null || columnGutters is not null))
                    throw new ArgumentException("--check-three-columns requires --columns and --model with automatic gutters.");
                if (recoverColumnLines && !checkThreeColumns)
                    throw new ArgumentException("--recover-column-lines requires --check-three-columns.");
                if (alternateOnFusedSlope && (modelPath is null || alternatePath is null))
                    throw new ArgumentException("--alternate-on-fused-slope requires --model and --alternate-model.");
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var surfaceId = EntityId.Parse(rest[3], EntityKind.Surface);
                var cache = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(storePath))!, "images");
                var layout = new LayoutService(store, new ImageResolver(store, cache));
                using var patchModel = modelPath is not null ? PatchLayoutModel.Load(modelPath) : null;
                using var alternateModel = alternatePath is not null ? PatchLayoutModel.Load(alternatePath) : null;
                var outcome = layout.Detect(project, surfaceId, maxPixels, patchModel,
                    detectColumns: detectColumns,
                    rtlColumns: Array.IndexOf(rest, "--rtl-columns") >= 0,
                    recoverFusedBands: rest.Contains("--recover-fused-bands"),
                    splitFusedLines: rest.Contains("--split-fused-lines"),
                    recoverEdgeLines: rest.Contains("--recover-edge-lines"),
                    recoverPeriodicLines: rest.Contains("--recover-periodic-lines"),
                    recoverFirstLine: rest.Contains("--recover-first-line"),
                    alternateModel: alternateModel,
                    recoverBodyLines: rest.Contains("--recover-body-lines"),
                    trimHorizontalMargins: rest.Contains("--trim-horizontal-margins"),
                    isolateWritingArea: rest.Contains("--isolate-writing-area"),
                    alternateOnFusedSlope: alternateOnFusedSlope,
                    preservePrimaryRows: preservePrimaryRows,
                    recoverTiltedGutter: recoverTiltedGutter,
                    columnGutterX: columnGutterX,
                    columnGutters: columnGutters,
                    checkFourColumns: checkFourColumns,
                    checkThreeColumns: checkThreeColumns,
                    recoverColumnLines: recoverColumnLines,
                    normalizeLayoutContrast: rest.Contains("--normalize-layout-contrast"),
                    guardedLayoutRecovery: rest.Contains("--guarded-layout-recovery"));
                Console.WriteLine(outcome.LineCount == 0 && outcome.Surface.Regions.Count == 0
                    ? $"detected 0 lines ({outcome.Method}). {outcome.Surface.Id} is available for another layout pass."
                    : $"detected {outcome.LineCount} lines ({outcome.Method}) in region(s) of {outcome.Surface.Id}");
                if (outcome.AlternateModelDecision is { } decision)
                    Console.WriteLine($"kept {(decision.UseAlternate ? "alternate" : "primary")} layout ({decision.Reason})");
                if (outcome.RecoveryDecision is { } recovery)
                    Console.WriteLine($"layout recovery: {recovery}");
                foreach (var lineId in outcome.LinesForReview)
                    Console.WriteLine($"review possibly fused line {lineId}");
                return 0;
            }

            case "train" when rest.Length >= 3 && rest[1] == "lines":
            {
                // Prepare the explicitly split snapshot or the legacy PAGE and image directory before fitting.
                var dataDir = rest[2];
                string? FlagValue(string name)
                {
                    int index = Array.IndexOf(rest, name, 3);
                    if (index < 0) return null;
                    if (index == rest.Length - 1 || rest[index + 1].StartsWith("--", StringComparison.Ordinal) ||
                        Array.LastIndexOf(rest, name) != index)
                        throw new ArgumentException($"{name} requires one value.");
                    return rest[index + 1];
                }

                var declaredOutput = FlagValue("--out");
                var outDir = declaredOutput ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".leviathantext", "models", "trained");
                var epochs = FlagValue("--epochs") is { } epochCount ? int.Parse(epochCount) : 120;
                if (epochs < 1) throw new ArgumentException("--epochs requires a positive integer.");
                var profileStrict = rest.Contains("--profile-strict");
                var initializeFrom = FlagValue("--initialize-from");
                if (initializeFrom is not null && (declaredOutput is null || Directory.Exists(outDir) ||
                    File.Exists(outDir) || new FileInfo(outDir).LinkTarget is not null))
                    throw new ArgumentException("--initialize-from requires --out with a new model package directory.");

                int DiagnosticsOption(string name, int fallback, int maximum)
                {
                    int index = Array.IndexOf(rest, name);
                    if (index < 0) return fallback;
                    if (index + 1 >= rest.Length || !int.TryParse(rest[index + 1], out int value) || value < 0 || value > maximum)
                        throw new ArgumentException($"{name} requires an integer from 0 to {maximum}.");
                    return value;
                }
                int diagnosticsEvery = DiagnosticsOption("--diagnostics-every", 0, int.MaxValue);
                int diagnosticsSamples = DiagnosticsOption("--diagnostics-samples", 3, 100);

                using var initial = initializeFrom is null ? null : TrainingInitializationSource.Open(initializeFrom);
                var preprocessing = initial?.PreprocessingProfile ?? LinePreprocessingProfile.P01Otsu(CrnnModel.InputHeight);
                var reviewed = !Directory.Exists(dataDir) && Path.GetExtension(dataDir).Equals(".zip", StringComparison.OrdinalIgnoreCase)
                    ? ReviewedDatasetLoader.Load(dataDir, preprocessing) : null;
                var snapshot = reviewed?.Lines
                    ?? P01LineDataset.LoadPartitions(dataDir, DatasetPartitionAccess.TrainDev, preprocessingProfile: preprocessing);
                if (profileStrict)
                {
                    // Exclude labels with scalars outside the transcription profile (markup
                    // leakage, unknown symbols). Reported, never silently dropped.
                    static bool Outside(string text) => GreekTextProfile.Inspect(text).Issues
                        .Any(i => i.Category == GreekTextProfile.Category.Other);
                    var excludedTrain = snapshot.Train.Count(l => Outside(l.Text));
                    var excludedDev = snapshot.Dev.Count(l => Outside(l.Text));
                    snapshot = snapshot with
                    {
                        Train = [.. snapshot.Train.Where(l => !Outside(l.Text))],
                        Dev = [.. snapshot.Dev.Where(l => !Outside(l.Text))],
                    };
                    Console.Error.WriteLine($"profile-strict: excluded {excludedTrain} train / {excludedDev} dev out-of-profile lines");
                }
                if (snapshot.Train.Count == 0) throw new ArgumentException("dataset produced no training lines");
                var vocabulary = snapshot.Train
                    .SelectMany(l => LeviathanText.Core.Unicode.Graphemes.Enumerate(l.Text).Select(g => g.Text))
                    .Distinct(StringComparer.Ordinal).ToList();
                var trainingLabels = (initial?.Package.Labels.Labels ?? vocabulary).ToHashSet(StringComparer.Ordinal);
                if (initial is not null)
                {
                    if (snapshot.Dev.Count == 0)
                        throw new ArgumentException("--initialize-from requires a development split with labeled lines.");
                    if (vocabulary.Any(label => !trainingLabels.Contains(label)))
                        throw new ArgumentException("Training labels contain graphemes outside the initialization package alphabet.");
                }
                var developmentOov = DevelopmentVocabularyGaps(snapshot.Dev, trainingLabels);
                if (developmentOov.Length != 0)
                {
                    int occurrences = developmentOov.Sum(line => line.Unknown.Sum(g => g.Count));
                    int distinct = developmentOov.SelectMany(line => line.Unknown.Select(g => g.Grapheme))
                        .Distinct(StringComparer.Ordinal).Count();
                    Console.Error.WriteLine($"development OOV: {developmentOov.Length} line(s), {occurrences} occurrence(s), {distinct} distinct grapheme(s); training alphabet unchanged.");
                    foreach (var line in developmentOov)
                        Console.Error.WriteLine($"  {line.Id}: " + string.Join(", ", line.Unknown.Select(g =>
                            $"'{g.Grapheme}' ({string.Join(" ", g.Grapheme.EnumerateRunes().Select(r => $"U+{r.Value:X4}"))}) ×{g.Count}")));
                    return 1;
                }
                var labels = initial?.Package.Labels ?? new LabelSet(vocabulary);

                var checkpointDir = Path.Combine(Path.GetTempPath(), "lt-train-cli", Guid.NewGuid().ToString("N"));
                var config = new TrainingConfig
                {
                    Epochs = epochs, BatchSize = 8, LearningRate = initial is null ? 3e-3 : 3e-4, Seed = 42,
                    EarlyStoppingPatience = epochs, HiddenSize = initial?.Package.Model.HiddenSize ?? 64,
                    ModelName = Path.GetFileName(Path.TrimEndingDirectorySeparator(outDir)),
                    CheckpointDirectory = checkpointDir,
                    DiagnosticsEveryNEpochs = diagnosticsEvery,
                    DiagnosticsSampleCount = diagnosticsSamples,
                    PreprocessingProfile = preprocessing,
                };
                using var newModel = initial is null ? new CrnnModel(labels.NumClasses, config.HiddenSize) : null;
                var model = initial?.Package.Model ?? newModel!;
                using var trainer = new CtcTrainer(model, labels, config);
                var initialization = initial is null ? null : new TrainingInitialization(initial.Digest, trainer.Evaluate(snapshot.Dev).Cer);
                var run = trainer.Fit(snapshot.Train, snapshot.Dev);

                var splitAssignment = string.Join('\n', snapshot.WitnessSplitMap.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
                var splitHash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(splitAssignment)));
                var manifest = TrainingRunManifestWriter.Create(model, labels, config, run, snapshot.Train.Count, snapshot.Dev.Count,
                    testLockedLines: null, splitHash: splitHash, loadedPartitions: snapshot.LoadedPartitions)
                    with { Initialization = initialization };
                var packageNote = reviewed is null ? "Pilot model trained from a PAGE/image corpus; labels not expert-adjudicated."
                    : "Pilot model trained from saved accepted diplomatic labels in an explicitly split reviewed dataset.";
                var package = initialization is null
                    ? ModelPackageWriter.Write(outDir, checkpointDir, config.ModelName, manifest, packageNote)
                    : ModelPackageWriter.WriteNew(outDir, checkpointDir, config.ModelName, manifest,
                        packageNote + " Fine-tuning starts a fresh optimizer from the recorded native checkpoint.");

                var recognitionRunId = $"run-{Guid.NewGuid().ToString("N")[..12]}";
                var recordedRun = new RunRecord
                {
                    Id = recognitionRunId,
                    Kind = "recognition",
                    Name = config.ModelName,
                    CreatedAt = DateTimeOffset.UtcNow,
                    CreatedBy = "cli",
                    DatasetDigest = reviewed?.ManifestSha256 ?? splitHash,
                    Config = new Dictionary<string, string>
                    {
                        ["epochs"] = config.Epochs.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["batchSize"] = config.BatchSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["learningRate"] = config.LearningRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["weightDecay"] = config.WeightDecay.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["seed"] = config.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["hiddenSize"] = config.HiddenSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["augmentTraining"] = config.AugmentTraining.ToString(),
                        ["labels"] = labels.NumClasses.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["diagnosticsEveryNEpochs"] = config.DiagnosticsEveryNEpochs.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["diagnosticsSampleCount"] = config.DiagnosticsSampleCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["datasetPartitionAccess"] = DatasetPartitionAccess.TrainDev.ToString(),
                    },
                    Metrics = new Dictionary<string, double>
                    {
                        ["bestDevCer"] = run.BestValidationCer,
                        ["epochsCompleted"] = run.EpochsCompleted,
                        ["trainLines"] = snapshot.Train.Count,
                        ["devLines"] = snapshot.Dev.Count,
                    },
                    History = [.. run.History.Select(h => h.ValidationCer)],
                    Artifacts = [package.Directory, package.ModelPath, package.ManifestPath],
                    Notes = reviewed is null
                        ? "PAGE-derived labels; not specialist-adjudicated. Locked test label contents were not loaded; their line count is unknown."
                        : "Saved reviewed L1 labels. The development split follows the dataset manifest.",
                };
                if (initialization is not null)
                {
                    recordedRun = recordedRun with
                    {
                        Config = new Dictionary<string, string>(recordedRun.Config)
                            { ["initialCheckpointSha256"] = initialization.CheckpointSha256 },
                        Metrics = new Dictionary<string, double>(recordedRun.Metrics)
                            { ["initialDevCer"] = initialization.DevelopmentCer },
                    };
                }
                store.SaveRun(recordedRun);

                if (initialization is not null) Console.WriteLine($"initial development CER {initialization.DevelopmentCer:0.###}");
                Console.WriteLine($"trained {config.ModelName}: best dev CER {run.BestValidationCer:0.###} over {run.EpochsCompleted} epochs");
                Console.WriteLine($"recorded run: {recognitionRunId}");
                Console.WriteLine($"package: {package.Directory}");
                return 0;
            }

            case "recognize" when rest.Length >= 3 && rest[1] == "project":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var defaultPackage = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".leviathantext", "models", "p01-pilot");
                using var tensorScope = TorchSharp.torch.NewDisposeScope();
                using var loaded = NeonOcrOptions.Open(rest, defaultPackage);
                var modelName = loaded.ModelName;

                var imageCache = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(storePath))!, "images");
                var pipeline = new RecognitionPipeline(store, new ImageResolver(store, imageCache));
                int surfaces = 0, lines = 0, failed = 0;
                var reviewEntries = new List<RecognitionPipeline.LineRecognition>();
                foreach (var surface in project.Objects.SelectMany(o => o.Surfaces).ToList())
                {
                    if (surface.Lines.Count == 0) continue;
                    try
                    {
                        var current = projects.Load(project.Id);
                        var outcome = pipeline.Run(current, surface.Id, new RecognitionPipeline.Options
                        {
                            Package = loaded,
                            ModelName = modelName,
                            ModelVersion = loaded.Version("pilot"),
                        });
                        surfaces++;
                        lines += outcome.Lines.Count;
                        reviewEntries.AddRange(outcome.Lines);
                        Console.WriteLine($"{surface.Id}\t{outcome.Lines.Count} lines");
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        failed++;
                        Console.Error.WriteLine($"{surface.Id}: {ex.Message}");
                    }
                }
                Console.Error.WriteLine($"surfaces={surfaces};lines={lines};failed={failed}");
                var queueIndex = Array.IndexOf(rest, "--review-queue");
                if (queueIndex >= 0 && queueIndex + 1 < rest.Length)
                {
                    var queue = ReviewQueue.Build(reviewEntries);
                    File.WriteAllText(rest[queueIndex + 1], ReviewQueue.ToCsv(queue));
                    Console.Error.WriteLine($"review queue: {queue.Count} lines -> {rest[queueIndex + 1]} " +
                                            $"(first: {string.Join(", ", queue.Take(3).Select(e => e.LineId))})");
                }
                return surfaces > 0 ? 0 : 1;
            }

            case "recognize" when rest.Length >= 4 && rest[1] == "surface":
            {
                var project = projects.Load(EntityId.Parse(rest[2], EntityKind.Collection));
                var surfaceId = EntityId.Parse(rest[3], EntityKind.Surface);
                RecognitionPipeline.SurfaceOutcome outcome;
                if (workspaceArchive)
                {
                    outcome = NeonBatchPreviewCommand.ReplayWorkspace(store, project, surfaceId, rest[4..]);
                    Console.Error.WriteLine($"archive replay: {outcome.Lines.Count} lines, 0 provider requests");
                }
                else
                {
                    var defaultPackage = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".leviathantext", "models", "p01-pilot");
                    using var tensorScope = TorchSharp.torch.NewDisposeScope();
                    using var loaded = NeonOcrOptions.Open(rest, defaultPackage, out var localDirectory);

                    var imageCache = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(storePath))!, "images");
                    var pipeline = new RecognitionPipeline(store, new ImageResolver(store, imageCache));
                    outcome = pipeline.Run(project, surfaceId, new RecognitionPipeline.Options
                    {
                        Package = loaded,
                        ModelName = loaded.DeclaredName ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(localDirectory!)),
                        ModelVersion = loaded.Version("pilot"),
                    });
                }

                foreach (var line in outcome.Lines)
                    Console.WriteLine($"{line.LineId}\t{line.L0Text}");
                var surfaceQueueIndex = Array.IndexOf(rest, "--review-queue");
                if (!workspaceArchive && surfaceQueueIndex >= 0 && surfaceQueueIndex + 1 < rest.Length)
                {
                    var queue = ReviewQueue.Build(outcome.Lines);
                    File.WriteAllText(rest[surfaceQueueIndex + 1], ReviewQueue.ToCsv(queue));
                    Console.Error.WriteLine($"review queue: {queue.Count} lines -> {rest[surfaceQueueIndex + 1]}");
                }
                if (outcome.SkippedLines.Count > 0)
                    Console.Error.WriteLine($"skipped {outcome.SkippedLines.Count} line(s) without geometry: {string.Join(", ", outcome.SkippedLines)}");
                foreach (var stage in outcome.Stages)
                    Console.Error.WriteLine(stage);
                return 0;
            }

            default:
                return Help();
        }
    }

    private static int ImageBinarize(string input, string output)
    {
        if (ImageOutputPath(input, output) is not { } destination)
        {
            Console.Error.WriteLine("refusing to overwrite the source image; choose a different output path");
            return 1;
        }
        using var decoded = ImageDecoder.Decode(input);
        using var binary = Binarization.ToBlackWhite(decoded.Bitmap);
        SavePng(binary, input, output, destination);
        Console.WriteLine($"binarized: {output} ({binary.Width}x{binary.Height})");
        return 0;
    }

    internal static int ImageOcrXml(string[] args, Func<string[], IOcrLineModel>? openModel = null)
    {
        string? Flag(string name) =>
            Array.IndexOf(args, name) is var index && index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        var xmlPath = args[2];
        var output = args[3];
        var linetype = Flag("--linetype") ?? "auto";
        var (format, identifyNewTestament) = NewTestamentCommand.ReadOcrOptions(args, Flag("--format"));
        var newTestamentReference = identifyNewTestament ? NewTestamentCommand.ReadReference(args) : null;
        var layoutOptions = ImageLayoutOptions.Read(args);
        if (linetype is not ("auto" or "baselines" or "bbox"))
            throw new ArgumentException($"Unsupported --linetype '{linetype}'; use auto, baselines or bbox.");
        if (format is not ("text" or "json"))
            throw new ArgumentException($"XML OCR supports --format text or json (not '{format}').");

        bool captureNeon = args.Contains("--neon-capture");
        var baselineManifest = SuppliedBaselineManifest.ReadOption(args);
        var slopeManifest = LocalSlopeManifest.ReadOption(args);
        if (slopeManifest is not null && (captureNeon || format != "json"))
            throw new ArgumentException("Local slope correction requires --format json and a local recognition run.");
        bool requiresNewOutput = slopeManifest is not null || baselineManifest is not null;
        if (requiresNewOutput && (Path.Exists(output) || new FileInfo(output).LinkTarget is not null))
            throw new IOException(slopeManifest is not null ? "Local slope output already exists. Choose a new path."
                : "Baseline rectification output already exists. Choose a new path.");
        using var neonOutput = captureNeon ? NeonOpticalArchive.AcquireOutput(output, format) : null;
        var (content, layoutSha256) = captureNeon || requiresNewOutput
            ? NeonOpticalArchive.ReadLayout(xmlPath)
            : (File.ReadAllText(xmlPath), string.Empty);
        var kind = LegacyFormats.Detect(content);
        if (requiresNewOutput && kind != LegacyFormat.Page)
            throw new ArgumentException(slopeManifest is not null ? "Local slope correction requires PAGE XML."
                : "Baseline rectification requires PAGE XML.");
        (IReadOnlyList<NativeRegion> Regions, IReadOnlyList<NativeLine> Lines,
            IReadOnlyList<TextRevision> Revisions, IReadOnlyList<PageXml.ImportIssue> Unsupported) parsed;
        string? declaredImage = null;
        IReadOnlyDictionary<EntityId, string>? pageSourceIds = null;
        PageXml.PageImportResult? pageImport = null;
        switch (kind)
        {
            case LegacyFormat.Page:
                var page = PageXml.Import(content, new EntityId(EntityKind.Capture, "xml"), new Checksum { Algorithm = "unavailable", Digest = "pending" });
                pageImport = page;
                parsed = (page.Regions, page.Lines, page.Revisions, page.Unsupported);
                declaredImage = page.ImageFilename;
                pageSourceIds = page.SourceIds;
                break;
            case LegacyFormat.Alto:
                var alto = AltoXml.Import(content, new EntityId(EntityKind.Capture, "xml"), new Checksum { Algorithm = "unavailable", Digest = "pending" });
                parsed = (alto.Regions, alto.Lines, alto.Revisions, alto.Unsupported);
                break;
            default:
                throw new ArgumentException("XML OCR supports PAGE PcGts and ALTO documents; hOCR/ABBYY OCR input is not implemented.");
        }

        var imagePath = Flag("--image") ?? declaredImage;
        if (string.IsNullOrWhiteSpace(imagePath))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = "--image",
                Message = "The XML document does not name an image; pass --image <path>.",
            });
        if (!Path.IsPathRooted(imagePath))
            imagePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(xmlPath))!, imagePath);
        if (!File.Exists(imagePath))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = imagePath,
                Message = "The page image named by the XML document was not found.",
            });

        using var tensorScope = TorchSharp.torch.NewDisposeScope();
        IOcrLineModel OpenModel() => openModel is null ? NeonOcrOptions.Open(args) : openModel(args);
        using var ordinaryModel = requiresNewOutput ? null : OpenModel();
        ordinaryModel?.RequireStandardGeometry();
        using var decoded = ImageDecoder.Decode(imagePath);
        IReadOnlyList<NativeLine> selected = parsed.Lines.Where(line => line.Polygon.Count >= 3 || line.Baseline.Count >= 2).ToList();
        var inputLines = selected.Count;
        if (layoutOptions is not null)
            selected = layoutOptions.Apply(selected, decoded.Bitmap.Width, decoded.Bitmap.Height, ImageLayoutOptions.Bounds);
        var corrections = slopeManifest?.Bind(layoutSha256, decoded.SourceChecksum,
            decoded.Bitmap.Width, decoded.Bitmap.Height, selected, pageSourceIds!);
        var reviewed = baselineManifest?.Bind(content, layoutSha256, decoded.SourceChecksum,
            decoded.Bitmap.Width, decoded.Bitmap.Height, pageImport!, selected);
        using var correctionModel = requiresNewOutput ? OpenModel() : null;
        if (correctionModel is not null)
        {
            if (baselineManifest is not null && correctionModel is not LineRecognitionPackage { Recognizer: NomikosCalamariRecognizer })
                throw new ArgumentException($"{SuppliedBaselineManifest.Option} requires an explicit local NOMIKOS --package.");
            if (slopeManifest is not null)
                LocalSlopeManifest.RequireNomikos(correctionModel);
            correctionModel.RequireStandardGeometry();
        }
        var loaded = ordinaryModel ?? correctionModel!;
        using var rgbaSource = reviewed is not null && reviewed.Values.Any(line => line.Warp is not null)
            ? decoded.Bitmap.Copy(SKColorType.Rgba8888) ?? throw new InvalidOperationException("Cannot copy source pixels for baseline rectification.")
            : null;
        var boxes = new List<(int Left, int Top, int Right, int Bottom)>();
        var batch = neonOutput is null ? loaded.StartBatch() : NeonOpticalArchive.StartBatch(loaded, neonOutput,
            Path.GetFileName(imagePath), linetype, decoded.SourceChecksum.Digest, layoutSha256, boxes);
        List<object>? shiftedCrops = slopeManifest is null ? null : [];
        List<object>? rectifiedCrops = baselineManifest is null ? null : [];
        IReadOnlyList<RecognitionResult> results;
        try
        {
            foreach (var line in selected)
            {
                var geometry = linetype == "baselines" ? line.Baseline
                    : linetype == "bbox" ? line.Polygon
                    : line.Polygon.Count >= 3 ? line.Polygon : line.Baseline;
                if (geometry.Count < 2) continue;
                var points = geometry.Select(p => new SKPoint((float)p.X, (float)p.Y)).ToArray();
                var cropOptions = linetype != "baselines" && line.Polygon.Count >= 3 ? loaded.PolygonCrop : null;
                var authored = reviewed?.GetValueOrDefault(line.Id);
                if (authored?.Warp is { } warp)
                {
                    using var opticalCrop = SuppliedBaselineCropper.Extract(rgbaSource!, warp);
                    batch.Add(opticalCrop);
                    rectifiedCrops!.Add(new
                    {
                        sourceLineId = authored.SourceLineId,
                        outputRowIndex = boxes.Count,
                        transform = warp.Kind == SuppliedBaselineCropper.Method.Piecewise ? "piecewise" : "linear",
                        retryReason = authored.RetryReason,
                        sourceLeft = warp.SourceLeft,
                        rectifiedTop = warp.RectifiedTop,
                        width = warp.Width,
                        height = warp.Height,
                        cropSha256 = LineCropper.ChecksumOfBitmap(opticalCrop).Digest,
                        anchorX = warp.Kind == SuppliedBaselineCropper.Method.Linear ? (double?)warp.AnchorX : null,
                        slope = warp.Kind == SuppliedBaselineCropper.Method.Linear ? (double?)warp.Slope : null,
                        anchorY = warp.Kind == SuppliedBaselineCropper.Method.Piecewise ? (double?)warp.AnchorY : null,
                        knots = warp.Kind == SuppliedBaselineCropper.Method.Piecewise
                            ? warp.Knots.Select(point => new[] { point.X, point.Y }).ToArray() : null,
                    });
                }
                else
                {
                    var shifted = corrections is not null && corrections.TryGetValue(line.Id, out var correction)
                        ? LineSlopeCropper.TryExtract(decoded.Bitmap, points, correction) : null;
                    var extracted = shifted ?? LineCropper.Extract(decoded.Bitmap, points, cropOptions);
                    using var opticalCrop = extracted.Bitmap;
                    batch.Add(opticalCrop);
                    if (shifted is not null)
                        shiftedCrops!.Add(new { sourceLineId = pageSourceIds![line.Id], cropSha256 = shifted.DerivativeChecksum.Digest });
                    if (authored is not null)
                        rectifiedCrops!.Add(new
                        {
                            sourceLineId = authored.SourceLineId, outputRowIndex = boxes.Count, transform = "ordinary",
                            sourceLeft = extracted.AppliedCrop.Left, rectifiedTop = extracted.AppliedCrop.Top,
                            width = extracted.AppliedCrop.Width, height = extracted.AppliedCrop.Height,
                            cropSha256 = extracted.DerivativeChecksum.Digest,
                        });
                }
                boxes.Add((
                    (int)Math.Floor(points.Min(p => p.X)), (int)Math.Floor(points.Min(p => p.Y)),
                    (int)Math.Ceiling(points.Max(p => p.X)), (int)Math.Ceiling(points.Max(p => p.Y))));
            }

            results = batch.Complete();
        }
        catch when (neonOutput is not null)
        {
            try
            {
                var partial = NeonOpticalArchive.WritePartial(neonOutput, Path.GetFileName(imagePath), linetype,
                    batch, decoded.SourceChecksum.Digest, layoutSha256, boxes);
                if (partial is not null)
                    Console.Error.WriteLine($"Saved completed Neon batches to {partial}");
            }
            catch (Exception)
            {
                Console.Error.WriteLine("Could not save the completed Neon batches.");
            }
            throw;
        }
        var entries = results.Select((result, i) => new
        {
            bbox = new[] { boxes[i].Left, boxes[i].Top, boxes[i].Right, boxes[i].Bottom },
            text = result.Text,
        }).ToArray();
        var outputText = format == "json"
            ? SerializeImageOcr(new
            {
                type = "ocr",
                image = Path.GetFileName(imagePath),
                imageSha256 = decoded.SourceChecksum.Digest,
                linetype,
                lines = entries,
                newTestament = identifyNewTestament ? NewTestamentCommand.AnnotateOcr(entries.Select(entry => entry.text), newTestamentReference) : (System.Text.Json.JsonElement?)null,
                layoutSelection = ImageLayoutOptions.Receipt(layoutOptions, inputLines, selected.Count),
                neonUsage = args.Contains("--neon-usage") ? GeminiNeonRecognizer.ImageBatchUsage(batch) : null,
                localSlope = slopeManifest is null ? null : new { manifestSha256 = slopeManifest.Sha256, shiftedCrops },
                suppliedBaselineRectification = baselineManifest is null ? null : new
                {
                    recipe = SuppliedBaselineManifest.Recipe, sourcePageSha256 = layoutSha256,
                    manifestSha256 = baselineManifest.Sha256, authoredBy = baselineManifest.AuthoredBy,
                    generatedBy = baselineManifest.GeneratedBy,
                    retryPolicy = baselineManifest.GuardedRetry ? SuppliedBaselineManifest.RetryRecipe : null,
                    weightsSha256 = ((LineRecognitionPackage)loaded).CheckpointDigest, crops = rectifiedCrops,
                },
            }, loaded)
            : string.Join(Environment.NewLine, entries.Select(entry => entry.text)) + Environment.NewLine;
        if (neonOutput is not null)
            NeonOpticalArchive.WriteCompleted(neonOutput, outputText, batch, decoded.SourceChecksum.Digest, layoutSha256);
        else
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            if (!requiresNewOutput)
                File.WriteAllText(output, outputText);
            else
            {
                string temporary = Path.GetFullPath(output) + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, outputText);
                    File.Move(temporary, output);
                }
                finally { File.Delete(temporary); }
            }
        }
        Console.WriteLine($"recognized: {output} ({entries.Length} XML line(s), {format}, {linetype})");
        return 0;
    }

    private static int ImageDewarp(string[] args)
    {
        string? Flag(string name) =>
            Array.IndexOf(args, name) is var index && index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        var input = args[2];
        var output = args[3];
        if (ImageOutputPath(input, output) is not { } destination)
        {
            Console.Error.WriteLine("refusing to overwrite the source image; choose a different output path");
            return 1;
        }
        var targetHeight = Flag("--height") is { } heightText ? int.Parse(heightText) : 64;
        using var decoded = ImageDecoder.Decode(input);
        using var dewarped = LineDewarper.Dewarp(decoded.Bitmap, new LineDewarper.Options { TargetHeight = targetHeight });
        SavePng(dewarped, input, output, destination);
        Console.WriteLine($"dewarped: {output} ({dewarped.Width}x{dewarped.Height})");
        return 0;
    }

    private static LineRecognitionPackage LoadOcrPackage(string directory)
    {
        var package = OcrModelLoader.Load(directory);
        if (package.Attribution is { } credit) Console.Error.WriteLine(credit);
        return package;
    }

    private static readonly System.Text.Json.JsonSerializerOptions OcrJsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    internal static LayoutResult DetectSegmentLayout(SKBitmap page, bool guardedRecovery = false)
    {
        var primary = ProjectionProfileLayout.Detect(page);
        LayoutResult layout = primary;
        if (BodyProfileLineRecovery.HorizontalWritingArea(page) is { } area)
        {
            using var isolated = new SKBitmap();
            if (page.ExtractSubset(isolated, area))
            {
                var candidate = ProjectionProfileLayout.Detect(isolated);
                // Keep the full-width result only when isolation loses substantial
                // coverage; otherwise use the writing-area row bands and map them back
                // into the source frame. This mirrors LayoutService's guarded isolation.
                if (candidate.Lines.Count != 0 &&
                    !(primary.Lines.Count - candidate.Lines.Count >= 4 && candidate.Lines.Count < 0.85 * primary.Lines.Count))
                {
                    var shifted = candidate.Lines.Select(line => line with
                    {
                        Left = line.Left + area.Left,
                        Right = line.Right + area.Left,
                    }).ToArray();
                    layout = candidate with
                    {
                        Lines = shifted,
                        Method = $"{primary.Method}+{BodyProfileLineRecovery.WritingAreaIsolationMethod}",
                    };
                }
            }
        }
        if (guardedRecovery)
        {
            using var contrastPreview = LayoutContrast.HasSupportedPaperArea(page, out _)
                ? LayoutContrast.NormalizePreview(page) : null;
            var contrast = contrastPreview is null
                ? null
                : ProjectionProfileLayout.Detect(contrastPreview) with { Method = $"{nameof(ProjectionProfileLayout)}+{LayoutContrast.Method}" };
            var choice = GuardedLayoutChoice.Choose(page, layout, contrast,
                allowPaperGrid: true, allowContrast: contrast is not null);
            Console.Error.WriteLine($"layout recovery: {choice.Reason}");
            layout = choice.Layout;
        }
        return layout;
    }

    private const double GuardedConfidenceGainThreshold = .07;
    private const double GuardedPrimaryMeanConfidenceSkipThreshold = .95;

    private sealed record GuardedSegmentCandidate(
        string Name,
        LayoutResult Layout,
        LineSlopeCropper.Correction? Slope,
        List<(int Left, int Top, int Right, int Bottom, string Text, IReadOnlyList<GraphemeConfidence> Confidence)>? Entries = null,
        IOcrLineBatch? Batch = null,
        int SelectedCount = 0,
        double MeanConfidence = 0,
        double SumConfidence = 0,
        int GlyphCount = 0);

    private static List<(int Left, int Top, int Right, int Bottom, string Text, IReadOnlyList<GraphemeConfidence> Confidence)>
        RunSegmentCandidate(IOcrLineModel model, SKBitmap page, GuardedSegmentCandidate candidate, TargetLeafReadingOrder? layoutOptions,
            out IOcrLineBatch batch, out int selectedCount, out double meanConfidence, out double sumConfidence, out int glyphCount)
    {
        var selected = layoutOptions?.Apply(candidate.Layout.Lines, page.Width, page.Height,
            line => new(line.Left, line.Top, line.Bottom)) ?? candidate.Layout.Lines;
        selectedCount = selected.Count;
        batch = model.StartBatch();
        var entries = new List<(int Left, int Top, int Right, int Bottom, string Text, IReadOnlyList<GraphemeConfidence> Confidence)>();
        foreach (var line in selected)
        {
            var points = new[]
            {
                new SKPoint(line.Left, line.Top), new SKPoint(line.Right, line.Top),
                new SKPoint(line.Right, line.Bottom), new SKPoint(line.Left, line.Bottom),
            };
            var tilted = candidate.Slope is null ? null : LineSlopeCropper.TryExtract(page, points, candidate.Slope);
            var extracted = tilted ?? LineCropper.Extract(page, points);
            try
            {
                batch.Add(extracted.Bitmap);
            }
            finally
            {
                extracted.Bitmap.Dispose();
            }
        }
        var results = selected.Count == 0 ? [] : batch.Complete();
        double lineMeanSum = 0, confidenceSum = 0;
        int lineMeans = 0, glyphs = 0;
        for (int i = 0; i < results.Count; i++)
        {
            var line = selected[i];
            var result = results[i];
            var values = result.Graphemes.Where(g => !g.Confidence.IsNone).Select(g => g.Confidence.Value).ToArray();
            if (values.Length > 0)
            {
                lineMeanSum += values.Average();
                confidenceSum += values.Sum();
                lineMeans++;
                glyphs += values.Length;
            }
            entries.Add((line.Left, line.Top, line.Right, line.Bottom, result.Text, result.Graphemes));
        }
        meanConfidence = lineMeans == 0 ? 0 : lineMeanSum / lineMeans;
        sumConfidence = confidenceSum;
        glyphCount = glyphs;
        return entries;
    }

    private static (
        List<(int Left, int Top, int Right, int Bottom, string Text, IReadOnlyList<GraphemeConfidence> Confidence)> Entries,
        IOcrLineBatch Batch,
        object Receipt)
        RunGuardedSegmentOcr(SKBitmap page, IOcrLineModel model, TargetLeafReadingOrder? layoutOptions)
    {
        var baseline = DetectSegmentLayout(page);
        LayoutResult? contrastLayout = null;
        using var contrastPreview = LayoutContrast.HasSupportedPaperArea(page, out _)
            ? LayoutContrast.NormalizePreview(page) : null;
        if (contrastPreview is not null)
            contrastLayout = ProjectionProfileLayout.Detect(contrastPreview) with
            {
                Method = $"{nameof(ProjectionProfileLayout)}+{LayoutContrast.Method}"
            };
        var primaryChoice = GuardedLayoutChoice.Choose(page, baseline, contrastLayout,
            allowPaperGrid: true, allowContrast: contrastLayout is not null,
            unavailableReason: contrastLayout is null ? "contrast-unavailable-low-paper-support" : null);
        var candidates = new List<GuardedSegmentCandidate>
        {
            new("guarded-primary", primaryChoice.Layout, null),
        };
        if (contrastLayout is not null)
        {
            candidates.Add(new("contrast", contrastLayout, null));
            if (contrastPreview is not null)
            {
                var rectangles = contrastLayout.Lines.Select(line => new SKRectI(line.Left, line.Top, line.Right, line.Bottom)).ToArray();
                var grid = BodyProfileLineRecovery.ProposePaperSupportedGrid(contrastPreview, rectangles, out string gridReason);
                if (grid is not null)
                    candidates.Add(new($"contrast-grid:{gridReason}", GuardedLayoutChoice.ApplyPaperGrid(contrastLayout, grid), grid.Correction));
            }
        }

        var primary = candidates[0];
        primary = primary with
        {
            Entries = RunSegmentCandidate(model, page, primary, layoutOptions, out var primaryBatch, out int primarySelected,
                out double primaryMean, out double primarySum, out int primaryGlyphs),
            Batch = primaryBatch, SelectedCount = primarySelected,
            MeanConfidence = primaryMean, SumConfidence = primarySum, GlyphCount = primaryGlyphs
        };
        candidates[0] = primary;
        var chosen = primary;
        bool skipAlternates = primaryChoice.Reason.Contains("primary-block", StringComparison.Ordinal) ||
                              primary.MeanConfidence >= GuardedPrimaryMeanConfidenceSkipThreshold;
        double gainThreshold = GuardedConfidenceGainThreshold * primary.SumConfidence;
        if (!skipAlternates)
        {
            for (int i = 1; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (candidate.Layout.Lines.Select(line => (line.Left, line.Top, line.Right, line.Bottom))
                        .SequenceEqual(primary.Layout.Lines.Select(line => (line.Left, line.Top, line.Right, line.Bottom))))
                    continue;
                candidate = candidate with
                {
                    Entries = RunSegmentCandidate(model, page, candidate, layoutOptions, out var candidateBatch,
                        out int candidateSelected, out double candidateMean, out double candidateSum, out int candidateGlyphs),
                    Batch = candidateBatch, SelectedCount = candidateSelected,
                    MeanConfidence = candidateMean, SumConfidence = candidateSum, GlyphCount = candidateGlyphs
                };
                candidates[i] = candidate;
                if (candidate.SumConfidence > chosen.SumConfidence + gainThreshold)
                    chosen = candidate;
            }
        }
        string reason = chosen.Name == "guarded-primary"
            ? $"kept-primary:{primaryChoice.Reason}"
            : $"selected:{chosen.Name}";
        Console.Error.WriteLine($"layout recovery: {reason} (confidence sum {primary.SumConfidence:0.0}->{chosen.SumConfidence:0.0}, mean {primary.MeanConfidence:0.000}->{chosen.MeanConfidence:0.000})");
        var receipt = new
        {
            method = GuardedLayoutChoice.Method,
            chosen = chosen.Name,
            reason,
            primaryReason = primaryChoice.Reason,
            confidenceGainThreshold = GuardedConfidenceGainThreshold,
            candidates = candidates.Select(candidate => new
            {
                name = candidate.Name,
                lines = candidate.Entries is null ? candidate.Layout.Lines.Count : candidate.SelectedCount,
                meanConfidence = candidate.MeanConfidence,
                sumConfidence = candidate.SumConfidence,
                glyphs = candidate.GlyphCount,
                evaluated = candidate.Entries is not null,
            }).ToArray(),
        };
        return (chosen.Entries!, chosen.Batch!, receipt);
    }

    private static string SerializeImageOcr<T>(T data, IOcrLineModel model)
    {
        if (model is not LineRecognitionPackage { TrainingReceiptDigest: { } digest } local)
            return System.Text.Json.JsonSerializer.Serialize(data, OcrJsonOptions);

        var output = System.Text.Json.JsonSerializer.SerializeToNode(data, OcrJsonOptions)!.AsObject();
        output["recognition"] = System.Text.Json.JsonSerializer.SerializeToNode(new
        {
            model = local.ModelName,
            weightsSha256 = local.CheckpointDigest,
            trainingReceiptSha256 = digest,
            attribution = local.Attribution,
        }, OcrJsonOptions);
        return output.ToJsonString(OcrJsonOptions);
    }

    private static int ImageOcr(string[] args)
    {
        string? Flag(string name) =>
            Array.IndexOf(args, name) is var index && index >= 0 && index + 1 < args.Length ? args[index + 1] : null;

        var input = args[2];
        var output = args[3];
        if (Flag("--input-format") == "xml" || input.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            return ImageOcrXml(args);
        if (args.Contains("--neon-capture"))
            throw new ArgumentException("--neon-capture requires PAGE or ALTO input.");
        if (args.Contains(LocalSlopeManifest.Option))
            throw new ArgumentException("Local slope correction requires PAGE XML.");
        if (args.Contains(SuppliedBaselineManifest.Option) || args.Contains(SuppliedBaselineManifest.RetryOption))
            throw new ArgumentException("Reviewed baseline rectification requires PAGE XML.");
        var mode = Flag("--mode") ?? "segment";
        var (format, identifyNewTestament) = NewTestamentCommand.ReadOcrOptions(args, Flag("--format"));
        var newTestamentReference = identifyNewTestament ? NewTestamentCommand.ReadReference(args) : null;
        var layoutOptions = ImageLayoutOptions.Read(args);
        if (mode is not ("line" or "segment"))
            throw new ArgumentException($"Unsupported --mode '{mode}'; use line or segment.");
        if (mode == "line" && layoutOptions is not null)
            throw new ArgumentException("Page-layout options require segment OCR or PAGE/ALTO input.");
        if (format is not ("text" or "json" or "page" or "alto"))
            throw new ArgumentException($"Unsupported --format '{format}'; use text, json, page or alto.");
        if (SamePath(input, output))
        {
            Console.Error.WriteLine("refusing to overwrite the source image; choose a different output path");
            return 1;
        }

        using var tensorScope = TorchSharp.torch.NewDisposeScope();
        using var loaded = NeonOcrOptions.Open(args);
        using var decoded = ImageDecoder.Decode(input);
        var entries = new List<(int Left, int Top, int Right, int Bottom, string Text, IReadOnlyList<GraphemeConfidence> Confidence)>();
        object? layoutReceipt = null;
        object? recoveryReceipt = null;
        IOcrLineBatch batch;

        if (mode == "line")
        {
            batch = loaded.StartBatch();
            batch.Add(decoded.Bitmap);
            var result = batch.Complete()[0];
            entries.Add((0, 0, decoded.Bitmap.Width, decoded.Bitmap.Height, result.Text, result.Graphemes));
        }
        else
        {
            loaded.RequireStandardGeometry();
            if (args.Contains("--guarded-layout-recovery"))
            {
                var guarded = RunGuardedSegmentOcr(decoded.Bitmap, loaded, layoutOptions);
                entries.AddRange(guarded.Entries);
                batch = guarded.Batch;
                recoveryReceipt = guarded.Receipt;
            }
            else
            {
                var layout = DetectSegmentLayout(decoded.Bitmap);
                var selected = layoutOptions?.Apply(layout.Lines, decoded.Bitmap.Width, decoded.Bitmap.Height,
                    line => new(line.Left, line.Top, line.Bottom)) ?? layout.Lines;
                layoutReceipt = ImageLayoutOptions.Receipt(layoutOptions, layout.Lines.Count, selected.Count);
                batch = loaded.StartBatch();
                var boxes = new List<(int Left, int Top, int Right, int Bottom)>();
                foreach (var line in selected)
                {
                    var points = new[]
                    {
                        new SKPoint(line.Left, line.Top), new SKPoint(line.Right, line.Top),
                        new SKPoint(line.Right, line.Bottom), new SKPoint(line.Left, line.Bottom),
                    };
                    var extracted = LineCropper.Extract(decoded.Bitmap, points);
                    try
                    {
                        batch.Add(extracted.Bitmap);
                        boxes.Add((line.Left, line.Top, line.Right, line.Bottom));
                    }
                    finally
                    {
                        extracted.Bitmap.Dispose();
                    }
                }
                if (boxes.Count > 0)
                {
                    var results = batch.Complete();
                    for (int i = 0; i < boxes.Count; i++)
                        entries.Add((boxes[i].Left, boxes[i].Top, boxes[i].Right, boxes[i].Bottom,
                            results[i].Text, results[i].Graphemes));
                }
            }
        }

        var captureId = new EntityId(EntityKind.Capture, "image");
        var capture = new NativeCapture
        {
            Id = captureId,
            Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = decoded.SourceChecksum },
            ImageLocation = Path.GetFullPath(input),
            WidthPx = decoded.Bitmap.Width,
            HeightPx = decoded.Bitmap.Height,
        };
        var regionId = new EntityId(EntityKind.Region, "region0");
        var recognizedLines = new Dictionary<EntityId, string>();
        var surfaceLines = new List<NativeLine>();
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var lineId = new EntityId(EntityKind.Line, $"line{i:x4}");
            recognizedLines.Add(lineId, entry.Text);
            surfaceLines.Add(new NativeLine
            {
                Id = lineId,
                RegionId = regionId,
                FrameRef = captureId,
                Polygon =
                [
                    new PointD(entry.Left, entry.Top), new PointD(entry.Right, entry.Top),
                    new PointD(entry.Right, entry.Bottom), new PointD(entry.Left, entry.Bottom),
                ],
                Baseline = [new PointD(entry.Left, entry.Bottom), new PointD(entry.Right, entry.Bottom)],
            });
        }
        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "surface0"),
            Kind = "page",
            Captures = [capture],
            Regions =
            [
                new NativeRegion
                {
                    Id = regionId,
                    FrameRef = captureId,
                    Polygon =
                    [
                        new PointD(0, 0), new PointD(decoded.Bitmap.Width, 0),
                        new PointD(decoded.Bitmap.Width, decoded.Bitmap.Height), new PointD(0, decoded.Bitmap.Height),
                    ],
                    LayoutSource = LayoutSource.Automatic,
                    ReadingOrderIndex = 0,
                },
            ],
            Lines = surfaceLines,
        };

        var version = loaded.Version("package");
        var rawText = new RawRecognitionText(recognizedLines, $"{loaded.ModelName}@{version}",
            loaded.Attribution ?? $"LeviathanText OCR ({loaded.ModelName})");
        var content = format switch
        {
            "page" => PageXml.ExportRecognition(surface, capture, rawText),
            "alto" => AltoXml.ExportRecognition(surface, capture, rawText),
            "json" => SerializeImageOcr(new
            {
                type = "ocr",
                image = Path.GetFileName(input),
                imageSha256 = decoded.SourceChecksum.Digest,
                mode,
                lines = entries.Select(entry => new
                {
                    bbox = new[] { entry.Left, entry.Top, entry.Right, entry.Bottom },
                    text = entry.Text,
                }).ToArray(),
                newTestament = identifyNewTestament ? NewTestamentCommand.AnnotateOcr(entries.Select(entry => entry.Text), newTestamentReference) : (System.Text.Json.JsonElement?)null,
                layoutSelection = layoutReceipt,
                recoverySelection = recoveryReceipt,
                neonUsage = args.Contains("--neon-usage") ? GeminiNeonRecognizer.ImageBatchUsage(batch) : null,
            }, loaded),
            _ => string.Join(Environment.NewLine, entries.Select(entry => entry.Text)) + Environment.NewLine,
        };
        var directory = Path.GetDirectoryName(Path.GetFullPath(output));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(output, content);
        Console.WriteLine($"recognized: {output} ({entries.Count} line(s), {format}, {mode})");
        return 0;
    }

    private static int ImageSegment(string[] args)
    {
        string? Flag(string name) =>
            Array.IndexOf(args, name) is var index && index >= 0 && index + 1 < args.Length ? args[index + 1] : null;

        var input = args[2];
        var output = args[3];
        if (ImageOutputPath(input, output) is not { } destination)
        {
            Console.Error.WriteLine("refusing to overwrite the source image; choose a different output path");
            return 1;
        }

        var directionText = Flag("--direction") ?? "horizontal-lr";
        var direction = directionText switch
        {
            "horizontal-lr" or "ltr" => TextDirection.Ltr,
            "horizontal-rl" or "rtl" => TextDirection.Rtl,
            _ => throw new ArgumentException($"Unsupported --direction '{directionText}'; use horizontal-lr or horizontal-rl."),
        };
        var format = Flag("--format") ?? (Path.GetExtension(output).Equals(".json", StringComparison.OrdinalIgnoreCase) ? "json" : "page");
        if (format is not ("json" or "page" or "alto"))
            throw new ArgumentException($"Unsupported --format '{format}'; use json, page or alto.");

        using var decoded = ImageDecoder.Decode(input);
        var result = PageSegmentation.Segment(decoded.Bitmap, Path.GetFileName(input));
        var captureId = new EntityId(EntityKind.Capture, "image");
        var regionId = new EntityId(EntityKind.Region, "region0");
        var capture = new NativeCapture
        {
            Id = captureId,
            Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = decoded.SourceChecksum },
            ImageLocation = Path.GetFullPath(input),
            WidthPx = decoded.Bitmap.Width,
            HeightPx = decoded.Bitmap.Height,
        };
        var region = new NativeRegion
        {
            Id = regionId,
            FrameRef = captureId,
            Polygon =
            [
                new PointD(0, 0), new PointD(decoded.Bitmap.Width, 0),
                new PointD(decoded.Bitmap.Width, decoded.Bitmap.Height), new PointD(0, decoded.Bitmap.Height),
            ],
            LayoutSource = LayoutSource.Automatic,
            ReadingOrderIndex = 0,
            Direction = direction,
        };
        var lines = result.Lines.Select((line, index) => new NativeLine
        {
            Id = new EntityId(EntityKind.Line, $"line{index:x4}"),
            RegionId = regionId,
            FrameRef = captureId,
            Polygon =
            [
                new PointD(line.Left, line.Top), new PointD(line.Right, line.Top),
                new PointD(line.Right, line.Bottom), new PointD(line.Left, line.Bottom),
            ],
            Baseline = [new PointD(line.Left, line.Bottom), new PointD(line.Right, line.Bottom)],
            Direction = direction,
        }).ToList();
        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "surface0"),
            Kind = "page",
            Captures = [capture],
            Regions = [region],
            Lines = lines,
        };

        var content = format switch
        {
            "page" => PageXml.Export(surface, capture, []),
            "alto" => AltoXml.Export(surface, capture, []),
            _ => System.Text.Json.JsonSerializer.Serialize(new
            {
                type = result.Type,
                image = Path.GetFileName(input),
                width = decoded.Bitmap.Width,
                height = decoded.Bitmap.Height,
                text_direction = direction == TextDirection.Rtl ? "horizontal-rl" : "horizontal-lr",
                method = result.Method,
                parameters_hash = result.ParametersHash,
                lines = lines.Select(line => new
                {
                    id = line.Id.Suffix,
                    bbox = new[] { line.Polygon[0].X, line.Polygon[0].Y, line.Polygon[2].X, line.Polygon[2].Y },
                    baseline = line.Baseline.Select(p => new[] { p.X, p.Y }).ToArray(),
                }).ToArray(),
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }),
        };
        PublishImageOutput(input, output, destination, stream =>
        {
            using var writer = new StreamWriter(stream, leaveOpen: true);
            writer.Write(content);
        });
        Console.WriteLine($"segmented: {output} ({lines.Count} lines, {format}, {result.Method})");
        return 0;
    }

    private static bool SamePath(string first, string second) =>
        string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);

    private static string? ImageOutputPath(string input, string output)
    {
        if (SamePath(input, output)) return null;
        var destination = CanonicalImageEntry(output);
        if (IsObstructedFile(destination)) return null;

        var source = new FileInfo(CanonicalImageEntry(input));
        for (int hops = 0; source.LinkTarget is not null; hops++)
        {
            if (hops >= 40) throw new IOException("Too many symbolic links in the source image path.");
            var linked = source.ResolveLinkTarget(returnFinalTarget: false)
                ?? throw new IOException("Cannot resolve the source image link.");
            source = new FileInfo(CanonicalImageEntry(linked.FullName));
        }
        return SamePath(source.FullName, destination) ? null : destination;
    }

    private static string CanonicalImageEntry(string path)
    {
        var file = new FileInfo(Path.GetFullPath(path));
        return Path.Combine(ResolveRestoreDirectory(file.DirectoryName!), file.Name);
    }

    private static void SavePng(SKBitmap bitmap, string input, string output, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        PublishImageOutput(input, output, destination, data.SaveTo);
    }

    private static void PublishImageOutput(string input, string output, string destination, Action<Stream> write)
    {
        var parent = Path.GetDirectoryName(destination)!;
        var staged = Path.Combine(parent, $".lt-image-{Guid.NewGuid():N}.tmp");
        bool destinationExists = File.Exists(destination);
        bool owned = false;
        try
        {
            string? destinationDacl;
            using (var stream = CreateImageStage(staged, destination, destinationExists, out destinationDacl))
            {
                owned = true;
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            if (!string.Equals(ImageOutputPath(input, output), destination, StringComparison.Ordinal))
                throw new IOException("The image output path changed before publication.");
            if (OperatingSystem.IsWindows() && destinationExists)
            {
                var current = new FileInfo(destination).GetAccessControl(AccessControlSections.Access);
                if (!string.Equals(current.GetSecurityDescriptorSddlForm(AccessControlSections.Access), destinationDacl, StringComparison.Ordinal))
                    throw new IOException("The image output permissions changed before publication.");
                File.Replace(staged, destination, destinationBackupFileName: null, ignoreMetadataErrors: false);
            }
            else
            {
                // Replace the directory entry. A hard link can share the source
                // inode, which must never be opened for writing.
                File.Move(staged, destination, overwrite: destinationExists);
            }
            owned = false;
        }
        finally
        {
            if (owned) File.Delete(staged);
        }
    }

    private static FileStream CreateImageStage(string staged, string destination, bool destinationExists, out string? destinationDacl)
    {
        destinationDacl = null;
        if (OperatingSystem.IsWindows() && destinationExists)
        {
            var security = new FileInfo(destination).GetAccessControl(AccessControlSections.Access);
            destinationDacl = security.GetSecurityDescriptorSddlForm(AccessControlSections.Access);
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: true);
            return new FileInfo(staged).Create(FileMode.CreateNew, FileSystemRights.Write, FileShare.None,
                4096, FileOptions.None, security);
        }
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(staged, options);
    }

    private static (string StorePath, string[] Args) ExtractStore(string[] args)
    {
        string? storePath = null;
        var rest = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--store" && i + 1 < args.Length) { storePath = args[++i]; continue; }
            rest.Add(args[i]);
        }
        storePath ??= Environment.GetEnvironmentVariable("LEVIATHAN_STORE")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".leviathantext", "store.db");
        return (storePath, [.. rest]);
    }

    private static string Sha256File(string path) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

    private static int Help()
    {
        Console.WriteLine("""
            LeviathanText CLI (local; no web server required)

              leviathan [--store <path>] project new <name>
              leviathan benchmark vlm-validate <manifest.json> [--allow-provisional]
              leviathan benchmark vlm <manifest.json> --model <model-id> --out <new-dir> [--mode image-only|ocr-assisted] [--response-format plain-text|transcription-json-v1|nemotron-parse-v1] [--nemotron-runtime mlx-vlm|lm-studio] [--endpoint <loopback-/v1>] [--credential-env <name>] [--repetitions 3] [--allow-provisional]
              leviathan evaluate lines <dataset-dir> --package <model-dir> [--split dev|train] [--out <scores.csv>] [--case-sensitive]
              leviathan benchmark vlm-score <run-dir> --references <references.json> --out <new-report.json> [--case-sensitive]
              leviathan [--store <path>] backup <target-dir>
              leviathan [--store <path>] restore <backup-dir> [--into <store>] [--force]
              leviathan [--store <path>] project list
              leviathan image binarize <input-image> <output.png>
              leviathan image segment <input-image> <output> [--format json|page|alto] [--direction horizontal-lr|horizontal-rl]
              leviathan image ocr <input-image> <output> [--model gemini-4-neon | --package <model-package-dir>] [--mode line|segment] [--format text|json|page|alto]
              leviathan image segment-ocr <input-image> <output> [--model gemini-4-neon | --package <model-package-dir>] [--format text|json|page|alto]
              leviathan image edition-draft <ocr.json> <draft.json> [--lowercase] [--edition-profile welsby-john|bezae-sigma|bezae-sigma-latin-c] [--word-division [--fail-on-provider-error] | --word-division-file <proposals.json> | --local-word-division <model.json>]
              Add --neon-usage to Neon image OCR with --format json to include per-batch token usage.
              Add --new-testament to image OCR for JSON with a passage and possible variants.
              leviathan new-testament identify <greek-text-file> [--reference <verses.tsv> --reference-name <edition>]
              leviathan new-testament assist <ocr.json> <review.json> [--reference <verses.tsv> --reference-name <edition>]
              leviathan new-testament apply <ocr.json> <review.json> <assisted.json> [--reference <verses.tsv> --reference-name <edition>]
              leviathan image ocr <input.page.xml> <output> [--model gemini-4-neon | --package <model-package-dir>] [--image <page-image>] [--linetype auto|baselines|bbox] [--format text|json] [--neon-capture|--local-slope-manifest <file>|--rectify-supplied-baselines <file> [--guarded-baseline-retry]]
              For segment or XML OCR, add --target-leaf-right <fraction> and/or --header-top <fraction>.
              leviathan image dewarp <input-image> <output.png> [--height 64]
              leviathan [--store <path>] import page <projectId> <page.xml>
              leviathan [--store <path>] import dir <projectId> <page-xml-dir>
              leviathan [--store <path>] import iiif <projectId> <manifest.json> [--pages]
              leviathan [--store <path>] import pdf <projectId> <document.pdf> [--out <dir>] [--dpi 200] [--max-pages 500] [--text]
              leviathan migrate rebind-images <projectId> <old-root> <new-root> [--dry-run] [--relative-base <absolute-path>]
              leviathan migrate inventory <existing-tree> [--out <report.json|csv>] [--csv] [--limit N] [--no-hash]
              leviathan migrate import <existing-tree> <new-project-name> [--limit N] [--out <ledger.csv>] [--audit]
              leviathan validate tei <record.xml> [--schema <tei.xsd>] [--expect-schema-sha256 <hash>] [--strict]
              leviathan validate reviewed-dataset <reviewed-dataset.zip>
              leviathan [--store <path>] train lines <page-xml-dir|reviewed-dataset.zip> [--out <dir>] [--epochs N] [--profile-strict] [--initialize-from <native-package-dir>]
              leviathan layout compare <truth.xml> <prediction.xml> --metric vertical-iou|center-distance --threshold <value>
              leviathan [--store <path>] layout detect <projectId> <surfaceId> [--columns [--rtl-columns] [--normalize-layout-contrast] [[--check-three-columns [--recover-column-lines]] [--check-four-columns] [--recover-tilted-gutter]|--column-gutter X|--column-gutters X1,X2[,X3]]] [--max-pixels N] [--trim-horizontal-margins] [--isolate-writing-area] [--guarded-layout-recovery] [--model <pkg> [--alternate-model <pkg> [--alternate-on-fused-slope [--preserve-primary-rows]]] [--recover-fused-bands|--split-fused-lines [--recover-edge-lines [--recover-periodic-lines [--recover-first-line [--recover-body-lines]]]]]]
              leviathan [--store <path>] layout review-fused-lines <projectId> <surfaceId> [--max-pixels N]
              leviathan image recover-layout <learned.json> <projection.json> <output.json> [--guarded] [--allow-legacy-unverified-capture]
              leviathan image neon-preview <layout.page.xml> --image <photo> --archive <frozen-run-dir> [--batch-size N] [--provider google|opencode] [--reuse-batches]
              leviathan image neon-replay <layout.page.xml> <output.json> --image <photo> --archive <frozen-run-dir> --package <local-package> [--batch-size N] [--provider google|opencode] [--reuse-batches]
              leviathan image body-slope-manifest <layout.page.xml> <new-slope.json> --image <photo>
              leviathan image supplied-baseline-manifest <generated.page.xml> <new.json> --generated-by <tool/model> (--line <original-PAGE-id> ... | --all-lines) [--image <photo>]
              leviathan image supplied-baseline-manifest <reviewed.page.xml> <new.json> --authored-by <name> (--line <original-PAGE-id> ... | --reviewed-page) [--image <photo>]
              leviathan image recover-paper-body <layout.page.xml> <new-directory> --image <photo>
              leviathan image recover-isolated-body <layout.page.xml> <new-directory> --image <photo>
              leviathan image recover-dense-body <layout.page.xml> <new-directory> --image <photo>
              leviathan image recover-sloped-body <layout.page.xml> <new-directory> --image <photo> [--trim-facing-leaf|--paper-supported-grid [--normalize-layout-contrast]]
              leviathan [--store <path>] export diplomatic <projectId> <surfaceId>
              leviathan [--store <path>] export page <projectId> <surfaceId> [--standard-layout <filename> | --escriptorium <filename> --raw-model <identity>]
              leviathan [--store <path>] review packet <projectId> <out-dir> [--limit N] [--surface <surfaceId>]
              leviathan models configure-neon [--provider google|opencode] [--default] [--key-stdin]
              leviathan models install-nomikos [--models-dir <directory>] [--from <best.onnx>]
              leviathan models registry <index-url>
              leviathan models pull <index-url> <model-id> <target-dir> --allow-host <host> [--insecure-http]
              leviathan [--store <path>] review active <projectId> [--limit N] [--out <csv>]
              leviathan [--store <path>] review preview <projectId> <decisions.csv>
              leviathan [--store <path>] review apply <projectId> <decisions.csv> [--reviewer <id>]
              leviathan [--store <path>] project audit <projectId> [--json|--csv]
              leviathan [--store <path>] data audit-overlap <projectId> [--json|--csv]
              leviathan [--store <path>] import tei <projectId> <tei.xml> <image> [--kind <surfaceKind>] [--page <folio>] [--skip-duplicates]
              leviathan [--store <path>] export word-boundaries <projectId> [--out <csv>]
              leviathan [--store <path>] export crosswalk <projectId> [--lines|--fragments] [--out <csv>]
              leviathan [--store <path>] export edition-html <projectId> [--all] [--out <html>]
              leviathan [--store <path>] export edition-html <projectId> <surfaceId> [--out <html>]
              leviathan [--store <path>] export searchable-pdf <projectId> <surfaceId> <out.pdf>
              leviathan [--store <path>] export searchable-pdf <projectId> <out.pdf> --all
              leviathan [--store <path>] export tei <projectId> <surfaceId>
              leviathan [--store <path>] export alto <projectId> <surfaceId>
              leviathan [--store <path>] recognize surface <projectId> <surfaceId> [--model gemini-4-neon | --package <model-package-dir>]
              leviathan [--store <path>] recognize surface <projectId> <surfaceId> --neon-archive <local-dir> [--review-queue <new-path>]
              leviathan [--store <path>] recognize project <projectId> [--model gemini-4-neon | --package <model-package-dir>]

            Lossy exports print a loss report to stderr; nothing is silently flattened.
            Model packages are self-verifying (manifest + label hash + weights).
            """);
        return 0;
    }
}
