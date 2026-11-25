using System.Net;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class JobCancellationCommitAuthorizationTests
{
    private const string Key = "generated-job-cancel-key";
    private const string Membership = "LeviathanText:Auth:ProjectMembership";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Key_rotation_after_account_admission_refuses_job_cancel(bool running)
    {
        var directory = Directory.CreateTempSubdirectory("lt-job-cancel-admission-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            var barrier = new AdmissionBarrier();
            using var factory = new Factory(database, barrier);
            using var client = factory.CreateClient();
            using var store = new LocalStore(database);
            var account = store.CreateUser("generated-canceller", UserRole.Annotator, UserKeys.Hash(Key));
            var project = new EntityId(EntityKind.Collection, "generated-job-project");
            store.SaveProject(new NativeProject { Id = project, Name = "Generated job project", Objects = [] });
            store.AddProjectMember(project, account.Id);
            var bus = factory.Services.GetRequiredService<JobEventBus>();
            var enqueuer = new JobEnqueuer(store, bus, new ConfigurationBuilder().Build());
            var job = enqueuer.Enqueue("noop", new AgentRef { Id = "different-generated-owner", IsModel = false }, boundProjectId: project);
            if (running)
            {
                job = job with
                {
                    Status = JobStatus.Running,
                    Lease = new LeaseInfo { Worker = new(EntityKind.Job, "generated-worker"), ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(1) },
                };
                store.SaveJob(job);
            }
            var before = Row(database, job.Id);
            var entered = 0;
            barrier.OnMembershipRead = () =>
            {
                entered++;
                store.UpdateUserKey(account.Id, UserKeys.Hash("generated-new-job-key"));
            };
            client.DefaultRequestHeaders.Add("X-Api-Key", Key);
            using var response = await client.PostAsync($"/api/v1/jobs/{job.Id}/cancel", null);
            Assert.Equal(1, entered);
            var cancellationEvents = bus.Replay(job.Id, 0).Count(item => item.Kind == "job.cancelled");
            Assert.Equal((HttpStatusCode.Forbidden, 0, before), (response.StatusCode, cancellationEvents, Row(database, job.Id)));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Transaction_uses_current_membership_and_bound_project_precedence()
    {
        var directory = Directory.CreateTempSubdirectory("lt-cancel-scope-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(database);
            var key = UserKeys.Hash(Key);
            var actor = store.CreateUser("generated-canceller", UserRole.Reviewer, key);
            var bound = new EntityId(EntityKind.Collection, "generated-bound");
            var input = new EntityId(EntityKind.Collection, "generated-input");
            foreach (var id in new[] { bound, input })
                store.SaveProject(new NativeProject { Id = id, Name = id.ToString(), Objects = [] });
            store.AddProjectMember(input, actor.Id);
            var bus = new JobEventBus();
            var enqueuer = new JobEnqueuer(store, bus, new ConfigurationBuilder().Build());
            var owner = new AgentRef { Id = "different-owner", IsModel = false };
            var job = enqueuer.Enqueue("noop", owner, [new StageArtifact(input, new Checksum { Algorithm = "unavailable", Digest = "generated" })], boundProjectId: bound);
            var before = Row(database, job.Id);
            Assert.Throws<ProjectWriteAccessDeniedException>(() => enqueuer.CancelAuthorized(job.Id, actor.Id, key, true, false));
            Assert.Equal(before, Row(database, job.Id));
            Assert.DoesNotContain(bus.Replay(job.Id, 0), item => item.Kind == "job.cancelled");
            store.AddProjectMember(bound, actor.Id);
            Assert.Equal(JobStatus.Cancelled, enqueuer.CancelAuthorized(job.Id, actor.Id, key, true, false).Status);
            Assert.Equal(JobStatus.Cancelled, enqueuer.CancelAuthorized(job.Id, actor.Id, key, true, false).Status);
            Assert.Single(bus.Replay(job.Id, 0), item => item.Kind == "job.cancelled");
            store.RemoveProjectMember(bound, actor.Id);
            Assert.Throws<ProjectWriteAccessDeniedException>(() => enqueuer.CancelAuthorized(job.Id, actor.Id, key, true, false));
            var global = enqueuer.Enqueue("noop", owner);
            Assert.Equal(JobStatus.Cancelled, enqueuer.CancelAuthorized(global.Id, actor.Id, key, true, false).Status);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("unique", false)]
    [InlineData("missing", true)]
    [InlineData("ambiguous", true)]
    [InlineData("admin", false)]
    [InlineData("local", false)]
    [InlineData("bootstrap", false)]
    [InlineData("membership-disabled", false)]
    public void Legacy_indirect_scope_and_current_admission_modes_are_preserved(string mode, bool denied)
    {
        using var store = new LocalStore(":memory:");
        var key = UserKeys.Hash(Key);
        var account = mode is "local" or "bootstrap" ? null : store.CreateUser("generated-canceller",
            mode == "admin" ? UserRole.Admin : UserRole.Annotator, key);
        var id = new EntityId(EntityKind.Collection, "generated-first");
        var surface = new EntityId(EntityKind.Surface, "generated-surface");
        NativeProject Project(EntityId projectId) => new()
        {
            Id = projectId, Name = "Generated legacy scope",
            Objects = [new NativeObject { Id = new(EntityKind.PhysicalObject, "generated-object"), Surfaces =
                [new NativeSurface { Id = surface, Kind = "generated", Captures = [], Lines = [], Regions = [] }] }],
        };
        if (mode is "unique" or "ambiguous")
        {
            store.SaveProject(Project(id));
            store.AddProjectMember(id, account!.Id);
        }
        if (mode == "ambiguous")
            store.SaveProject(Project(new EntityId(EntityKind.Collection, "generated-second")));
        var bus = new JobEventBus();
        var enqueuer = new JobEnqueuer(store, bus, new ConfigurationBuilder().Build());
        var job = enqueuer.Enqueue("noop", new AgentRef { Id = "generated-other-owner", IsModel = false },
            [new StageArtifact(surface, new Checksum { Algorithm = "unavailable", Digest = "generated" })]);
        var bootstrap = mode == "bootstrap";
        var actor = bootstrap ? "usr-bootstrap" : account?.Id;
        JobRecord Cancel() => enqueuer.CancelAuthorized(job.Id, actor, account is null ? null : key,
            mode != "membership-disabled", bootstrap);
        if (denied)
        {
            Assert.Throws<ProjectWriteAccessDeniedException>(() => Cancel());
            Assert.Equal(JobStatus.Pending, store.LoadJob(job.Id)?.Status);
            Assert.DoesNotContain(bus.Replay(job.Id, 0), item => item.Kind == "job.cancelled");
        }
        else
        {
            Assert.Equal(JobStatus.Cancelled, Cancel().Status);
            Assert.Single(bus.Replay(job.Id, 0), item => item.Kind == "job.cancelled");
        }
    }

    private static (string Type, string Status, string? Key, int Retries, string Json) Row(string database, EntityId id)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Mode = SqliteOpenMode.ReadOnly }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT type, status, idempotency_key, retries, json FROM jobs WHERE id = $id";
        command.Parameters.AddWithValue("$id", id.ToString());
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        return (reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.GetInt32(3), reader.GetString(4));
    }

    private sealed class AdmissionBarrier : ConfigurationProvider, IConfigurationSource
    {
        public Action? OnMembershipRead;
        public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

        public override bool TryGet(string key, out string? value)
        {
            if (string.Equals(key, Membership, StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Exchange(ref OnMembershipRead, null)?.Invoke();
                value = "true";
                return true;
            }
            value = null;
            return false;
        }
    }

    private sealed class Factory(string database, AdmissionBarrier barrier) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", database);
            builder.ConfigureAppConfiguration((_, configuration) => configuration
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LeviathanText:Auth:ApiKey"] = "",
                    ["LeviathanText:Auth:ReadOnly"] = "false",
                }).Add(barrier));
        }
    }
}
