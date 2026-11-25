using LeviathanText.Recognition;
using LeviathanText.Training;
using Xunit;

namespace LeviathanText.ML.Tests;

public sealed class ModelPackageMetadataAdmissionTests
{
    [Theory]
    [InlineData("model", true)]
    [InlineData("modèle.v2", true)]
    [InlineData("model..v2", true)]
    [InlineData(".", false)]
    [InlineData("..", false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData("name.", false)]
    [InlineData("name ", false)]
    [InlineData("name:other", false)]
    [InlineData("one/two", false)]
    [InlineData("one\\two", false)]
    public void Package_names_are_portable_single_components(string name, bool valid)
        => Assert.Equal(valid, ModelPackageLimits.IsPackageLocalName(name));

    [Fact]
    public void Package_file_preflight_accepts_regular_and_refuses_linked_and_dangling_entries()
    {
        using var fixture = new Fixture();
        var target = Path.Combine(fixture.Directory, "target.json");
        File.WriteAllText(target, "{}");
        var link = Path.Combine(fixture.Directory, "linked.json");
        File.CreateSymbolicLink(link, target);
        ModelPackageLimits.EnsurePackageFile(target, 2, "generated metadata");
        Assert.Throws<InvalidDataException>(() => ModelPackageLimits.EnsurePackageFile(link, 2, "generated metadata"));
        File.Delete(target);
        Assert.Throws<InvalidDataException>(() => ModelPackageLimits.EnsurePackageFile(link, 2, "generated metadata"));
    }

    [Fact]
    public void Linked_candidate_directory_is_refused_before_catalog_inspection()
    {
        using var fixture = new Fixture();
        var target = System.IO.Directory.CreateDirectory(Path.Combine(fixture.Directory, "target"));
        var link = Path.Combine(fixture.Directory, "linked");
        System.IO.Directory.CreateSymbolicLink(link, target.FullName);
        ModelPackageLimits.EnsurePackageDirectory(target.FullName);
        Assert.Throws<InvalidDataException>(() => ModelPackageLimits.EnsurePackageDirectory(link));
        Assert.Null(ModelPackageCatalog.Find(fixture.Directory, "linked"));
    }

    [Theory]
    [InlineData("model")]
    [InlineData("modèle.best.json.v2")]
    public void Catalog_lists_legacy_metadata_without_loading_weights(string name)
    {
        using var fixture = new Fixture();
        var directory = System.IO.Directory.CreateDirectory(Path.Combine(fixture.Directory, name)).FullName;
        var labels = new LabelSet(["α", "β"]);
        CheckpointStore.WriteMetadata(directory, name, new CheckpointMetadata
        {
            Epoch = 1,
            GlobalStep = 1,
            BestValidationCer = 0.5,
            LabelSetHash = CheckpointStore.LabelSetHash(labels),
            Labels = labels.Labels,
            ConfigHash = "generated",
            TorchVersion = "generated",
            CreatedAt = DateTimeOffset.UnixEpoch,
        }, ".best");
        File.WriteAllText(CheckpointStore.ModelPath(directory, name, ".best"), "inert stub");

        var listed = Assert.Single(ModelPackageCatalog.List(fixture.Directory));
        Assert.Equal(name, listed.Name);
        Assert.Equal(name, listed.ModelName);
        Assert.Equal(3, listed.NumClasses);
        Assert.Equal(listed, ModelPackageCatalog.Find(fixture.Directory, name));
    }

    private sealed class Fixture : IDisposable
    {
        public string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("lt-package-metadata-").FullName;

        public void Dispose() => System.IO.Directory.Delete(Directory, recursive: true);
    }
}
