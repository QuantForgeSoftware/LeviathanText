using System.Net;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Infrastructure;

namespace LeviathanText.Api.Tests;

public sealed partial class ExternalWorkerEventTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Oversized_persisted_snapshot_resyncs_over_http_and_rest_remains_exact(bool terminal, bool replayGap)
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        var id = new EntityId(EntityKind.Job, "generated-oversized-snapshot");
        var job = new JobRecord
        {
            Id = id, Type = "noop", Inputs = [],
            Owner = new AgentRef { Id = "generated", IsModel = false },
            Status = terminal ? JobStatus.Succeeded : JobStatus.Pending,
            IdempotencyKey = new string('x', 64 * 1024),
        };
        using (var writer = new LocalStore(factory.Database)) writer.SaveJob(job);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/jobs/{id}/events");
        if (replayGap) request.Headers.Add("Last-Event-ID", "100");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(deadline.Token));
        var item = await ReadEvent(reader, deadline.Token);
        Assert.Equal((JobEventBus.ResyncKind, string.Empty, true),
            (item.Kind, item.Id, item.Data.Length + "data: ".Length <= 64 * 1024));
        using var payload = JsonDocument.Parse(item.Data);
        Assert.Equal("snapshot_too_large", payload.RootElement.GetProperty("reason").GetString());
        Assert.Equal($"/api/v1/jobs/{id}", payload.RootElement.GetProperty("snapshotUrl").GetString());
        Assert.Equal("", await reader.ReadToEndAsync(deadline.Token));

        using var snapshot = await client.GetAsync($"/api/v1/jobs/{id}", deadline.Token);
        Assert.Equal(ContractJson.ToJson(job), await snapshot.Content.ReadAsStringAsync(deadline.Token));
    }

    [Fact]
    public async Task Slow_consumer_with_new_oversized_state_gets_only_the_oversized_fallback()
    {
        var id = new EntityId(EntityKind.Job, "generated-oversized-slow-consumer");
        var bus = new JobEventBus();
        var current = new JobRecord
        {
            Id = id, Type = "noop", Inputs = [],
            Owner = new AgentRef { Id = "generated", IsModel = false }, Status = JobStatus.Pending,
        };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var stream = JobEventStream.Read(bus, id, () => true, () => current,
            0, deadline.Token).GetAsyncEnumerator();
        Assert.True(await stream.MoveNextAsync());
        Assert.Equal("job.progress", stream.Current.EventType);
        for (int i = 0; i < 300; i++) bus.Publish(id, "probe", "generated");
        current = current with { IdempotencyKey = new string('x', 64 * 1024), Status = JobStatus.Succeeded };
        Assert.True(await stream.MoveNextAsync());
        Assert.Equal(JobEventBus.ResyncKind, stream.Current.EventType);
        Assert.Equal(string.Empty, stream.Current.EventId);
        Assert.Contains("snapshot_too_large", stream.Current.Data);
        Assert.False(await stream.MoveNextAsync());
        Assert.Equal(0, bus.InspectRetention().Subscribers);
    }

    [Fact]
    public async Task Scope_lost_during_oversized_observation_discloses_no_fallback()
    {
        var id = new EntityId(EntityKind.Job, "generated-revoked-snapshot");
        var bus = new JobEventBus();
        bool authorized = true;
        var job = new JobRecord
        {
            Id = id, Type = "noop", Inputs = [], IdempotencyKey = new string('x', 64 * 1024),
            Owner = new AgentRef { Id = "generated", IsModel = false }, Status = JobStatus.Pending,
        };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var stream = JobEventStream.Read(bus, id, () => authorized, () =>
        {
            authorized = false;
            return job;
        }, 0, deadline.Token).GetAsyncEnumerator();
        Assert.False(await stream.MoveNextAsync());
        Assert.Equal(0, bus.InspectRetention().Subscribers);
    }
}
