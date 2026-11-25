using System.Diagnostics;
using System.Text.Json;
using Xunit.Abstractions;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Infrastructure;
using WorkerProgram = LeviathanText.Worker.Program;

namespace LeviathanText.Worker.Tests;

/// <summary>Actual worker entry-point tests on generated stores/PAGE FIFO, never models or fitting.</summary>
public sealed class WorkerLeaseRenewalOptionsTests(ITestOutputHelper testOutput)
{
    [Theory]
    [InlineData("--lease-renewal-interval-ms", "500", "--once")]
    [InlineData("--lease-renewal", "--lease-renewal")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "0")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "-1")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "1.5")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "abc")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "30000")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "30001")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "2147483648")]
    [InlineData("--lease-renewal", "--lease-renewal-interval-ms", "500", "--lease-renewal-interval-ms", "500")]
    [InlineData("--lease-renewal", "--unknown")]
    public async Task Invalid_or_unenabled_interval_refuses_before_store_or_cache_creation(params string[] options)
    {
        using var fixture = new Fixture(); var result = await fixture.Run(options);
        Assert.Equal(2, result.ExitCode); Assert.Contains("Usage:", result.Error); Assert.DoesNotContain("polling", result.Output);
        Assert.Empty(Directory.GetFileSystemEntries(fixture.Root));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enabled_options_are_order_independent_and_keep_once_budget(bool intervalFirst)
    {
        using var fixture = new Fixture(); using var store = new LocalStore(fixture.Database);
        store.SaveJob(Job("a-first")); store.SaveJob(Job("b-pending"));
        var options = intervalFirst ? new[] { "--lease-renewal-interval-ms", "500", "--once", "--lease-renewal" }
            : ["--lease-renewal", "--once", "--lease-renewal-interval-ms", "500"];
        var result = await fixture.Run(options);
        Assert.True(result.ExitCode == 0, result.Error); Assert.Contains("lease-renewal", result.Error);
        Assert.Equal(JobStatus.Succeeded, store.LoadJob(new(EntityKind.Job, "a-first"))!.Status);
        Assert.Equal(JobStatus.Pending, store.LoadJob(new(EntityKind.Job, "b-pending"))!.Status);
        Assert.Empty(store.LoadJobsByStatus(JobStatus.Running));
    }

    [Fact]
    public async Task Enabled_default_interval_still_exits_when_once_has_no_job()
    {
        using var fixture = new Fixture(); var result = await fixture.Run("--lease-renewal", "--once");
        Assert.True(result.ExitCode == 0, result.Error); Assert.DoesNotContain("lease-renewal", result.Error);
        using var store = LocalStore.OpenExisting(fixture.Database, readOnly: true); Assert.Empty(store.LoadJobsByStatus(JobStatus.Running));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("29999")]
    public async Task Positive_interval_boundaries_are_accepted_before_an_empty_once_poll(string interval)
    {
        using var fixture = new Fixture(); var result = await fixture.Run("--lease-renewal-interval-ms", interval, "--lease-renewal", "--once");
        Assert.True(result.ExitCode == 0, result.Error); Assert.Equal("", result.Error);
        using var store = LocalStore.OpenExisting(fixture.Database, readOnly: true); Assert.Empty(store.LoadJobsByStatus(JobStatus.Running));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Actual_entrypoint_renews_only_when_enabled_and_drains_blocked_handler(bool enabled)
    {
        if (OperatingSystem.IsWindows()) return; // The FIFO/signal demonstration is POSIX-only.
        using var fixture = new Fixture(); using var observer = new LocalStore(fixture.Database);
        var project = new ProjectService(observer).Create("generated-renewal-cli");
        var source = Directory.CreateDirectory(Path.Combine(fixture.Root, "source")).FullName;
        var pipe = Path.Combine(source, "blocked.xml");
        using (var mkfifo = Command("mkfifo", pipe)) { await mkfifo.WaitForExitAsync(); Assert.Equal(0, mkfifo.ExitCode); }
        var import = Job("a-import") with { Type = ImportDirectoryHandler.JobType,
            Inputs = [new StageArtifact(project.Id, new Checksum { Algorithm = "page-xml-directory", Digest = "dir:" + source })] };
        observer.SaveJob(import); observer.SaveJob(Job("b-pending"));
        using var process = fixture.Start(enabled ? ["--lease-renewal", "--lease-renewal-interval-ms", "500", "--max-jobs", "2"] : ["--max-jobs", "2"]);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20)); Process? writer = null;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token); var errors = process.StandardError.ReadToEndAsync(deadline.Token);
            JobRecord? initial;
            while ((initial = observer.LoadJob(import.Id))?.Status != JobStatus.Running) await Task.Delay(10, deadline.Token);
            var lease = initial.Lease!; Assert.False(string.IsNullOrWhiteSpace(lease.ClaimId));
            if (enabled)
            {
                while (observer.LoadJob(import.Id)!.Lease!.LastHeartbeat <= lease.LastHeartbeat) await Task.Delay(10, deadline.Token);
            }
            else await Task.Delay(1200, deadline.Token);
            var during = observer.LoadJob(import.Id)!;
            testOutput.WriteLine(JsonSerializer.Serialize(new { enabled, initialLease = lease, observedLease = during.Lease, observedStatus = during.Status.ToString() }));
            Assert.Equal(JobStatus.Running, during.Status); Assert.Equal(lease.Worker, during.Lease!.Worker); Assert.Equal(lease.ClaimId, during.Lease.ClaimId);
            if (enabled) { Assert.True(during.Lease.LastHeartbeat > lease.LastHeartbeat); Assert.True(during.Lease.ExpiresAt > lease.ExpiresAt); }
            else { Assert.Equal(lease.LastHeartbeat, during.Lease.LastHeartbeat); Assert.Equal(lease.ExpiresAt, during.Lease.ExpiresAt); }
            using (var signal = Command("/bin/kill", "-TERM", process.Id.ToString())) { await signal.WaitForExitAsync(deadline.Token); Assert.Equal(0, signal.ExitCode); }
            await Task.Delay(100, deadline.Token); Assert.False(process.HasExited); // Signal drains this live publisher.
            writer = Command("/bin/sh", "-c", "cat > \"$1\"", "--", pipe);
            await writer.StandardInput.WriteAsync("""
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                  <Page imageFilename="generated.png" imageWidth="200" imageHeight="100"/>
                </PcGts>
                """);
            writer.StandardInput.Close(); await writer.WaitForExitAsync(deadline.Token); Assert.Equal(0, writer.ExitCode);
            await process.WaitForExitAsync(deadline.Token); Assert.Equal(0, process.ExitCode);
            Assert.Contains("a-import -> Succeeded", await output);
            if (enabled) Assert.Contains("lease-renewal", await errors); else Assert.Equal("", await errors);
            var final = observer.LoadJob(import.Id)!; Assert.Equal(JobStatus.Succeeded, final.Status); Assert.Null(final.Lease); Assert.Equal(0, final.RetriesUsed);
            Assert.Single(observer.LoadProject(project.Id)!.Objects); Assert.Equal(JobStatus.Pending, observer.LoadJob(new(EntityKind.Job, "b-pending"))!.Status);
            testOutput.WriteLine(JsonSerializer.Serialize(new { enabled, processExited = process.HasExited, process.ExitCode,
                finalStatus = final.Status.ToString(), finalLeaseAbsent = final.Lease is null, final.RetriesUsed,
                remainingPending = observer.LoadJobsByStatus(JobStatus.Pending).Count, objects = observer.LoadProject(project.Id)!.Objects.Count }));
        }
        finally { await Fixture.Stop(process); if (writer is not null) { await Fixture.Stop(writer); writer.Dispose(); } }
    }

    static JobRecord Job(string suffix) => new() { Id = new(EntityKind.Job, suffix), Type = "noop", Inputs = [],
        Owner = new AgentRef { Id = "generated", IsModel = false }, Status = JobStatus.Pending };
    static Process Command(string command, params string[] args)
    {
        var start = new ProcessStartInfo(command) { UseShellExecute = false, RedirectStandardInput = true };
        foreach (var arg in args) start.ArgumentList.Add(arg); return Process.Start(start)!;
    }
    sealed class Fixture : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("lt-worker-renewal-cli-").FullName;
        public string Database => Path.Combine(Root, "store.db");
        public Process Start(params string[] options)
        {
            var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
            { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.Environment["LEVIATHANTEXT_LAYOUT_MODEL_DIR"] = Path.Combine(Root, "no-models");
            foreach (var flag in new[] { "LEVIATHANTEXT_RUN_FITTING", "LEVIATHANTEXT_RUN_CORPUS", "LEVIATHANTEXT_RUN_LOCKED", "LEVIATHAN_OLLAMA_LIVE" }) start.Environment[flag] = "0";
            start.ArgumentList.Add(typeof(WorkerProgram).Assembly.Location); start.ArgumentList.Add("--store"); start.ArgumentList.Add(Database);
            foreach (var option in options) start.ArgumentList.Add(option);
            var process = Process.Start(start)!; process.StandardInput.Close(); return process;
        }
        public async Task<(int ExitCode, string Output, string Error)> Run(params string[] options)
        {
            using var process = Start(options); using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try { var output = process.StandardOutput.ReadToEndAsync(deadline.Token); var error = process.StandardError.ReadToEndAsync(deadline.Token);
                await process.WaitForExitAsync(deadline.Token); return (process.ExitCode, await output, await error); }
            finally { await Stop(process); }
        }
        public static async Task Stop(Process process) { if (!process.HasExited) process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
