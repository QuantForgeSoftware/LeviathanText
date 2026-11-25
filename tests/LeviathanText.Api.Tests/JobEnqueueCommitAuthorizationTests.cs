using System.Net;
using System.Net.Http.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class JobEnqueueCommitAuthorizationTests
{
    private const string Key = "generated-job-enqueue-key";
    private const string Membership = "LeviathanText:Auth:ProjectMembership";

    [Theory]
    [InlineData("rotate")]
    [InlineData("orphan-project")]
    [InlineData("admin-downgrade")]
    public async Task Refused_enqueue_cannot_publish_job_or_event(string change)
    {
        var directory = Directory.CreateTempSubdirectory("lt-job-enqueue-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            var barrier = new AdmissionBarrier();
            using var factory = new Factory(database, barrier);
            using var client = factory.CreateClient();
            using var store = new LocalStore(database);
            var account = store.CreateUser("generated-enqueuer",
                change == "admin-downgrade" ? UserRole.Admin : UserRole.Annotator, UserKeys.Hash(Key));
            var project = new EntityId(EntityKind.Collection, "generated-job-project");
            if (change != "orphan-project")
                store.SaveProject(new NativeProject { Id = project, Name = "Generated job project", Objects = [] });
            store.AddProjectMember(project, account.Id);
            var bus = factory.Services.GetRequiredService<JobEventBus>();
            var entered = 0;
            if (change != "orphan-project")
                barrier.OnMembershipRead = () =>
                {
                    entered++;
                    if (change == "rotate")
                    {
                        store.UpdateUserKey(account.Id, UserKeys.Hash("generated-new-enqueue-key"));
                        return;
                    }
                    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString());
                    connection.Open();
                    using var command = connection.CreateCommand();
                    command.CommandText = "UPDATE users SET role = 'Reviewer' WHERE id = $id AND role = 'Admin'";
                    command.Parameters.AddWithValue("$id", account.Id);
                    Assert.Equal(1, command.ExecuteNonQuery());
                };
            client.DefaultRequestHeaders.Add("X-Api-Key", Key);
            using var response = await client.PostAsJsonAsync("/api/v1/jobs", new
            {
                type = change == "admin-downgrade" ? "import.dir" : "layout.project",
                projectId = project.ToString(), ownerId = "generated-untrusted-owner",
                sourceDirectory = directory.FullName, idempotencyKey = "generated-refused-key",
            });
            Assert.Equal(change == "orphan-project" ? 0 : 1, entered);
            var rows = store.LoadJobs();
            var events = rows.Sum(job => bus.Replay(job.Id, 0).Count(item => item.Kind == "job.created"));
            Assert.Equal((HttpStatusCode.Forbidden, 0, 0), (response.StatusCode, rows.Count, events));
            Assert.Null(store.FindJobByIdempotencyKey("generated-refused-key"));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public async Task Idempotent_replay_retains_owner_scope_and_precedes_priority_and_quota()
    {
        var directory = Directory.CreateTempSubdirectory("lt-job-enqueue-replay-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, new AdmissionBarrier());
            using var client = factory.CreateClient();
            using var store = new LocalStore(database);
            var account = store.CreateUser("generated-enqueuer", UserRole.Annotator, UserKeys.Hash(Key));
            const string otherKey = "generated-other-enqueuer-key";
            var other = store.CreateUser("generated-other-enqueuer", UserRole.Annotator, UserKeys.Hash(otherKey));
            var project = new EntityId(EntityKind.Collection, "generated-job-project");
            store.SaveProject(new NativeProject { Id = project, Name = "Generated job project", Objects = [] });
            store.AddProjectMember(project, account.Id);
            store.AddProjectMember(project, other.Id);
            client.DefaultRequestHeaders.Add("X-Api-Key", Key);
            async Task<HttpResponseMessage> Enqueue(string key, int priority = 0) =>
                await client.PostAsJsonAsync("/api/v1/jobs", new
                {
                    type = "layout.project", projectId = project.ToString(), ownerId = "generated-untrusted-owner",
                    idempotencyKey = key, priority,
                });
            using var created = await Enqueue("generated-replay-key");
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            var job = Assert.Single(store.LoadJobs());
            Assert.Equal(account.Id, job.Owner.Id);
            Assert.Equal(project, job.BoundProjectId);
            using var replay = await Enqueue("generated-replay-key", 101);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(await created.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
            using var overQuota = await Enqueue("generated-quota-key");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, overQuota.StatusCode);

            client.DefaultRequestHeaders.Remove("X-Api-Key");
            client.DefaultRequestHeaders.Add("X-Api-Key", otherKey);
            using var foreign = await Enqueue("generated-replay-key");
            Assert.Equal(HttpStatusCode.Conflict, foreign.StatusCode);
            client.DefaultRequestHeaders.Remove("X-Api-Key");
            client.DefaultRequestHeaders.Add("X-Api-Key", Key);
            store.RemoveProjectMember(project, account.Id);
            using var revoked = await Enqueue("generated-replay-key");
            Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
            Assert.Equal(job.Id, Assert.Single(store.LoadJobs()).Id);
            Assert.Single(factory.Services.GetRequiredService<JobEventBus>().Replay(job.Id, 0), item => item.Kind == "job.created");
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Concurrent_enqueue_keeps_one_quota_slot_and_one_created_event(bool sameKey)
    {
        var directory = Directory.CreateTempSubdirectory("lt-job-enqueue-concurrent-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, new AdmissionBarrier());
            using var client = factory.CreateClient();
            using var store = new LocalStore(database);
            var account = store.CreateUser("generated-enqueuer", UserRole.Annotator, UserKeys.Hash(Key));
            client.DefaultRequestHeaders.Add("X-Api-Key", Key);
            Task<HttpResponseMessage> Enqueue(string idempotencyKey) =>
                client.PostAsJsonAsync("/api/v1/jobs", new { type = "noop", ownerId = "ignored", idempotencyKey });
            var responses = await Task.WhenAll(Enqueue("generated-first"), Enqueue(sameKey ? "generated-first" : "generated-second"));
            using var first = responses[0];
            using var second = responses[1];
            Assert.Equal(sameKey ? 2 : 1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(sameKey ? 0 : 1, responses.Count(response => response.StatusCode == HttpStatusCode.UnprocessableEntity));
            var job = Assert.Single(store.LoadJobs());
            Assert.Null(job.BoundProjectId);
            Assert.Equal(account.Id, job.Owner.Id);
            Assert.Single(factory.Services.GetRequiredService<JobEventBus>().Replay(job.Id, 0), item => item.Kind == "job.created");
        }
        finally { directory.Delete(recursive: true); }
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
                    ["LeviathanText:Jobs:MaxActivePerOwner"] = "1",
                }).Add(barrier));
        }
    }
}
