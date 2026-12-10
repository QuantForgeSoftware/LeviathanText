using LeviathanText.Api;
using LeviathanText.AI;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Training;
using LeviathanText.Recognition;
using LeviathanText.Core.Unicode;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Core.Jobs;
using LeviathanText.Core.Revisions;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers().AddJsonOptions(options =>
{
    // Contract conventions become the MVC serializer settings.
    var contract = ContractJson.Options;
    options.JsonSerializerOptions.PropertyNamingPolicy = contract.PropertyNamingPolicy;
    options.JsonSerializerOptions.NumberHandling = contract.NumberHandling;
    foreach (var converter in contract.Converters)
        options.JsonSerializerOptions.Converters.Add(converter);
});

// Minimal-API endpoints bind and serialize with the SAME contract conventions
// (EntityId, ScalarRange, Confidence, string enums) — otherwise the two surfaces
// disagree on the wire format.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = ContractJson.Options.PropertyNamingPolicy;
    options.SerializerOptions.NumberHandling = ContractJson.Options.NumberHandling;
    foreach (var converter in ContractJson.Options.Converters)
        options.SerializerOptions.Converters.Add(converter);
});
builder.Services.AddSingleton(sp => new ApiStoreLifetime(
    sp.GetRequiredService<IConfiguration>()["LeviathanText:StorePath"] ?? "leviathan.db"));
builder.Services.AddScoped(sp => sp.GetRequiredService<ApiStoreLifetime>().OpenRequestStore());
builder.Services.AddScoped(sp => new RequestProjectStore(sp.GetRequiredService<LocalStore>()));
builder.Services.AddScoped<IProjectStore>(sp => sp.GetRequiredService<RequestProjectStore>());
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<InterchangeService>();
builder.Services.AddScoped<TranscriptionService>();
builder.Services.AddScoped<GeometryService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddSingleton<ICaptureDisplayService, CaptureDisplayService>();
builder.Services.AddScoped(sp =>
{
    var cache = builder.Configuration["LeviathanText:ImageCache"]
        ?? Path.Combine(Path.GetDirectoryName(builder.Configuration["LeviathanText:StorePath"] ?? "leviathan.db")!, "images");
    return new ImageResolver(sp.GetRequiredService<IProjectStore>(), cache);
});
builder.Services.AddScoped(sp => new LayoutService(sp.GetRequiredService<IProjectStore>(), sp.GetRequiredService<ImageResolver>()));
builder.Services.AddSingleton<LayoutModelRegistry>();
builder.Services.AddScoped(sp => new RecognitionPipeline(sp.GetRequiredService<IProjectStore>(), sp.GetRequiredService<ImageResolver>()));
builder.Services.AddSingleton<JobTable>();
builder.Services.AddSingleton<JobEventBus>();
builder.Services.AddScoped<JobEnqueuer>();
builder.Services.AddSingleton<RevisionChain>();
builder.Services.AddHttpClient();
// Registry redirects are followed explicitly, after checking every destination.
builder.Services.AddHttpClient("model-registry")
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton(sp =>
{
    var settings = builder.Configuration.GetSection("LeviathanText:AiProviders").GetChildren()
        .Select(s => s.Get<AiProviderSettings>()!)
        .Where(s => s is not null && s.ProviderId is not null);
    return new AiProviderRegistry(settings, new HttpClient(), new EnvironmentCredentialSource());
});
builder.Services.AddSingleton<BulkProposalAcceptanceService>();
builder.Services.AddScoped<NativeAiProposalService>();
builder.Services.AddScoped<NativeAiProjectResolver>();
builder.Services.AddScoped<PresenceService>(sp => new PresenceService(sp.GetRequiredService<LocalStore>()));
builder.Services.AddScoped(sp => new SessionService(
    sp.GetRequiredService<LocalStore>(),
    $"{Environment.MachineName}:{Environment.ProcessId}"));

var app = builder.Build();

// Map the contract error shape to HTTP semantics: unknown input 404, revision/anchor
// conflicts 409, rejected payload versions 422, everything else 422 or 500 as coded.
app.Use(async (context, next) =>
{
    try { await next(); }
    catch (LeviathanException ex)
    {
        var status = ex.Error.Code switch
        {
            ErrorCode.InputMissing => 404,
            ErrorCode.RevisionConflict or ErrorCode.StaleAnnotationAnchor => 409,
            ErrorCode.ChecksumMismatch or ErrorCode.FrameUnregistered or ErrorCode.ProfileVersionUnsupported
                or ErrorCode.SchemaVersionUnsupported or ErrorCode.LossyExportRequiredReport or ErrorCode.UnknownLabel
                or ErrorCode.ModelIncompatible or ErrorCode.StageContractViolation => 422,
            _ => 400,
        };
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(ContractJson.ToJson(ex.Error));
    }
    catch (FormatException)
    {
        // Malformed ids are a client error, not a server fault.
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(ContractJson.ToJson(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = context.Request.Path,
            Message = "Malformed identifier or value in the request.",
        }));
    }
});

// Optional static workspace hosting for packaged releases. The API keeps `/` as the
// service/version endpoint; Angular is served under WebPath (default `/ui`) with an SPA
// fallback for client routes. WebRoot is deliberately opt-in so a bare API does not
// accidentally expose a filesystem directory.
var webRoot = builder.Configuration["LeviathanText:WebRoot"];
var webPath = builder.Configuration["LeviathanText:WebPath"] ?? "/ui";
if (!string.IsNullOrWhiteSpace(webRoot) && Directory.Exists(webRoot))
{
    var fullRoot = Path.GetFullPath(webRoot);
    var provider = new PhysicalFileProvider(fullRoot);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider, RequestPath = webPath });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = provider, RequestPath = webPath });

    var indexPath = Path.Combine(fullRoot, "index.html");
    IResult ServeWebFile(string? path)
    {
        var relative = (path ?? string.Empty).TrimStart('/');
        var candidate = Path.GetFullPath(Path.Combine(fullRoot, relative));
        if (!candidate.Equals(fullRoot, StringComparison.Ordinal)
            && !candidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return Results.NotFound();
        if (Directory.Exists(candidate)) candidate = Path.Combine(candidate, "index.html");
        if (File.Exists(candidate))
        {
            var contentTypes = new FileExtensionContentTypeProvider();
            return Results.File(candidate,
                contentTypes.TryGetContentType(candidate, out var contentType) ? contentType : "application/octet-stream");
        }
        return Path.HasExtension(relative)
            ? Results.NotFound()
            : Results.File(indexPath, "text/html");
    }

    if (File.Exists(indexPath))
    {
        app.Use(async (context, next) =>
        {
            if ((!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
                || !context.Request.Path.StartsWithSegments(webPath))
            {
                await next();
                return;
            }

            var relative = context.Request.Path.Value![webPath.Length..];
            var result = ServeWebFile(relative);
            await result.ExecuteAsync(context);
        });
    }
}

// Shared-deployment guard (opt-in). Authentication is required when an admin bootstrap key
// or any user accounts exist. Roles: reader (read operations), annotator (mutations), reviewer
// (+ review decisions), admin (+ user management and project deletion). The configured key is
// an admin bootstrap credential; user keys are stored only as SHA-256 hashes. SSE clients may
// pass ?api_key= because EventSource cannot set headers. Without any credential the server is
// LOCAL-ONLY and logs a warning.
var authApiKey = builder.Configuration["LeviathanText:Auth:ApiKey"];
var authReadOnly = builder.Configuration.GetValue<bool>("LeviathanText:Auth:ReadOnly");
if (string.IsNullOrEmpty(authApiKey))
    app.Logger.LogWarning("no bootstrap API key configured; authentication applies only once user accounts exist");

app.Use(async (context, next) =>
{
    // Apply before authentication, including denied /me responses and aliases.
    if (PrincipalDescriptor.IsMePath(context.Request.Path)) PrincipalDescriptor.ApplyNoStore(context.Response);
    bool passageLookup = context.GetEndpoint()?.Metadata.GetMetadata<NewTestamentEndpoint.ReadOnlyLookup>() is not null;
    if (passageLookup) context.Response.Headers.CacheControl = "no-store";
    if (!context.Request.Path.StartsWithSegments("/api/v1"))
    {
        await next();
        return;
    }

    // Invitation acceptance is deliberately unauthenticated: the invitation token is the
    // credential. It creates a normal account and project membership once.
    if (HttpMethods.IsPost(context.Request.Method)
        && context.Request.Path.Equals("/api/v1/invites/accept", StringComparison.OrdinalIgnoreCase))
    {
        await next();
        return;
    }

    var store = context.RequestServices.GetRequiredService<LocalStore>();
    var hasUsers = store.HasUsers();
    if (string.IsNullOrEmpty(authApiKey) && !hasUsers)
    {
        // Local-only mode (no credentials configured).
        PrincipalDescriptor.MarkAdmission(context, PrincipalAdmissionMode.Local);
        await next();
        return;
    }

    var provided = context.Request.Headers.Authorization.ToString();
    if (provided.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        provided = provided["Bearer ".Length..].Trim();
    if (string.IsNullOrEmpty(provided))
        provided = context.Request.Headers["X-Api-Key"].ToString();
    if (string.IsNullOrEmpty(provided))
        provided = context.Request.Query["api_key"].ToString();

    UserAccount? principal = null;
    if (!string.IsNullOrEmpty(provided) && !string.IsNullOrEmpty(authApiKey)
        && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(provided),
            System.Text.Encoding.UTF8.GetBytes(authApiKey)))
    {
        principal = new UserAccount
        {
            Id = "usr-bootstrap",
            Name = "bootstrap-admin",
            Role = UserRole.Admin,
            CreatedAt = DateTimeOffset.MinValue,
        };
        PrincipalDescriptor.MarkAdmission(context, PrincipalAdmissionMode.Bootstrap);
    }
    else if (!string.IsNullOrEmpty(provided))
    {
        principal = store.FindUserByKeyHash(LeviathanText.Infrastructure.UserKeys.Hash(provided));
        if (principal is not null) PrincipalDescriptor.MarkAdmission(context, PrincipalAdmissionMode.Account);
    }

    if (principal is null)
    {
        store.AppendAuthAudit(new AuthAuditEntry
        {
            At = DateTimeOffset.UtcNow,
            Action = "unauthorized",
            Method = context.Request.Method,
            Path = context.Request.Path,
            Status = StatusCodes.Status401Unauthorized,
        });
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { code = "unauthorized", message = "Missing or invalid API key." });
        return;
    }

    bool readOnlyRequest = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || passageLookup;
    if (authReadOnly && !readOnlyRequest)
    {
        store.AppendAuthAudit(AuditOf(context, principal, "denied", StatusCodes.Status403Forbidden));
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { code = "read_only", message = "This deployment is read-only." });
        return;
    }

    var path = context.Request.Path.Value ?? string.Empty;
    bool adminOnly = IsAdminOnly(path, context.Request.Method);
    bool allowed;
    if (adminOnly)
    {
        allowed = principal.Role == UserRole.Admin;
    }
    else if (readOnlyRequest)
    {
        allowed = true;
    }
    else if (IsReviewDecision(context.Request.Method, path))
    {
        allowed = principal.Role is UserRole.Reviewer or UserRole.Admin;
    }
    else
    {
        allowed = principal.Role is UserRole.Annotator or UserRole.Reviewer or UserRole.Admin;
    }
    if (!allowed)
    {
        store.AppendAuthAudit(AuditOf(context, principal, "denied", StatusCodes.Status403Forbidden));
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { code = "forbidden", message = "This account lacks the required role." });
        return;
    }

    var membershipEnabled = context.RequestServices.GetRequiredService<IConfiguration>()
        .GetValue<bool>("LeviathanText:Auth:ProjectMembership");
    if (membershipEnabled && principal.Role != UserRole.Admin)
    {
        var scope = ProjectScopeForMembership(context, store);
        if (scope.Ambiguous || (scope.ProjectId is { } scoped && !store.IsProjectMember(scoped, principal.Id)))
        {
            store.AppendAuthAudit(AuditOf(context, principal, "denied", StatusCodes.Status403Forbidden));
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { code = "forbidden", message = "You are not a member of this project." });
            return;
        }
        if (scope.Indirect)
        {
            if (scope.ProjectId is not { } indirectProject)
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.InputMissing,
                    Scope = context.Request.Path.Value ?? "",
                    Message = "No project contains the requested entity.",
                });
            context.RequestServices.GetRequiredService<RequestProjectStore>().Bind(indirectProject);
        }
    }

    context.Items["user"] = principal;
    await next();
    if (!readOnlyRequest)
        store.AppendAuthAudit(AuditOf(context, principal,
            context.Response.StatusCode == StatusCodes.Status403Forbidden ? "denied" : "authenticated",
            context.Response.StatusCode));
});

static AuthAuditEntry AuditOf(HttpContext context, UserAccount principal, string action, int status) => new()
{
    At = DateTimeOffset.UtcNow,
    UserId = principal.Id,
    UserName = principal.Name,
    Role = principal.Role,
    Action = action,
    Method = context.Request.Method,
    Path = context.Request.Path,
    Status = status,
};

static bool IsReviewDecision(string method, string path) =>
    HttpMethods.IsPost(method) && path.TrimEnd('/').EndsWith("/review", StringComparison.OrdinalIgnoreCase);

static UserAccount PrincipalOf(HttpContext context) =>
    context.Items["user"] as UserAccount ?? new UserAccount
    {
        Id = "usr-local",
        Name = "local",
        Role = UserRole.Admin,
        CreatedAt = DateTimeOffset.MinValue,
    };

static bool IsAdminOnly(string path, string method) =>
    path.StartsWith("/api/v1/users", StringComparison.OrdinalIgnoreCase)
    || path.StartsWith("/api/v1/audit", StringComparison.OrdinalIgnoreCase)
    || path.Contains("/members", StringComparison.OrdinalIgnoreCase)
    || path.Contains("/invites", StringComparison.OrdinalIgnoreCase)
    || path.Contains("/models/registry", StringComparison.OrdinalIgnoreCase)
    || (HttpMethods.IsPost(method) && (IsHostFilesystemImport(path)
        || path.TrimEnd('/').EndsWith("/upload-iiif", StringComparison.OrdinalIgnoreCase)))
    || (HttpMethods.IsDelete(method) && path.StartsWith("/api/v1/projects/", StringComparison.OrdinalIgnoreCase));

// A project role authorizes project editing, not access to arbitrary paths on the host.
// Local mode still runs as administrator; shared deployments let administrators ingest
// host files and let project users work with the resulting documents and images.
static bool IsHostFilesystemImport(string path) =>
    path.TrimEnd('/').Split('/').Last().ToLowerInvariant() is
        "import-page" or "import-image" or "import-pdf" or "import-tei"
        or "import-epidoc" or "import-legacy" or "import-iiif";

static (EntityId? ProjectId, bool Indirect, bool Ambiguous) ProjectScopeForMembership(HttpContext context, LocalStore store)
{
    var segments = (context.Request.Path.Value ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (segments.Length < 4 || !segments[0].Equals("api", StringComparison.OrdinalIgnoreCase)
        || !segments[1].Equals("v1", StringComparison.OrdinalIgnoreCase))
        return default;

    var route = segments[2].ToLowerInvariant();
    if (route == "projects")
        return (EntityId.TryParse(segments[3], EntityKind.Collection, out var projectId) ? projectId : null, false, false);
    if (route == "jobs" && EntityId.TryParse(segments[3], EntityKind.Job, out var jobId)
        && store.LoadJob(jobId) is { } job)
        return ProjectScopeForJob(job, store);

    var kind = route switch
    {
        "lines" => EntityKind.Line,
        "surfaces" => EntityKind.Surface,
        "regions" => EntityKind.Region,
        "annotations" => EntityKind.Annotation,
        _ => (EntityKind?)null,
    };
    if (kind is not { } entityKind) return default;
    if (!EntityId.TryParse(segments[3], entityKind, out var entity)) return (null, true, false);
    var project = store.FindProjectForEntity(entity, out var ambiguous);
    return (project, true, ambiguous);
}

static (EntityId? ProjectId, bool Indirect, bool Ambiguous) ProjectScopeForJob(JobRecord job, LocalStore store)
{
    var scope = store.ResolveJobProject(job);
    return (scope.ProjectId, false, scope.Unresolved);
}

static bool CanAccessJob(JobRecord job, LocalStore store, UserAccount? principal, bool membershipEnabled)
{
    if (!membershipEnabled || principal is null || principal.Role == UserRole.Admin) return true;
    var scope = ProjectScopeForJob(job, store);
    return !scope.Ambiguous && (scope.ProjectId is not { } id || store.IsProjectMember(id, principal.Id));
}

app.MapControllers();

// Versioned REST (interchange-and-api.md §2). All bodies use the contract JSON conventions.
var api = app.MapGroup("/api/v1");

api.MapGet("projects", (ProjectService projects, LocalStore store, HttpContext http, IConfiguration configuration) =>
{
    var principal = http.Items["user"] as UserAccount;
    bool scope = configuration.GetValue<bool>("LeviathanText:Auth:ProjectMembership")
                 && principal is not null && principal.Role != UserRole.Admin;
    var rows = projects.List()
        .Where(p => !scope || store.IsProjectMember(p.Id, principal!.Id))
        .Select(p => new { id = p.Id.ToString(), name = p.Name });
    return Results.Ok(rows);
});

api.MapPost("projects", (ProjectService projects, LocalStore store, IConfiguration configuration, HttpContext http, [FromBody] CreateProjectRequest request) =>
{
    try
    {
        CaptureAccessPolicy.BindCreation(http, store, configuration);
        var project = projects.Create(request.Name, track: request.Track);
        return Results.Created($"/api/v1/projects/{project.Id}", new { id = project.Id.ToString(), name = project.Name });
    }
    catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
    {
        return WorkspaceWriteDenied();
    }
});

api.MapDelete("projects/{id}", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string id) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    try
    {
        CaptureAccessPolicy.BindAdminWrite(http, store, configuration, projectId);
        projects.Delete(projectId);
        return Results.NoContent();
    }
    catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
    {
        return WorkspaceWriteDenied();
    }
});

api.MapGet("surfaces/{surfaceId}/fragments", (ProjectService projects, string surfaceId) =>
{
    var surface = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = projects.LoadProjectForSurface(surface)
        ?? throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project.",
        });
    var obj = project.Objects.Single(o => o.Surfaces.Any(s => s.Id == surface));
    return Results.Ok(obj.Fragments.Where(f => f.SurfaceIds.Contains(surface)));
});

api.MapPost("surfaces/{surfaceId}/fragments", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string surfaceId,
    [FromBody] AddFragmentRequest request) =>
{
    var surface = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = projects.LoadProjectForSurface(surface)
        ?? throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project.",
        });
    var obj = project.Objects.Single(o => o.Surfaces.Any(s => s.Id == surface));
    var ids = request.SurfaceIds?.Select(value => EntityId.Parse(value, EntityKind.Surface)).ToList()
        ?? [surface];
    if (!ids.Contains(surface)) ids.Add(surface);
    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, fragment) = projects.AddFragment(project, obj.Id, request.ExternalRefs, request.Metadata, ids);
        return Results.Created($"/api/v1/surfaces/{surfaceId}/fragments/{fragment.Id}",
            new { id = fragment.Id.ToString(), surfaceIds = fragment.SurfaceIds.Select(s => s.ToString()) });
    });
});

api.MapGet("projects/{id}/objects/{objectId}/fragments", (ProjectService projects, string id, string objectId) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var obj = project.Objects.FirstOrDefault(o => o.Id == EntityId.Parse(objectId, EntityKind.PhysicalObject))
        ?? throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing, Scope = objectId, Message = "No such object in the project.",
        });
    return Results.Ok(obj.Fragments);
});

api.MapPost("projects/{id}/objects/{objectId}/fragments", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string id,
    string objectId, [FromBody] AddFragmentRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (updated, fragment) = projects.AddFragment(project,
            EntityId.Parse(objectId, EntityKind.PhysicalObject),
            request.ExternalRefs, request.Metadata,
            request.SurfaceIds?.Select(value => EntityId.Parse(value, EntityKind.Surface)).ToList());
        return Results.Created($"/api/v1/projects/{id}/objects/{objectId}/fragments/{fragment.Id}",
            new { id = fragment.Id.ToString(), surfaceIds = fragment.SurfaceIds.Select(s => s.ToString()), updated.Version });
    });
});

static bool HasUniqueWorkspaceIdentities(NativeProject project)
{
    var objects = new HashSet<EntityId>();
    var surfaces = new HashSet<EntityId>();
    var lines = new HashSet<EntityId>();
    var regions = new HashSet<EntityId>();
    var captures = new HashSet<EntityId>();
    foreach (var owner in project.Objects)
    {
        if (!objects.Add(owner.Id)) return false;
        foreach (var surface in owner.Surfaces)
        {
            if (!surfaces.Add(surface.Id)
                || !surface.Lines.All(line => lines.Add(line.Id))
                || !surface.Regions.All(region => regions.Add(region.Id))
                || !surface.Captures.All(capture => captures.Add(capture.Id)))
                return false;
        }
    }
    return true;
}

api.MapGet("projects/{id}", (ProjectService projects, HttpContext http, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    const string viewHeader = "X-Leviathan-Project-View";
    http.Response.Headers.Append("Vary", viewHeader);
    string view = http.Request.Headers[viewHeader].ToString();
    if (view.StartsWith("surface=", StringComparison.Ordinal))
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!EntityId.TryParse(view["surface=".Length..], EntityKind.Surface, out var surfaceId))
            return Results.BadRequest(new { message = "Use an exact surface ID for the surface view." });
        var matches = project.Objects.SelectMany(owner => owner.Surfaces.Select(surface => (owner, surface)))
            .Where(item => item.surface.Id == surfaceId).Take(2).ToArray();
        if (matches.Length == 0) return Results.NotFound();
        if (!HasUniqueWorkspaceIdentities(project))
            return Results.Conflict(new { message = "A workspace identity is ambiguous." });
        var (owner, surface) = matches[0];
        return Results.Json(new
        {
            project.Id, project.Name, project.Version,
            GntReference = NewTestamentEndpoint.Summarize(project.GntReference),
            RegisteredPageLayoutFilename = ProjectBundle.RegisteredPageLayoutFilename(project, surface.Id),
            Objects = new[] { new
            {
                owner.Id,
                SurfaceCount = owner.Surfaces.Count,
                Metadata = owner.Metadata.Where(pair => pair.Key == "page:sourceSha256")
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
                Surfaces = new[] { surface },
            } },
        }, ContractJson.Options);
    }
    if (view == "pages")
    {
        http.Response.Headers.CacheControl = "no-store";
        return Results.Json(new
        {
            project.Id,
            project.Name,
            project.Version,
            Objects = project.Objects.Select(obj => new
            {
                obj.Id,
                PageOrderEditable = ProjectPageOrdering.CanReorder(obj),
                PageOrderProtected = ProjectPageOrdering.HasPublisherOrder(obj),
                PagePresentationOrder = obj.PagePresentationOrder is null ? null
                    : ProjectPageOrdering.Pages(obj).Select(surface => surface.Id),
                Metadata = obj.Metadata.Where(pair => pair.Key == "pdf:browserFilename")
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
                Surfaces = obj.Surfaces.Select(surface => new
                {
                    surface.Id,
                    surface.Kind,
                    ExternalRefs = surface.ExternalRefs.Where(pair => pair.Key is InterchangeService.UploadFilenameRef
                        or "pdf:page" or InterchangeService.IiifCanvasLabelRef)
                        .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
                    Lines = surface.Lines.Select(line => new { line.Id }),
                    Regions = surface.Regions.Select(region => new { region.Id }),
                    Captures = surface.Captures.Select(capture => new
                    {
                        capture.Id, Frame = new { capture.Frame.ImageRef, capture.Frame.ImageChecksum },
                    }),
                }),
            }),
        }, ContractJson.Options);
    }
    return Results.Json(project, ContractJson.Options);
});

api.MapPost("projects/{id}/import-page", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string id, [FromBody] ImportPageRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));

    // Validate the path up front with an actionable 400 instead of a raw 500:
    // local imports take an absolute path (the web workspace will upload files instead).
    if (!Path.IsPathRooted(request.PageXmlPath) || !File.Exists(request.PageXmlPath))
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = request.PageXmlPath,
            Message = "Page XML path must be absolute and readable on the server host.",
        });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (imported, unsupported) = new InterchangeService(projects).ImportPage(project, request.PageXmlPath, request.Kind ?? "page");
        return Results.Ok(new
        {
            objectId = imported.Id.ToString(),
            surfaceId = imported.Surfaces[0].Id.ToString(),
            lineCount = imported.Surfaces[0].Lines.Count,
            unsupported,
        });
    }, requireAdmin: true);
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/diplomatic", (ProjectService projects, HttpContext http, string id, string surfaceId) =>
{
    http.Response.Headers.CacheControl = "no-store";
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var (text, report, rows) = new InterchangeService(projects).ExportDiplomaticWorkspace(project, EntityId.Parse(surfaceId, EntityKind.Surface));
    return Results.Ok(new { text, lossReport = report, rows });
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/captures/{captureId}/page-layout", (ProjectService projects,
    HttpContext http, string id, string surfaceId, string captureId, string frameRef, string imageFilename, string? rawModel,
    bool? requireRegisteredName) =>
{
    http.Response.Headers.CacheControl = "no-store";
    if (imageFilename.Length > 255)
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation, Scope = nameof(imageFilename),
            Message = "Use a registered image filename of up to 255 characters.",
        });
    bool machine = http.Request.Query.TryGetValue(nameof(rawModel), out var requestedModels);
    if (machine && (requestedModels.Count != 1 || string.IsNullOrWhiteSpace(rawModel)))
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation, Scope = nameof(rawModel),
            Message = "Select one stored model identity for the PAGE machine readings.",
        });

    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    try
    {
        var exchange = new InterchangeService(projects);
        var surface = EntityId.Parse(surfaceId, EntityKind.Surface);
        var capture = EntityId.Parse(captureId, EntityKind.Capture);
        var frame = EntityId.Parse(frameRef);
        if (requireRegisteredName == true && (machine || !HasUniqueWorkspaceIdentities(project)
            || ProjectBundle.RegisteredPageLayoutFilename(project, surface) != imageFilename))
            return Results.Json(new
            {
                code = "page_layout_filename_changed",
                message = "The registered image name changed or is ambiguous. Use the receiving image name for PAGE export.",
            }, statusCode: StatusCodes.Status412PreconditionFailed);
        var xml = machine ? exchange.ExportPageForEScriptorium(project, surface, imageFilename, rawModel!, capture, frame)
            : exchange.ExportStandardPageLayout(project, surface, imageFilename, capture, frame);
        return Results.Text(xml, "application/xml");
    }
    catch (ArgumentException ex) when (ex.ParamName == nameof(imageFilename))
    {
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation, Scope = nameof(imageFilename),
            Message = "Use the image filename registered in the receiving document, without a directory.",
        });
    }
    catch (InvalidDataException ex)
    {
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation, Scope = surfaceId, Message = ex.Message,
        });
    }
    catch (InvalidOperationException ex) when (machine)
    {
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation, Scope = surfaceId, Message = ex.Message,
        });
    }
    catch (System.Xml.XmlException) when (machine)
    {
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation, Scope = surfaceId,
            Message = "The archived original PAGE does not contain valid XML identifiers and geometry.",
        });
    }
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/alto", (ProjectService projects, string id, string surfaceId) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Text(
        new InterchangeService(projects).ExportAlto(project, EntityId.Parse(surfaceId, EntityKind.Surface)),
        "application/xml");
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/hocr", (ProjectService projects, string id, string surfaceId) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Text(
        new InterchangeService(projects).ExportHocr(project, EntityId.Parse(surfaceId, EntityKind.Surface)),
        "text/html");
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/abbyy", (ProjectService projects, string id, string surfaceId) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Text(
        new InterchangeService(projects).ExportAbbyy(project, EntityId.Parse(surfaceId, EntityKind.Surface)),
        "application/xml");
});

api.MapGet("projects/{id}/edition.html", (ProjectService projects, string id, bool? report) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var result = EditionHtml.ExportProject(project, project.Name);
    return report == true
        ? Results.Ok(new { html = result.Html, lossReport = result.Report })
        : Results.Text(result.Html, "text/html");
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/edition.html", (ProjectService projects,
    string id, string surfaceId, bool? report) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var result = EditionHtml.Export(project, EntityId.Parse(surfaceId, EntityKind.Surface),
        $"{project.Name} — {surfaceId}");
    return report == true
        ? Results.Ok(new { html = result.Html, lossReport = result.Report })
        : Results.Text(result.Html, "text/html");
});

api.MapGet("projects/{id}/searchable-pdf", (ProjectService projects, string id, bool? report) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var (pdf, lossReport) = new InterchangeService(projects)
        .ExportSearchablePdfProject(project, $"LeviathanText {project.Name}");
    return report == true
        ? Results.Ok(new { pdf = Convert.ToBase64String(pdf), lossReport })
        : Results.File(pdf, "application/pdf", $"{project.Id}.pdf", enableRangeProcessing: false);
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/searchable-pdf", (ProjectService projects,
    string id, string surfaceId, bool? report) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var (pdf, lossReport) = new InterchangeService(projects)
        .ExportSearchablePdf(project, EntityId.Parse(surfaceId, EntityKind.Surface));
    return report == true
        ? Results.Ok(new { pdf = Convert.ToBase64String(pdf), lossReport })
        : Results.File(pdf, "application/pdf", $"{surfaceId}.pdf", enableRangeProcessing: false);
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/tei", (ProjectService projects, string id, string surfaceId, bool? report) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var exported = new InterchangeService(projects)
        .ExportTeiWithReport(project, EntityId.Parse(surfaceId, EntityKind.Surface), $"LeviathanText export {surfaceId}");
    return report == true
        ? Results.Ok(new { xml = exported.Xml, lossReport = exported.Report })
        : Results.Text(exported.Xml, "application/xml");
});

api.MapPost("projects/{id}/upload-image", CaptureUploadEndpoint.Image);
api.MapPost("projects/{id}/upload-pdf", CaptureUploadEndpoint.Pdf);
api.MapPost("projects/{id}/upload-iiif", IiifUploadEndpoint.Upload);
api.MapPost("projects/{id}/upload-page-source-zip", PageSourceArchiveUploadEndpoint.Upload);
api.MapPost("projects/{id}/surfaces/{surfaceId}/captures/{captureId}/upload-page", CapturePageIntakeEndpoint.Upload);
api.MapGet("projects/{id}/surfaces/{surfaceId}/captures/{captureId}/upload-page", CapturePageIntakeEndpoint.Confirm);

api.MapPost("projects/{id}/import-image", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string id, [FromBody] ImportImageRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    if (!Path.IsPathRooted(request.ImagePath))
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = request.ImagePath,
            Message = "Image path must be absolute on the server host.",
        });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var imported = new InterchangeService(projects).ImportImage(project, request.ImagePath, request.Kind ?? "page");
        return Results.Ok(new
        {
            objectId = imported.Id.ToString(),
            surfaceId = imported.Surfaces[0].Id.ToString(),
            captureId = imported.Surfaces[0].Captures[0].Id.ToString(),
        });
    }, requireAdmin: true);
});

api.MapPost("projects/{id}/import-pdf", (ProjectService projects, string id, [FromBody] ImportPdfRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    if (!Path.IsPathRooted(request.PdfPath) || !File.Exists(request.PdfPath))
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = request.PdfPath,
            Message = "PDF path must be absolute and readable on the server host.",
        });

    var outputDirectory = request.OutputDirectory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".leviathantext", "pdf", project.Id.Suffix,
        $"{Path.GetFileNameWithoutExtension(request.PdfPath)}-{Guid.NewGuid().ToString("N")[..8]}");
    if (!Path.IsPathRooted(outputDirectory))
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = outputDirectory,
            Message = "PDF output directory must be absolute on the server host.",
        });

    var (imported, pages, warnings) = new InterchangeService(projects).ImportPdf(
        project, request.PdfPath, outputDirectory, request.Kind ?? "page",
        request.Dpi, request.MaxPages, request.ExtractText);
    return Results.Ok(new
    {
        objectId = imported.Id.ToString(),
        surfaceIds = imported.Surfaces.Select(s => s.Id.ToString()),
        pageCount = pages.Count,
        lineCount = imported.Surfaces.Sum(s => s.Lines.Count),
        outputDirectory,
        warnings,
    });
});

api.MapPost("projects/{id}/import-line-text", (ProjectService projects, IProjectStore store, HttpContext http,
    LocalStore localStore, IConfiguration configuration, string id, [FromBody] ImportLineTextRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    if (string.IsNullOrWhiteSpace(request.CsvText))
        throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = "csv", Message = "CSV text is empty." });

    return RunAuthorizedWorkspaceWrite(http, localStore, configuration, project.Id, () =>
    {
        var result = LineTextImport.Import(project, request.CsvText, request.Layer,
            string.IsNullOrWhiteSpace(request.AuthorId) ? "csv-import" : request.AuthorId,
            new TranscriptionService(store), store,
            error => error is CaptureAccessDeniedException or NativeAiAccessDeniedException);
        if (result.StoppedAtRow is { } stoppedAtRow)
        {
            if (result.Applied == 0) return WorkspaceWriteDenied();
            return Results.Ok(new
            {
                applied = result.Applied,
                skipped = result.Skipped,
                rows = result.Rows.Take(50),
                stopped = true,
                stopReason = "write_access_lost",
                stoppedAtRow,
                unattempted = result.Unattempted,
            });
        }
        return Results.Ok(new
        {
            applied = result.Applied,
            skipped = result.Skipped,
            rows = result.Rows.Take(50),
        });
    });
});

api.MapPost("projects/{id}/import-tei", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string id, [FromBody] ImportTeiRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var interchange = new InterchangeService(projects);
        if (request.SkipDuplicate && interchange.FindTeiDuplicate(project, File.ReadAllText(request.DocumentPath), request.Page) is { } duplicate)
        {
            return Results.Ok(new
            {
                skipped = true,
                objectId = duplicate.Id.ToString(),
                surfaceId = duplicate.Surfaces[0].Id.ToString(),
                lineCount = duplicate.Surfaces[0].Lines.Count,
                l2Count = duplicate.Surfaces[0].Revisions.Count(r => r.Layer == TextLayer.L2Editorial),
                attachments = duplicate.Attachments.Select(a => new { a.Id, a.Name, a.MediaType, a.Sha256, a.Role }),
                imageUrl = (string?)null,
                notes = Array.Empty<object>(),
            });
        }
        var (imported, notes, imageUrl) = interchange
            .ImportTei(project, request.DocumentPath, request.ImagePath, request.Kind ?? "page", request.Page);
        return Results.Ok(new
        {
            objectId = imported.Id.ToString(),
            surfaceId = imported.Surfaces[0].Id.ToString(),
            lineCount = imported.Surfaces[0].Lines.Count,
            l2Count = imported.Surfaces[0].Revisions.Count(r => r.Layer == TextLayer.L2Editorial),
            attachments = imported.Attachments.Select(a => new { a.Id, a.Name, a.MediaType, a.Sha256, a.Role }),
            imageUrl,
            notes,
        });
    }, requireAdmin: true);
});

api.MapGet("projects/{id}/overlap", (ProjectService projects, string id, string? format) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var overlaps = CorpusOverlap.Audit(project);
    return format?.Equals("csv", StringComparison.OrdinalIgnoreCase) == true
        ? Results.Text(CorpusOverlap.ToCsv(overlaps), "text/csv")
        : Results.Ok(overlaps);
});

api.MapGet("projects/{id}/integrity", (ProjectService projects, string id, string? format) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var issues = ProjectIntegrity.Audit(project);
    return format?.Equals("csv", StringComparison.OrdinalIgnoreCase) == true
        ? Results.Text(ProjectIntegrity.ToCsv(issues), "text/csv")
        : Results.Ok(issues);
});

api.MapGet("projects/{id}/word-boundaries", (ProjectService projects, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Text(WordBoundaryCsv.Export(project), "text/csv");
});

api.MapGet("projects/{id}/crosswalk", (ProjectService projects, string id, bool? lines, bool? fragments) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var csv = lines == true
        ? ProvenanceCrosswalk.ToLineCsv(ProvenanceCrosswalk.BuildLines(project))
        : fragments == true
            ? ProvenanceCrosswalk.ToFragmentCsv(ProvenanceCrosswalk.BuildFragments(project))
            : ProvenanceCrosswalk.ToCsv(ProvenanceCrosswalk.Build(project));
    return Results.Text(csv, "text/csv");
});

api.MapGet("projects/{id}/attachments/{attachmentId}", (ProjectService projects, string id, string attachmentId) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var attachment = project.Objects
        .SelectMany(o => o.Attachments)
        .FirstOrDefault(a => string.Equals(a.Id, attachmentId, StringComparison.Ordinal))
        ?? throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = attachmentId,
            Message = "No such attachment in the project.",
        });
    return Results.File(System.Text.Encoding.UTF8.GetBytes(attachment.Content),
        attachment.MediaType, attachment.Name);
});

api.MapPost("projects/{id}/import-epidoc", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string id, [FromBody] ImportEpiDocRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (imported, notes, imageUrl) = new InterchangeService(projects)
            .ImportEpiDoc(project, request.DocumentPath, request.ImagePath, request.Kind ?? "inscription-face");
        return Results.Ok(new
        {
            objectId = imported.Id.ToString(),
            surfaceId = imported.Surfaces[0].Id.ToString(),
            lineCount = imported.Surfaces[0].Lines.Count,
            imageUrl,
            notes,
        });
    }, requireAdmin: true);
});

api.MapPost("surfaces/{surfaceId}/presence", (ProjectService projects, PresenceService presence,
    SessionService sessions, HttpContext http, string surfaceId, [FromBody] PresenceRequest request) =>
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    _ = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });
    // With a session the editor identity comes from the authenticated principal, not from a
    // client-chosen string; the legacy editorId path remains for local/advisory use.
    var editorId = string.IsNullOrWhiteSpace(request.SessionId)
        ? request.EditorId
        : sessions.Heartbeat(PrincipalOf(http), request.SessionId, 15).UserName;
    return Results.Ok(new { editors = presence.Touch(surfaceEntityId, editorId), editor = editorId });
});

api.MapGet("surfaces/{surfaceId}/presence", (ProjectService projects, PresenceService presence, string surfaceId) =>
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    _ = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });
    return Results.Ok(new { editors = presence.List(surfaceEntityId) });
});

// Server-issued editing sessions: a shared, TTL-bounded coordination registry. These are
// advisory; every request is still authenticated on its own.
api.MapPost("sessions", (SessionService sessions, ProjectService projects, HttpContext http,
    [FromBody] CreateSessionRequest request) =>
{
    var user = PrincipalOf(http);
    var surfaceId = string.IsNullOrWhiteSpace(request.SurfaceId)
        ? (EntityId?)null
        : EntityId.Parse(request.SurfaceId, EntityKind.Surface);
    if (surfaceId is { } surface)
        _ = projects.LoadProjectForSurface(surface)
            ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surface.ToString(), Message = "Surface not found in any project." });
    var session = sessions.Create(user, surfaceId, request.TtlMinutes ?? 15);
    return Results.Ok(new { session.Id, session.NodeId, session.SurfaceId, session.CreatedAt, session.ExpiresAt });
});

api.MapPost("sessions/{sessionId}/heartbeat", (SessionService sessions, HttpContext http,
    string sessionId, [FromBody] HeartbeatSessionRequest? request) =>
{
    var session = sessions.Heartbeat(PrincipalOf(http), sessionId, request?.TtlMinutes ?? 15);
    return Results.Ok(new { session.Id, session.LastSeenAt, session.ExpiresAt });
});

api.MapDelete("sessions/{sessionId}", (SessionService sessions, HttpContext http, string sessionId) =>
    Results.Ok(new { revoked = sessions.Revoke(PrincipalOf(http), sessionId) }));

api.MapGet("sessions", (SessionService sessions, HttpContext http, string? surfaceId) =>
{
    var surface = string.IsNullOrWhiteSpace(surfaceId)
        ? (EntityId?)null
        : EntityId.Parse(surfaceId, EntityKind.Surface);
    return Results.Ok(sessions.List(PrincipalOf(http), surface));
});

api.MapGet("surfaces/{surfaceId}/sessions", (SessionService sessions, ProjectService projects,
    HttpContext http, string surfaceId) =>
{
    var surface = EntityId.Parse(surfaceId, EntityKind.Surface);
    _ = projects.LoadProjectForSurface(surface)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });
    return Results.Ok(sessions.List(PrincipalOf(http), surface));
});

api.MapDelete("surfaces/{surfaceId}/presence/{editorId}", (PresenceService presence, string surfaceId, string editorId) =>
    Results.Ok(new { editors = presence.Leave(EntityId.Parse(surfaceId, EntityKind.Surface), editorId) }));

api.MapGet("surfaces/{surfaceId}/unplaced-lines", (ProjectService projects, string surfaceId) =>
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });
    var unplaced = new InterchangeService(projects).UnplacedLines(project, surfaceEntityId);
    return Results.Ok(unplaced.Select((entry, index) => new
    {
        lineId = entry.Line.Id.ToString(),
        order = index,
        referenceText = entry.ReferenceText,
    }));
});

api.MapPost("projects/{id}/import-legacy", (ProjectService projects, HttpContext http, LocalStore store, IConfiguration configuration, string id, [FromBody] ImportLegacyRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    if (!Path.IsPathRooted(request.DocumentPath) || !Path.IsPathRooted(request.ImagePath))
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = "import-legacy",
            Message = "Document and image paths must be absolute on the server host.",
        });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (imported, unsupported) = new InterchangeService(projects)
            .ImportLegacyLayout(project, request.DocumentPath, request.ImagePath, request.Format, request.Kind ?? "page");
        return Results.Ok(new
        {
            objectId = imported.Id.ToString(),
            surfaceId = imported.Surfaces[0].Id.ToString(),
            lineCount = imported.Surfaces[0].Lines.Count,
            unsupported,
        });
    }, requireAdmin: true);
});

api.MapPost("projects/{id}/import-iiif", (ProjectService projects, HttpContext http, LocalStore store,
    IConfiguration configuration, string id, [FromBody] ImportIiifRequest request) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    if (!Path.IsPathRooted(request.ManifestPath) || !File.Exists(request.ManifestPath))
        return Results.BadRequest(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = request.ManifestPath,
            Message = "Manifest path must be absolute and readable on the server host.",
        });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (imported, manifest, warnings) =
            new InterchangeService(projects).ImportIiif(project, request.ManifestPath, request.ManuscriptPages);
        if (request.ManuscriptPages)
            return Results.Ok(new
            {
                objectId = imported.Id.ToString(),
                surfaceIds = imported.Surfaces.Select(surface => surface.Id.ToString()),
                captureCount = imported.Surfaces.Sum(surface => surface.Captures.Count),
                manifestLabel = manifest.ManifestLabel,
                rights = manifest.RightsStatement,
                rightsUri = manifest.RightsUri,
                warnings,
            });
        return Results.Ok(new
        {
            objectId = imported.Id.ToString(),
            surfaceId = imported.Surfaces[0].Id.ToString(),
            captureCount = imported.Surfaces[0].Captures.Count,
            manifestLabel = manifest.ManifestLabel,
            rights = manifest.RightsStatement,
            warnings,
        });
    }, requireAdmin: true);
});

api.MapPut("lines/{lineId}/geometry", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, [FromBody] LineGeometryRequest request) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, line) = geometry.SetLineGeometry(project, lineEntityId, request.Polygon, request.Baseline,
            MutationAttribution.Actor(http, request.AuthorId), request.ExpectedGeometry);
        return Results.Ok(new
        {
            lineId = line.Id.ToString(),
            polygon = line.Polygon,
            baseline = line.Baseline,
        });
    });
});

api.MapPut("lines/{lineId}/orientation", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, [FromBody] OrientationRequest request) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, line) = geometry.SetLineOrientation(project, lineEntityId,
            request.Direction, request.Script, MutationAttribution.Actor(http, request.AuthorId));
        return Results.Ok(new { lineId = line.Id.ToString(), direction = line.Direction, script = line.Script });
    });
});

api.MapPut("regions/{regionId}/orientation", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string regionId, [FromBody] OrientationRequest request) =>
{
    var regionEntityId = EntityId.Parse(regionId, EntityKind.Region);
    var project = projects.LoadProjectForRegion(regionEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = regionId, Message = "Region not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, region) = geometry.SetRegionOrientation(project, regionEntityId,
            request.Direction, request.Script, MutationAttribution.Actor(http, request.AuthorId));
        return Results.Ok(new { regionId = region.Id.ToString(), direction = region.Direction, script = region.Script });
    });
});

api.MapPost("surfaces/{surfaceId}/lines", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string surfaceId, [FromBody] AddLineRequest request) =>
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, line) = geometry.AddLine(project, surfaceEntityId, request.Polygon, request.Baseline,
            request.RegionId, MutationAttribution.Actor(http, request.AuthorId));
        return Results.Created($"/api/v1/lines/{line.Id}", new
        {
            lineId = line.Id.ToString(),
            regionId = line.RegionId.ToString(),
            polygon = line.Polygon,
            baseline = line.Baseline,
        });
    });
});

api.MapPost("lines/{lineId}/split", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, [FromBody] SplitLineRequest request) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, top, bottom) = geometry.SplitLine(project, lineEntityId, request.Y, MutationAttribution.Actor(http, request.AuthorId));
        return Results.Ok(new { topLineId = top.Id.ToString(), bottomLineId = bottom.Id.ToString() });
    });
});

api.MapPost("lines/{lineId}/merge", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, [FromBody] MergeLinesRequest request) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, merged) = geometry.MergeLines(project, lineEntityId,
            EntityId.Parse(request.OtherLineId, EntityKind.Line), MutationAttribution.Actor(http, request.AuthorId));
        return Results.Ok(new { lineId = merged.Id.ToString() });
    });
});

api.MapDelete("lines/{lineId}", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, string? author) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        geometry.DeleteLine(project, lineEntityId, MutationAttribution.Actor(http, author));
        return Results.NoContent();
    });
});

api.MapGet("surfaces/{surfaceId}/geometry-history", (ProjectService projects, string surfaceId) =>
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });
    var surface = project.Objects.SelectMany(o => o.Surfaces).Single(s => s.Id == surfaceEntityId);
    return Results.Ok(surface.GeometryEdits);
});

api.MapPost("surfaces/{surfaceId}/geometry-history/{editId}/restore", (ProjectService projects,
    GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string surfaceId, string editId, [FromBody] RestoreGeometryRequest? request) =>
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, surface, edit) = geometry.RestoreLineGeometry(project, surfaceEntityId, editId,
            MutationAttribution.Actor(http, request?.AuthorId));
        return Results.Ok(new
        {
            editId = edit.Id,
            surfaceId = surface.Id.ToString(),
            lineId = edit.LineId?.ToString(),
        });
    });
});

api.MapPut("surfaces/{surfaceId}/reading-order", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string surfaceId, [FromBody] ReadingOrderRequest request) =>
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, surface) = geometry.SetReadingOrder(project, surfaceEntityId, request.RegionIds,
            MutationAttribution.Actor(http, request.AuthorId), request.ExpectedRegionIds);
        return Results.Ok(new
        {
            surfaceId = surface.Id.ToString(),
            order = surface.Regions.OrderBy(r => r.ReadingOrderIndex).Select(r => r.Id.ToString()),
        });
    });
});

api.MapGet("projects/{id}/annotations.csv", (ProjectService projects, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Text(AnnotationCsv.Export(project), "text/csv");
});

api.MapGet("projects/{id}/lines.csv", (ProjectService projects, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Text(LineCsv.Export(project), "text/csv");
});

api.MapGet("projects/{id}/bundle", (ProjectService projects, string id, bool? images) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var workspace = Directory.CreateTempSubdirectory("leviathantext-bundle-");
    try
    {
        var path = Path.Combine(workspace.FullName, "bundle.zip");
        ProjectBundle.Export(project, path, images == true);
        return Results.File(File.ReadAllBytes(path), "application/zip", $"{project.Id}.zip");
    }
    finally { workspace.Delete(recursive: true); }
});
api.MapGet("projects/{id}/page-layout.zip", SelectedPageLayoutEndpoint.Download);
api.MapGet("projects/{id}/page-source-layout.zip", SelectedPageLayoutEndpoint.DownloadWithSources);
api.MapPut("projects/{id}/objects/{objectId}/page-order", ObjectPageOrderEndpoint.Move);

// Model packages are discovered under one configured directory; clients name a package,
// never a path. Listing is read-only and verifies package shape.
string ModelsRoot(IConfiguration configuration) =>
    configuration["LeviathanText:Models:Directory"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".leviathantext", "models");

RegistryTrustPolicy RegistryPolicy(IConfiguration configuration)
{
    var hosts = (configuration["LeviathanText:Models:RegistryAllowHosts"] ?? "")
        .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
    return new RegistryTrustPolicy(hosts,
        RequireHttps: configuration.GetValue("LeviathanText:Models:RegistryRequireHttps", true));
}

static Uri RegistryUri(string? value)
{
    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = value ?? "",
            Message = "Registry index URL must be absolute HTTP(S).",
        });
    return uri;
}

static LeviathanException RegistryRejected(Exception ex, string scope) => new(new LeviathanError
{
    Code = ErrorCode.StageContractViolation,
    Scope = scope,
    Message = ex.Message,
});

api.MapGet("models", (IConfiguration configuration) =>
{
    var root = ModelsRoot(configuration);
    var neon = GeminiNeonSettings.Read();

    var packages = ModelPackageCatalog.List(root).Where(p => neon is null || p.Name != GeminiNeonSettings.ModelId).Select(package => (object)new
    {
        name = package.Name,
        attribution = package.Attribution,
        source = package.Source,
        trainingReceiptSha256 = package.TrainingReceiptSha256,
        task = package.Task,
        model = package.ModelName,
        classes = package.NumClasses,
        hiddenSize = package.HiddenSize,
        packageFormat = package.PackageFormatVersion,
        modifiedAt = package.ModifiedAt,
        hasManifest = File.Exists(Path.Combine(package.Directory, RecognitionModelLoader.ManifestFileName)),
    }).ToList();
    if (neon is not null)
        packages.Add(new { name = GeminiNeonSettings.ModelId, model = GeminiNeonSettings.ModelId,
            task = ModelTasks.Recognition, attribution = neon.DisplayName, hosted = true,
            isDefault = neon.DefaultForRecognition, hasManifest = false });
    return Results.Ok(packages);
});

api.MapPost("models/registry", async (IConfiguration configuration, IHttpClientFactory clients,
    [FromBody] RegistryIndexRequest request, CancellationToken cancellationToken) =>
{
    var uri = RegistryUri(request.IndexUrl);
    var policy = RegistryPolicy(configuration);
    using var client = clients.CreateClient("model-registry");
    try
    {
        var index = await ModelRegistry.FetchAsync(client, uri, cancellationToken, policy);
        return Results.Ok(index.Models.Select(entry => new
        {
            entry.Id,
            entry.Name,
            entry.Task,
            downloadUrl = entry.DownloadUrl.ToString(),
            entry.Sha256,
            entry.PackageFormatVersion,
        }));
    }
    catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or IOException or System.Text.Json.JsonException)
    {
        throw RegistryRejected(ex, uri.Host);
    }
});

api.MapPost("models/registry/pull", async (IConfiguration configuration, IHttpClientFactory clients,
    [FromBody] RegistryPullRequest request, CancellationToken cancellationToken) =>
{
    var uri = RegistryUri(request.IndexUrl);
    var policy = RegistryPolicy(configuration);
    using var client = clients.CreateClient("model-registry");
    try
    {
        var index = await ModelRegistry.FetchAsync(client, uri, cancellationToken, policy);
        var entry = index.Models.FirstOrDefault(item => item.Id == request.ModelId)
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = request.ModelId,
                Message = "No such registry model in the index.",
            });
        var downloaded = await ModelRegistryDownload.DownloadAsync(client, entry,
            ModelsRoot(configuration), policy, cancellationToken);
        return Results.Ok(new { downloaded.Id, downloaded.Directory, downloaded.Sha256, downloaded.EncodedBytes });
    }
    catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or IOException or System.Text.Json.JsonException)
    {
        throw RegistryRejected(ex, request.ModelId);
    }
});

api.MapPost("surfaces/{surfaceId}/recognize", (IConfiguration configuration, ProjectService projects, IProjectStore store, ImageResolver imageResolver, string surfaceId, [FromBody] RecognizeRequest request, CancellationToken cancellationToken) =>
    RecognizeSurface(configuration, store, imageResolver, surfaceId, request, cancellationToken,
        surface => projects.LoadProjectForSurface(surface)
            ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." })));

api.MapPost("projects/{id}/surfaces/{surfaceId}/recognize", (IConfiguration configuration, ProjectService projects,
    IProjectStore store, LocalStore localStore, ImageResolver imageResolver, HttpContext http, string id, string surfaceId,
    [FromBody] RecognizeRequest request, CancellationToken cancellationToken) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    return RunAuthorizedWorkspaceWrite(http, localStore, configuration, projectId, () =>
    {
        var surface = EntityId.Parse(surfaceId, EntityKind.Surface);
        var project = projects.Load(projectId);
        int matches = project.Objects.SelectMany(obj => obj.Surfaces).Where(item => item.Id == surface).Take(2).Count();
        if (matches != 1)
            throw new LeviathanException(new LeviathanError
            {
                Code = matches == 0 ? ErrorCode.InputMissing : ErrorCode.StageContractViolation,
                Scope = surfaceId,
                Message = matches == 0 ? "Surface not found in this project." : "Surface identity is ambiguous in this project.",
            });
        return RecognizeSurface(configuration, store, imageResolver, surfaceId, request, cancellationToken, _ => project);
    });
});

IResult RecognizeSurface(IConfiguration configuration, IProjectStore store, ImageResolver imageResolver,
    string surfaceId, RecognizeRequest request, CancellationToken cancellationToken, Func<EntityId, NativeProject> resolveProject)
{
    var root = ModelsRoot(configuration);
    if (string.IsNullOrWhiteSpace(request.Model) || request.Model.Contains('/') || request.Model.Contains('\\')
        || request.Model.Contains("..", StringComparison.Ordinal))
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = request.Model ?? "",
            Message = "Model must be a package name under the configured model directory.",
        });

    var directory = Path.Combine(root, request.Model);
    var neon = request.Model == GeminiNeonSettings.ModelId ? GeminiNeonSettings.Read() : null;
    if (neon is null && !Directory.Exists(directory))
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = request.Model,
            Message = "No such model package on the server.",
        });

    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    var project = resolveProject(surfaceEntityId);

    using var tensorScope = TorchSharp.torch.NewDisposeScope();
    using IOcrLineModel loaded = neon is null
        ? OcrModelLoader.Load(directory, allowPrivateAdaptation: true) : new GeminiNeonRecognizer(neon);
    try
    {
        loaded.RequireStandardGeometry();
    }
    catch (InvalidOperationException ex)
    {
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.ModelIncompatible,
            Scope = request.Model,
            Message = ex.Message,
        });
    }
    var pipeline = new RecognitionPipeline(store, imageResolver);
    var outcome = pipeline.Run(project, surfaceEntityId, new RecognitionPipeline.Options
    {
        ModelDirectory = directory,
        Package = loaded,
        ModelName = loaded.DeclaredName ?? request.Model,
        ModelVersion = loaded.Version("package"),
        RunId = Guid.NewGuid().ToString("N")[..10],
    }, cancellationToken);

    return Results.Ok(new
    {
        surfaceId = surfaceId,
        model = request.Model,
        lines = outcome.Lines.Count,
        skipped = outcome.SkippedLines.Count,
        reviewQueue = ReviewQueue.Build(outcome.Lines).Take(20).Select(e => new
        {
            lineId = e.LineId.ToString(),
            meanConfidence = e.MeanConfidence,
            emptyOutput = e.EmptyOutput,
        }),
    });
}

api.MapGet("projects/{id}/review-queue", (ProjectService projects, string id, string? surfaceId) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var wanted = string.IsNullOrEmpty(surfaceId) ? (EntityId?)null : EntityId.Parse(surfaceId, EntityKind.Surface);
    return Results.Ok(PersistedReviewQueue.Build(project, wanted));
});

api.MapGet("projects/{id}/surfaces/{surfaceId}/review-fused-lines", (
    ProjectService projects, string id, string surfaceId, string frameRef) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    try
    {
        var lines = FusedLineReview.Find(project, EntityId.Parse(surfaceId, EntityKind.Surface),
            expectedFrame: EntityId.Parse(frameRef));
        return Results.Ok(lines.Select(line => new { lineId = line.LineId.ToString(), line.Position }));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
    catch (FileNotFoundException)
    {
        return Results.NotFound(new { message = "Fused-line review needs a local copy of the active capture." });
    }
});

api.MapGet("projects/{id}/stats", (ProjectService projects, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Ok(ProjectStats.Build(project));
});

api.MapGet("projects/{id}/search", (ProjectService projects, string id, string q, string? mode, string? scope) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Ok(SearchService.Search(project, q, mode ?? "literal", scope ?? SearchService.AllRevisionsScope));
});

api.MapGet("search/current-diplomatic", WorkspaceSearchEndpoint.Search);
api.MapPost("projects/{id}/surfaces/{surfaceId}/identify-new-testament", NewTestamentEndpoint.IdentifyInProject)
    .WithMetadata(new NewTestamentEndpoint.ReadOnlyLookup());
api.MapPut("projects/{id}/gnt-reference", NewTestamentEndpoint.SaveReference);
api.MapPost("surfaces/{surfaceId}/identify-new-testament", NewTestamentEndpoint.IdentifySurface)
    .WithMetadata(new NewTestamentEndpoint.ReadOnlyLookup());

api.MapGet("projects/{id}/profile-report", (ProjectService projects, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Ok(ProfileReport.Build(project));
});

api.MapGet("projects/{id}/training-export", (ProjectService projects, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Content(TrainingDataExport.ToJson(TrainingDataExport.Export(project)), "application/json");
});
api.MapGet("projects/{id}/reviewed-dataset.zip", SelectedTrainingDatasetEndpoint.Download);

api.MapPut("regions/{regionId}/line-order", (ProjectService projects, GeometryService geometry, HttpContext http, LocalStore store, IConfiguration configuration, string regionId, [FromBody] LineOrderRequest request) =>
{
    var regionEntityId = EntityId.Parse(regionId, EntityKind.Region);
    var project = projects.LoadProjectForRegion(regionEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = regionId, Message = "Region not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, surface) = geometry.SetLineOrder(project, regionEntityId, request.LineIds,
            MutationAttribution.Actor(http, request.AuthorId), request.ExpectedLineIds);
        return Results.Ok(new
        {
            regionId = regionId,
            order = surface.Lines.Where(l => l.RegionId == regionEntityId).Select(l => l.Id.ToString()),
        });
    });
});

api.MapPost("surfaces/{surfaceId}/detect-layout", SubmitLayout);
api.MapPost("projects/{id}/surfaces/{surfaceId}/detect-layout", SubmitLayout);
api.MapPost("projects/{id}/layout-profile-jobs", NamedLayoutJobEndpoint.Enqueue);
api.MapGet("projects/{id}/surfaces/{surfaceId}/layout-profiles", (HttpContext http,
    LocalStore store, IConfiguration configuration, LayoutModelRegistry models, string id, string surfaceId) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    var surfaceEntity = EntityId.Parse(surfaceId, EntityKind.Surface);
    try
    {
        var project = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
        var surfaces = project.Objects.SelectMany(obj => obj.Surfaces).Where(s => s.Id == surfaceEntity).Take(2).ToArray();
        if (surfaces.Length != 1) return Results.NotFound(new { message = "The selected page is unavailable." });
        var result = models.ProfilesFor(surfaces[0].Kind);
        CaptureAccessPolicy.Require(http, store, configuration, projectId);
        http.Response.Headers.CacheControl = "no-store";
        return Results.Ok(result);
    }
    catch (CaptureAccessDeniedException)
    {
        return Results.Json(new { code = "forbidden", message = "Current project read access was denied." },
            statusCode: StatusCodes.Status403Forbidden);
    }
});

static IResult SubmitLayout(ProjectService projects, LayoutService layout, LayoutModelRegistry models,
    HttpContext http, LocalStore store, IConfiguration configuration, string surfaceId, bool? columns, bool? rtlColumns,
    bool? recoverMissingLines, string? frameRef, bool? requireColumnSplit, int? columnGutterX,
    [FromQuery] int[]? columnGutters, bool? checkFourColumns, bool? checkThreeColumns, bool? normalizeLayoutContrast,
    bool? preview, string? layoutProfile, string? layoutProfileVersion, string? layoutSourceSha256,
    string? layoutPreviewSha256)
{
    var surfaceEntityId = EntityId.Parse(surfaceId, EntityKind.Surface);
    if (http.Request.RouteValues["id"] is string scopedId)
    {
        var projectId = EntityId.Parse(scopedId, EntityKind.Collection);
        return RunAuthorizedWorkspaceWrite(http, store, configuration, projectId, () =>
        {
            var project = projects.Load(projectId);
            var matches = project.Objects.SelectMany(obj => obj.Surfaces)
                .Where(item => item.Id == surfaceEntityId).Take(2).ToArray();
            if (matches.Length != 1)
                throw new LeviathanException(new LeviathanError
                {
                    Code = matches.Length == 0 ? ErrorCode.InputMissing : ErrorCode.StageContractViolation,
                    Scope = surfaceId,
                    Message = matches.Length == 0 ? "Surface not found in this project." : "Surface identity is ambiguous in this project.",
                });
            return Detect(project, matches[0], projectScoped: true);
        });
    }

    var legacyProject = projects.LoadProjectForSurface(surfaceEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = surfaceId, Message = "Surface not found in any project." });
    var legacySurface = legacyProject.Objects.SelectMany(o => o.Surfaces).Single(s => s.Id == surfaceEntityId);
    return RunAuthorizedWorkspaceWrite(http, store, configuration, legacyProject.Id,
        () => Detect(legacyProject, legacySurface, projectScoped: false));

    IResult Detect(NativeProject project, NativeSurface surface, bool projectScoped)
    {
        bool recover = recoverMissingLines == true;
        bool searchFour = checkFourColumns == true;
        bool searchThree = checkThreeColumns == true;
        bool searchColumns = searchThree || searchFour;
        bool normalizeContrast = normalizeLayoutContrast == true;
        bool previewOnly = preview == true;
        var gutters = columnGutters is { Length: > 0 } ? columnGutters : null;
        bool supplied = columnGutterX is not null || gutters is not null;
        bool requireSplit = requireColumnSplit == true || supplied || searchColumns || normalizeContrast;
        LayoutModelRegistry.Profile? selectedProfile = null;
        Checksum? expectedSource = null;
        static bool IsSha256(string? value) => value is { Length: 64 } && value.All(char.IsAsciiHexDigit);
        if (layoutProfile is not null || layoutProfileVersion is not null || layoutSourceSha256 is not null
            || layoutPreviewSha256 is not null)
        {
            if (!projectScoped || layoutProfile is null || !LayoutModelRegistry.IsProfileName(layoutProfile)
                || string.IsNullOrWhiteSpace(frameRef) || !IsSha256(layoutProfileVersion) || !IsSha256(layoutSourceSha256)
                || (previewOnly ? layoutPreviewSha256 is not null : !IsSha256(layoutPreviewSha256))
                || recover || requireSplit || columns == true || rtlColumns == true)
                return Results.BadRequest(new { message = "Choose a versioned layout profile for the displayed primary capture. Preview its layout before saving." });
            selectedProfile = models.ResolveProfile(surface.Kind, layoutProfile);
            if (selectedProfile is null || selectedProfile.Info.Version != layoutProfileVersion)
                return Results.Conflict(new { message = "This layout profile changed or is unavailable. Refresh the profile list." });
            expectedSource = new Checksum { Algorithm = "sha256", Digest = layoutSourceSha256!.ToLowerInvariant() };
        }
        var model = selectedProfile is null ? models.Resolve(surface.Kind) : null;
        if (previewOnly && (!projectScoped || selectedProfile is null && (!searchColumns || recover)))
            return Results.BadRequest(new { message = "Use the project-scoped automatic column search to preview layout." });
        if (requireSplit && columns != true)
            return Results.BadRequest(new { message = "A required column split needs column detection." });
        if (columnGutterX is <= 0)
            return Results.BadRequest(new { message = "Choose a gutter inside the primary image." });
        if (gutters is not null && (columnGutterX is not null || gutters.Length is < 2 or > 3))
            return Results.BadRequest(new { message = "Choose either one gutter or a list of two or three gutters." });
        if (searchColumns && supplied)
            return Results.BadRequest(new { message = "Multi-column search uses automatic gutters." });
        EntityId? expectedFrame = null;
        if (recover)
        {
            if (columns == true || rtlColumns == true)
                return Results.BadRequest(new { message = "Line recovery requires a single-column page." });
            if (string.IsNullOrWhiteSpace(frameRef))
                return Results.BadRequest(new { message = "Line recovery requires the primary capture frame." });
            if (model is null)
                return Results.UnprocessableEntity(new { message = "Configure a learned layout model for this surface kind to use line recovery." });
            expectedFrame = EntityId.Parse(frameRef);
        }
        else if (requireSplit)
        {
            if (string.IsNullOrWhiteSpace(frameRef))
                return Results.BadRequest(new { message = "Column detection requires the primary capture frame." });
            if (normalizeContrast && model is null)
                return Results.UnprocessableEntity(new { message = "Configure a learned layout model for this surface kind to normalize layout contrast." });
            if ((supplied || searchColumns) && model is null)
                return Results.UnprocessableEntity(new { message = searchColumns
                    ? "Configure a learned layout model for this surface kind to search for columns."
                    : "Configure a learned layout model for this surface kind to use supplied gutters." });
            expectedFrame = EntityId.Parse(frameRef);
        }
        else if (projectScoped)
        {
            expectedFrame = string.IsNullOrWhiteSpace(frameRef)
                ? surface.Captures.FirstOrDefault()?.Frame.ImageRef
                : EntityId.Parse(frameRef);
        }

        LayoutService.Outcome outcome;
        string GeometryDigest(NativeSurface current) => Convert.ToHexStringLower(
            System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                surface = current.Id,
                frame = expectedFrame,
                source = expectedSource,
                profile = selectedProfile?.Info.Version,
                regions = current.Regions.Select(r => new { r.Polygon, r.ReadingOrderIndex }),
                lines = current.Lines.Select(r => new { r.Polygon, r.Baseline }),
            }, ContractJson.Options)));

        void RequirePreview(NativeSurface current)
        {
            if (current.Lines.Count == 0 || !string.Equals(GeometryDigest(current), layoutPreviewSha256, StringComparison.OrdinalIgnoreCase))
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.ChecksumMismatch,
                    Scope = surfaceId,
                    Message = "The layout no longer matches the preview.",
                });
        }
        try
        {
            outcome = selectedProfile is not null
                ? selectedProfile.Recipe.Detect(layout, project, surfaceEntityId, expectedFrame!.Value, expectedSource!,
                    previewOnly: previewOnly, beforeLayoutWrite: RequirePreview)
                : layout.Detect(project, surfaceEntityId, model: model,
                detectColumns: columns ?? false, rtlColumns: rtlColumns ?? false, splitFusedLines: recover,
                recoverEdgeLines: recover, recoverPeriodicLines: recover, recoverFirstLine: recover,
                recoverBodyLines: recover, isolateWritingArea: recover, expectedFrame: expectedFrame,
                requireColumnSplit: requireSplit, columnGutterX: columnGutterX, columnGutters: gutters,
                recoverTiltedGutter: searchColumns, checkFourColumns: searchFour, checkThreeColumns: searchThree,
                recoverColumnLines: normalizeContrast && searchThree, normalizeLayoutContrast: normalizeContrast,
                previewOnly: previewOnly);
        }
        catch (LeviathanException error) when (selectedProfile is not null && error.Error.Code == ErrorCode.ChecksumMismatch)
        {
            return Results.Conflict(new { message = "The source image or layout preview changed. Refresh the image and preview the profile again." });
        }
        catch (ArgumentOutOfRangeException ex) when (ex.ParamName is nameof(columnGutterX) or nameof(columnGutters))
        {
            return Results.BadRequest(new { message = ex.Message });
        }
        if (previewOnly)
        {
            if (selectedProfile is not null)
                return Results.Ok(new
                {
                    surfaceId = outcome.Surface.Id.ToString(),
                    frameRef = expectedFrame?.ToString(),
                    lineCount = outcome.LineCount,
                    method = outcome.Method,
                    layoutProfile = selectedProfile.Info,
                    layoutPreviewSha256 = GeometryDigest(outcome.Surface),
                    previewPolygons = outcome.Surface.Lines.Select(line => line.Polygon),
                });
            return Results.Ok(new
            {
                surfaceId = outcome.Surface.Id.ToString(),
                frameRef = expectedFrame?.ToString(),
                lineCount = outcome.LineCount,
                method = outcome.Method,
                previewPolygons = outcome.Surface.Lines.Select(line => line.Polygon),
            });
        }
        if (selectedProfile is not null)
        {
            var review = outcome.LinesForReview.ToHashSet();
            return Results.Ok(new
            {
                surfaceId = outcome.Surface.Id.ToString(),
                frameRef = expectedFrame?.ToString(),
                lineCount = outcome.LineCount,
                method = outcome.Method,
                layoutProfile = selectedProfile.Info,
                layoutPreviewSha256 = GeometryDigest(outcome.Surface),
                linesForReview = outcome.Surface.Lines.Select((line, index) => new { line.Id, position = index + 1 })
                    .Where(line => review.Contains(line.Id))
                    .Select(line => new { lineId = line.Id.ToString(), line.position }),
            });
        }
        if (recover)
        {
            var review = outcome.LinesForReview.ToHashSet();
            return Results.Ok(new
            {
                surfaceId = outcome.Surface.Id.ToString(),
                lineCount = outcome.LineCount,
                method = outcome.Method,
                linesForReview = outcome.Surface.Lines.Select((line, index) => new { line.Id, position = index + 1 })
                    .Where(line => review.Contains(line.Id))
                    .Select(line => new { lineId = line.Id.ToString(), line.position }),
            });
        }
        return Results.Ok(new
        {
            surfaceId = outcome.Surface.Id.ToString(),
            lineCount = outcome.LineCount,
            method = outcome.Method,
        });
    }
}

// Transcription writes (Phase 2): layer-respecting revisions with revision-based undo,
// and scholarly annotations with stale-anchor rejection.
api.MapGet("lines/{lineId}", (ProjectService projects, TranscriptionService transcription, string lineId) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });
    return ReadLineState(transcription, project, lineEntityId);
});

api.MapGet("projects/{id}/lines/{lineId}", (ProjectService projects, TranscriptionService transcription, string id, string lineId) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return ReadLineState(transcription, project, lineEntityId);
});

static IResult ReadLineState(TranscriptionService transcription, NativeProject project, EntityId lineEntityId)
{
    var (surface, lineRecord, current, all) = transcription.ReadLine(project, lineEntityId);
    var history = all.Where(revision => revision.Layer == TextLayer.L1Diplomatic);
    var reviews = surface.ReviewDecisions
        .Where(d => d.LineId == lineEntityId)
        .OrderBy(d => d.At)
        .Select(d => new
        {
            id = d.Id,
            reviewer = d.Reviewer,
            outcome = d.Outcome,
            at = d.At,
            note = d.Note,
            revisionId = d.RevisionId.ToString(),
            correctedRevisionId = d.CorrectedRevisionId?.ToString(),
        });
    return Results.Ok(new
    {
        line = lineEntityId.ToString(),
        diplomatic = current?.Text,
        currentDiplomaticRevisionId = current?.Id.ToString(),
        direction = lineRecord.Direction,
        script = lineRecord.Script,
        reviews,
        history = history.Select(r => new { id = r.Id.ToString(), text = r.Text, author = r.Author.Id, at = r.CreatedAt }),
        revisions = all.Select(r => new
        {
            id = r.Id.ToString(),
            layer = r.Layer.ToString(),
            text = r.Text,
            author = r.Author.Id,
            at = r.CreatedAt,
            confidence = r.Confidence,
            graphemeConfidences = r.GraphemeConfidences.Select(c => new
            {
                start = c.Range.Start,
                end = c.Range.End,
                confidence = c.Confidence,
            }),
        }),
    });
}

api.MapGet("lines/{lineId}/crop", (ProjectService projects, ImageResolver imageResolver, string lineId) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });
    return ReadLineCrop(project, imageResolver, lineEntityId);
});

api.MapGet("projects/{id}/lines/{lineId}/crop", (HttpContext http, IConfiguration configuration, LocalStore store,
    ImageResolver imageResolver, string id, string lineId) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    try
    {
        var project = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
        var response = ReadLineCrop(project, imageResolver, EntityId.Parse(lineId, EntityKind.Line));
        CaptureAccessPolicy.Require(http, store, configuration, projectId);
        return response;
    }
    catch (CaptureAccessDeniedException)
    {
        return Results.Json(new { code = "forbidden", message = "Current project read access was denied." },
            statusCode: StatusCodes.Status403Forbidden);
    }
});

static IResult ReadLineCrop(NativeProject project, ImageResolver imageResolver, EntityId lineEntityId)
{
    string lineId = lineEntityId.ToString();
    var matches = project.Objects.SelectMany(obj => obj.Surfaces)
        .SelectMany(surface => surface.Lines.Where(line => line.Id == lineEntityId)
            .Select(line => (Surface: surface, Line: line))).Take(2).ToArray();
    if (matches.Length == 0)
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in this project.",
        });
    if (matches.Length != 1)
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation, Scope = lineId,
            Message = "The line identity is missing or ambiguous; repair its native registration before cropping.",
        });
    var (surface, line) = matches[0];
    var geometry = line.Polygon.Count >= 3 ? line.Polygon : line.Baseline;
    if (geometry.Count < 2)
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = lineId,
            Message = "Line has no geometry for an excerpt.",
        });

    var resolved = imageResolver.EnsureLocalForFrame(project, surface.Id, line.FrameRef);
    var recorded = resolved.Capture.Frame.ImageChecksum;
    var points = geometry.Select(p => new SkiaSharp.SKPoint((float)p.X, (float)p.Y)).ToList();
    var extracted = LeviathanText.Imaging.LineCropper.ExtractVerifiedCapture(resolved.Capture.ImageLocation, points,
        observed =>
        {
            if (string.Equals(recorded.Algorithm, "sha256", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(recorded.Digest, observed.Digest, StringComparison.OrdinalIgnoreCase))
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.ChecksumMismatch, Scope = lineId,
                    Message = "Source bytes do not match the line geometry's recorded image checksum.",
                });
        },
        (width, height) => CaptureDisplayService.ValidateObservedFrameDimensions(resolved.Project, line.FrameRef, width, height));
    try
    {
        using var image = SkiaSharp.SKImage.FromBitmap(extracted.Bitmap);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 95);
        return Results.File(data.ToArray(), "image/png");
    }
    finally
    {
        extracted.Bitmap.Dispose();
    }
}

api.MapPost("projects/{id}/surfaces/{surfaceId}/diplomatic-batch", (ProjectService projects, TranscriptionService transcription,
    HttpContext http, LocalStore store, IConfiguration configuration, string id, string surfaceId, [FromBody] DiplomaticBatchRequest request) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    var target = EntityId.Parse(surfaceId, EntityKind.Surface);
    return RunAuthorizedWorkspaceWrite(http, store, configuration, projectId, () =>
    {
        var (version, revisions) = transcription.AppendDiplomaticBatch(projects.Load(projectId), target, request.FrameRef, request.ImageSha256,
            request.ProjectVersion, request.Rows, new AgentRef { Id = MutationAttribution.Actor(http, request.AuthorId), IsModel = false });
        return Results.Ok(new
        {
            version,
            rows = revisions.Select(revision => new { lineId = revision.ScopeId, revisionId = revision.Id }),
        });
    });
});

api.MapPost("lines/{lineId}/revisions", (ProjectService projects, TranscriptionService transcription, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, [FromBody] AppendRevisionRequest request) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    EntityId? parent = string.IsNullOrEmpty(request.ParentRevisionId)
        ? null
        : EntityId.Parse(request.ParentRevisionId, EntityKind.TranscriptionRevision);
    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        if (request.Merge)
        {
            var (_, mergedSurface, mergedRevision, merged) = transcription.AppendLineRevisionMerged(
                project, lineEntityId, request.Layer, request.Text,
                new AgentRef { Id = MutationAttribution.Actor(http, request.AuthorId), IsModel = false }, parent);
            return Results.Ok(new
            {
                revisionId = mergedRevision.Id.ToString(),
                surfaceId = mergedSurface.Id.ToString(),
                layer = mergedRevision.Layer.ToString(),
                merged,
            });
        }

        var (_, surface, revision) = transcription.AppendLineRevision(project, lineEntityId, request.Layer,
            request.Text,
            new AgentRef { Id = MutationAttribution.Actor(http, request.AuthorId), IsModel = false }, parent);

        return Results.Ok(new
        {
            revisionId = revision.Id.ToString(),
            surfaceId = surface.Id.ToString(),
            layer = revision.Layer.ToString(),
            merged = false,
        });
    });
});

api.MapGet("lines/{lineId}/revisions", (ProjectService projects, TranscriptionService transcription, string lineId, string? layer) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });
    var selectedLayer = TextLayer.L1Diplomatic;
    if (layer is not null && (layer.Contains(',') || !Enum.TryParse(layer, ignoreCase: true, out selectedLayer)
        || !Enum.IsDefined(selectedLayer)))
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = "layer",
            Message = "Select one defined transcription layer.",
        });
    var history = transcription.RevisionHistory(project, lineEntityId, selectedLayer);
    return Results.Ok(history.Select(r => new
    {
        id = r.Id.ToString(), layer = r.Layer.ToString(), text = r.Text, author = r.Author.Id, at = r.CreatedAt,
    }));
});

api.MapPost("lines/{lineId}/review", (ProjectService projects, ReviewService reviews, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, [FromBody] ReviewRequest request) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id,
        () => RecordWorkspaceReview(project, reviews, http, lineEntityId, request), requireReviewer: true);
});

api.MapPost("projects/{id}/lines/{lineId}/review", (ProjectService projects, ReviewService reviews, HttpContext http,
    LocalStore store, IConfiguration configuration, string id, string lineId, [FromBody] ReviewRequest request) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    return RunAuthorizedWorkspaceWrite(http, store, configuration, projectId, () =>
        RecordWorkspaceReview(projects.Load(projectId), reviews, http, EntityId.Parse(lineId, EntityKind.Line), request),
        requireReviewer: true);
});

static IResult RecordWorkspaceReview(NativeProject project, ReviewService reviews, HttpContext http, EntityId lineEntityId,
    ReviewRequest request)
{
    var (_, _, decision, correction) = reviews.Record(project, lineEntityId, MutationAttribution.Actor(http, request.Reviewer, ""),
        request.Outcome, request.Note, request.CorrectionText,
        string.IsNullOrWhiteSpace(request.RevisionId)
            ? null
            : EntityId.Parse(request.RevisionId, EntityKind.TranscriptionRevision));
    return Results.Ok(new
    {
        reviewId = decision.Id,
        outcome = decision.Outcome.ToString(),
        revisionId = decision.RevisionId.ToString(),
        correctedRevisionId = correction?.Id.ToString(),
    });
}

api.MapGet("projects/{id}/review-summary", (ProjectService projects, ReviewService reviews, string id, string? surfaceId) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    var wanted = string.IsNullOrEmpty(surfaceId) ? (EntityId?)null : EntityId.Parse(surfaceId, EntityKind.Surface);
    return Results.Ok(reviews.Summarize(project, wanted));
});

api.MapGet("projects/{id}/adjudication.csv", (ProjectService projects, ReviewService reviews, string id) =>
{
    var project = projects.Load(EntityId.Parse(id, EntityKind.Collection));
    return Results.Text(reviews.ExportAdjudicationCsv(project), "text/csv");
});

api.MapPost("annotations/{annotationId}/retract", (ProjectService projects, TranscriptionService transcription, HttpContext http, LocalStore store, IConfiguration configuration, string annotationId, [FromBody] RetractAnnotationRequest request) =>
{
    var id = EntityId.Parse(annotationId, EntityKind.Annotation);
    var project = projects.LoadProjectForAnnotation(id)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = annotationId, Message = "Annotation not found in any project." });
    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, retraction) = transcription.RetractAnnotation(project, id, MutationAttribution.Actor(http, request.Reviewer, ""), request.Reason);
        return Results.Ok(new { retractionId = retraction.Id, annotationId = annotationId });
    });
});

api.MapGet("lines/{lineId}/annotations", (ProjectService projects, TranscriptionService transcription, string lineId) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });
    return Results.Ok(transcription.AnnotationsFor(project, lineEntityId));
});

api.MapPost("lines/{lineId}/annotations", (ProjectService projects, TranscriptionService transcription, HttpContext http, LocalStore store, IConfiguration configuration, string lineId, [FromBody] AddAnnotationRequest request) =>
{
    var lineEntityId = EntityId.Parse(lineId, EntityKind.Line);
    var project = projects.LoadProjectForLine(lineEntityId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = lineId, Message = "Line not found in any project." });

    var annotation = new Annotation
    {
        Id = string.IsNullOrEmpty(request.Id)
            ? new EntityId(EntityKind.Annotation, Guid.NewGuid().ToString("N")[..12])
            : EntityId.Parse(request.Id, EntityKind.Annotation),
        Kind = request.Kind,
        AnchoredRevisionId = string.IsNullOrEmpty(request.AnchoredRevisionId)
            ? default // null/omitted = bind to the line's current revision (server-side)
            : EntityId.Parse(request.AnchoredRevisionId, EntityKind.TranscriptionRevision),
        Range = request.Range,
        GapExtent = request.GapExtent,
        EstimatedScalarCount = request.EstimatedScalarCount,
        AlternativeText = request.AlternativeText,
        HandLabel = request.HandLabel,
        Description = request.Description,
        ExpansionText = request.ExpansionText,
        ExpansionRevisionId = string.IsNullOrEmpty(request.ExpansionRevisionId)
            ? null
            : EntityId.Parse(request.ExpansionRevisionId, EntityKind.TranscriptionRevision),
        ExpansionRange = request.ExpansionRange,
        SequenceId = request.SequenceId,
        SequenceIndex = request.SequenceIndex,
        OrderBasis = request.OrderBasis,
        Author = MutationAttribution.AnnotationAuthor(http),
    };

    return RunAuthorizedWorkspaceWrite(http, store, configuration, project.Id, () =>
    {
        var (_, _, anchored) = transcription.AddAnnotation(project, lineEntityId, annotation);
        return Results.Ok(new
        {
            annotationId = anchored.Id.ToString(),
            anchoredRevisionId = anchored.AnchoredRevisionId.ToString(),
        });
    });
});

static IResult RunAuthorizedWorkspaceWrite(HttpContext http, LocalStore store, IConfiguration configuration,
    EntityId projectId, Func<IResult> write, bool requireReviewer = false, bool requireAdmin = false)
{
    try
    {
        if (requireAdmin) CaptureAccessPolicy.BindAdminWrite(http, store, configuration, projectId);
        else CaptureAccessPolicy.BindWrite(http, store, configuration, projectId, requireReviewer);
        return write();
    }
    catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
    {
        return WorkspaceWriteDenied();
    }
}

static IResult WorkspaceWriteDenied() =>
    Results.Json(new { code = "forbidden", message = "Write access to this project is no longer available." },
        statusCode: StatusCodes.Status403Forbidden);

// Jobs: durable creation with idempotency keys; progress via server-sent events (project-plan §4),
// with the job resource remaining authoritative.
api.MapGet("me", (HttpContext http, LocalStore store, IConfiguration configuration) =>
    PrincipalDescriptor.Read(http, store, configuration));

api.MapGet("projects/{id}/invites", (ProjectService projects, LocalStore store, string id) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    _ = projects.Load(projectId);
    return Results.Ok(store.ListInvites(projectId));
});

api.MapPost("projects/{id}/invites", (ProjectService projects, LocalStore store, string id,
    [FromBody] CreateInviteRequest request) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    _ = projects.Load(projectId);
    if (request.Role == UserRole.Admin)
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = "invites",
            Message = "Admin invitations are not issued; create admin accounts explicitly.",
        });
    int expiresInHours = Math.Clamp(request.ExpiresInHours, 1, 168);
    var token = LeviathanText.Infrastructure.UserKeys.NewKey();
    var invite = store.CreateInvite(projectId, request.Role, LeviathanText.Infrastructure.UserKeys.Hash(token),
        DateTimeOffset.UtcNow.AddHours(expiresInHours), createdBy: "admin");
    return Results.Ok(new
    {
        inviteId = invite.Id,
        projectId = invite.ProjectId.ToString(),
        role = invite.Role,
        expiresAt = invite.ExpiresAt,
        token,
    });
});

api.MapDelete("projects/{id}/invites/{inviteId}", (ProjectService projects, LocalStore store,
    string id, string inviteId) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    _ = projects.Load(projectId);
    return store.DeleteInvite(projectId, inviteId)
        ? Results.Ok(new { revoked = true, inviteId })
        : throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = inviteId,
            Message = "No unused invitation with this id exists for the project.",
        });
});

api.MapPost("invites/accept", (LocalStore store, [FromBody] AcceptInviteRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.Name))
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = "invites",
            Message = "Token and account name are required.",
        });
    var invite = store.FindInviteByTokenHash(LeviathanText.Infrastructure.UserKeys.Hash(request.Token.Trim()));
    if (invite is null || invite.UsedAt is not null || invite.ExpiresAt <= DateTimeOffset.UtcNow)
    {
        store.AppendAuthAudit(new AuthAuditEntry
        {
            At = DateTimeOffset.UtcNow,
            Action = "invite.rejected",
            Method = "POST",
            Path = "/api/v1/invites/accept",
            Status = 422,
        });
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = "invites",
            Message = "Invitation is invalid, expired or already used.",
        });
    }

    var key = LeviathanText.Infrastructure.UserKeys.NewKey();
    var account = store.CreateUser(request.Name.Trim(), invite.Role,
        LeviathanText.Infrastructure.UserKeys.Hash(key));
    store.AddProjectMember(invite.ProjectId, account.Id);
    if (!store.MarkInviteUsed(invite.Id, account.Id, DateTimeOffset.UtcNow))
    {
        store.RemoveProjectMember(invite.ProjectId, account.Id);
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.RevisionConflict,
            Scope = "invites",
            Message = "Invitation was consumed by another request.",
        });
    }
    store.AppendAuthAudit(new AuthAuditEntry
    {
        At = DateTimeOffset.UtcNow,
        UserId = account.Id,
        UserName = account.Name,
        Role = account.Role,
        Action = "invite.accepted",
        Method = "POST",
        Path = "/api/v1/invites/accept",
        Status = 200,
    });
    return Results.Ok(new
    {
        account,
        apiKey = key,
        projectId = invite.ProjectId.ToString(),
        role = invite.Role,
    });
});

api.MapGet("audit", (LocalStore store, int? limit) => Results.Ok(store.LoadAuthAudit(limit ?? 100)));

api.MapGet("projects/{id}/members", (ProjectService projects, LocalStore store, string id) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    _ = projects.Load(projectId);
    return Results.Ok(store.LoadProjectMembers(projectId));
});

api.MapPost("projects/{id}/members", (ProjectService projects, LocalStore store, string id, [FromBody] AddProjectMemberRequest request) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    _ = projects.Load(projectId);
    if (string.IsNullOrWhiteSpace(request.UserId))
        throw new LeviathanException(new LeviathanError { Code = ErrorCode.StageContractViolation, Scope = "members", Message = "userId is required." });
    store.AddProjectMember(projectId, request.UserId);
    return Results.Ok(store.LoadProjectMembers(projectId));
});

api.MapDelete("projects/{id}/members/{userId}", (ProjectService projects, LocalStore store, string id, string userId) =>
{
    var projectId = EntityId.Parse(id, EntityKind.Collection);
    _ = projects.Load(projectId);
    store.RemoveProjectMember(projectId, userId);
    return Results.NoContent();
});

api.MapGet("runs", (LocalStore store, string? kind, int? limit) =>
    Results.Ok(store.LoadRuns(kind, limit ?? 100)));

api.MapGet("runs/{runId}", (LocalStore store, string runId) =>
{
    var run = store.LoadRun(runId);
    return run is null
        ? Results.NotFound(new { code = "inputMissing", message = "No such run." })
        : Results.Ok(run);
});

api.MapGet("users", (LocalStore store) => Results.Ok(store.LoadUsers()));

api.MapPost("users", (LocalStore store, [FromBody] CreateUserRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        throw new LeviathanException(new LeviathanError { Code = ErrorCode.StageContractViolation, Scope = "user", Message = "User name is required." });
    var key = LeviathanText.Infrastructure.UserKeys.NewKey();
    var account = store.CreateUser(request.Name, request.Role, LeviathanText.Infrastructure.UserKeys.Hash(key));
    return Results.Ok(new { account, apiKey = key });
});

api.MapPost("users/{userId}/disable", (LocalStore store, string userId) =>
{
    store.DisableUser(userId);
    return Results.NoContent();
});

api.MapPost("users/{userId}/rotate", (LocalStore store, string userId) =>
{
    var key = LeviathanText.Infrastructure.UserKeys.NewKey();
    store.UpdateUserKey(userId, LeviathanText.Infrastructure.UserKeys.Hash(key));
    return Results.Ok(new { apiKey = key });
});

api.MapPost("jobs", (JobEnqueuer enqueuer, LocalStore store, ProjectService projects, HttpContext http, IConfiguration configuration,
    [FromBody] CreateJobRequest request) =>
{
    if (string.Equals(request.Type, "import.dir", StringComparison.OrdinalIgnoreCase)
        && PrincipalOf(http).Role != UserRole.Admin)
        return Results.Json(new { code = "forbidden", message = "Server-directory imports require an administrator." },
            statusCode: StatusCodes.Status403Forbidden);

    bool selectedRecognition = request.Type == "recognize.project" && request.SurfaceIds is not null
        && request.LocalModelName is not null && request.Model is null && request.ModelPackagePath is null;
    if (request.LocalModelName is not null && !selectedRecognition
        || request.SurfaceIds is not null && request.Type != "layout.project" && !selectedRecognition
        || request.SearchWritingColumns && (request.Type != "layout.project" || request.SurfaceIds is null))
        return Results.BadRequest(new { message = "Select pages for layout or recognition with a configured local model." });

    // Jobs may carry one input artifact: a surface (layout/recognition) or a project
    // (bulk import). The recognition worker resolves the requested package or hosted model on its own host.
    if (request.Model is not null && (request.Type is not ("recognize.surface" or "recognize.project")
        || request.Model != GeminiNeonSettings.ModelId || !string.IsNullOrEmpty(request.ModelPackagePath)))
        return Results.BadRequest(new { message = "Choose either the configured Neon model or a local recognition package." });
    string? recognitionDigest = null;
    if (request.Model is not null)
    {
        GeminiNeonSettings.Require();
        recognitionDigest = OcrModelLoader.NeonJobDigest;
    }
    else if (!string.IsNullOrEmpty(request.ModelPackagePath))
        recognitionDigest = "pkg:" + request.ModelPackagePath;
    IReadOnlyList<StageArtifact>? inputs = null;
    if (!string.IsNullOrEmpty(request.SurfaceId))
    {
        inputs = [new StageArtifact(EntityId.Parse(request.SurfaceId, EntityKind.Surface),
            new Checksum
            {
                Algorithm = request.Type == "recognize.surface" ? "model-package" : "surface",
                Digest = request.Type == "recognize.surface" ? recognitionDigest ?? "" : "",
            })];
    }
    else if (request.Type == "layout.project" && !string.IsNullOrEmpty(request.ProjectId))
    {
        inputs = [new StageArtifact(EntityId.Parse(request.ProjectId, EntityKind.Collection),
            new Checksum { Algorithm = "project", Digest = "" })];
    }
    else if (request.Type == "recognize.project" && !string.IsNullOrEmpty(request.ProjectId) && recognitionDigest is not null)
    {
        inputs = [new StageArtifact(EntityId.Parse(request.ProjectId, EntityKind.Collection),
            new Checksum { Algorithm = "model-package", Digest = recognitionDigest })];
    }
    else if (request.Type == "import.dir" && !string.IsNullOrEmpty(request.ProjectId) && !string.IsNullOrEmpty(request.SourceDirectory))
    {
        inputs = [new StageArtifact(EntityId.Parse(request.ProjectId, EntityKind.Collection),
            new Checksum { Algorithm = "page-xml-directory", Digest = "dir:" + request.SourceDirectory })];
    }

    try
    {
        if (configuration.GetValue<bool>("LeviathanText:Auth:ReadOnly")
            || !JobStreamAccessPolicy.TryRefresh(http, store, configuration, out var current)
            || current?.Role == UserRole.Reader)
            return WorkspaceWriteDenied();
        if (request.SurfaceIds is { } selection)
        {
            if (string.IsNullOrEmpty(request.ProjectId) || !string.IsNullOrEmpty(request.SurfaceId))
                return Results.BadRequest(new { message = "A batch page selection requires a collection." });
            var projectId = EntityId.Parse(request.ProjectId, EntityKind.Collection);
            var projectInput = inputs?.FirstOrDefault();
            CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
            if (selectedRecognition)
            {
                var package = ModelPackageCatalog.Find(ModelsRoot(configuration), request.LocalModelName!, [ModelTasks.Recognition]);
                if (package is null)
                    return Results.BadRequest(new { message = "Choose a configured local model by name." });
                try
                {
                    projectInput = new StageArtifact(projectId,
                        ProjectPageJobSelection.RecognitionModel(package.Name, ModelPackageCatalog.RecognitionFingerprint(package)));
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    return Results.Conflict(new { code = "local_model_changed", message = "The installed model changed before the job could be saved." });
                }
            }
            if (projectInput is null || projectInput.Entity != projectId)
                return Results.BadRequest(new { message = "The batch job could not bind its collection." });
            if (request.SearchWritingColumns)
                projectInput = projectInput with { Artifact = projectInput.Artifact with { Digest = ProjectPageJobSelection.WritingColumns } };
            var project = projects.Load(projectId);
            var selected = ProjectPageJobSelection.Capture(project,
                selection.Select(id => EntityId.Parse(id, EntityKind.Surface)).ToArray(), recognition: selectedRecognition);
            inputs = [projectInput, .. selected];
        }
        var bootstrap = current is { Id: "usr-bootstrap", Role: UserRole.Admin };
        var owner = new AgentRef { Id = current?.Id ?? request.OwnerId, IsModel = false };
        var job = enqueuer.EnqueueAuthorized(request.Type, owner, inputs, request.IdempotencyKey, request.Priority,
            current?.Id, JobStreamAccessPolicy.CapturedAccountKeyHash(http),
            configuration.GetValue<bool>("LeviathanText:Auth:ProjectMembership"), bootstrap);
        if (job is null)
            return Results.Conflict(new { code = "idempotency_conflict", message = "This idempotency key is unavailable." });
        if (request.SurfaceIds is not null && inputs is { Count: > 1 }
            && (job.Type != request.Type || job.Inputs.Count != inputs.Count || job.Inputs[0] != inputs[0]
                || !job.Inputs.Skip(1).Select(artifact => artifact.Entity).ToHashSet()
                    .SetEquals(inputs.Skip(1).Select(artifact => artifact.Entity))))
            return Results.Conflict(new { code = "idempotency_conflict", message = "This idempotency key belongs to another page job." });
        return Results.Content(ContractJson.ToJson(job), "application/json");
    }
    catch (Exception error) when (error is ProjectWriteAccessDeniedException or NativeAiAccessDeniedException or CaptureAccessDeniedException)
    {
        return WorkspaceWriteDenied();
    }
});

api.MapGet("jobs", (LocalStore store, HttpContext http, IConfiguration configuration, string? status) =>
{
    IReadOnlyList<JobRecord> jobs;
    if (string.IsNullOrEmpty(status)) jobs = store.LoadJobs();
    else if (Enum.TryParse<JobStatus>(status, ignoreCase: true, out var parsed)) jobs = store.LoadJobsByStatus(parsed);
    else
        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.StageContractViolation,
            Scope = status,
            Message = "Unknown job status filter.",
        });
    var principal = http.Items["user"] as UserAccount;
    var membership = configuration.GetValue<bool>("LeviathanText:Auth:ProjectMembership");
    return Results.Ok(jobs.Where(job => CanAccessJob(job, store, principal, membership)));
});

api.MapGet("jobs/{id}", (LocalStore store, string id) =>
{
    var job = store.LoadJob(EntityId.Parse(id, EntityKind.Job))
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = id, Message = "Unknown job." });
    return Results.Content(ContractJson.ToJson(job), "application/json");
});

api.MapPost("jobs/{id}/cancel", (JobEnqueuer enqueuer, LocalStore store, IConfiguration configuration, HttpContext http, string id) =>
{
    var jobId = EntityId.Parse(id, EntityKind.Job);
    try
    {
        if (configuration.GetValue<bool>("LeviathanText:Auth:ReadOnly")
            || !JobStreamAccessPolicy.TryRefresh(http, store, configuration, out var current)
            || current?.Role == UserRole.Reader)
            return WorkspaceWriteDenied();
        var bootstrap = current is { Id: "usr-bootstrap", Role: UserRole.Admin };
        var job = enqueuer.CancelAuthorized(jobId, current?.Id, JobStreamAccessPolicy.CapturedAccountKeyHash(http),
            configuration.GetValue<bool>("LeviathanText:Auth:ProjectMembership"), bootstrap);
        return Results.Content(ContractJson.ToJson(job), "application/json");
    }
    catch (Exception error) when (error is ProjectWriteAccessDeniedException or NativeAiAccessDeniedException)
    {
        return WorkspaceWriteDenied();
    }
});

api.MapGet("jobs/{id}/events", (JobEventBus bus, LocalStore store, HttpContext http,
    IConfiguration configuration, string id, CancellationToken cancellation) =>
{
    var jobId = EntityId.Parse(id, EntityKind.Job);
    _ = store.LoadJob(jobId)
        ?? throw new LeviathanException(new LeviathanError { Code = ErrorCode.InputMissing, Scope = id, Message = "Unknown job." });
    bool Authorized()
    {
        if (!JobStreamAccessPolicy.TryRefresh(http, store, configuration, out var current)) return false;
        if (current is null) return true;
        return store.LoadJob(jobId) is { } job &&
            CanAccessJob(job, store, current,
                membershipEnabled: configuration.GetValue<bool>("LeviathanText:Auth:ProjectMembership"));
    }
    var requestedCursor = http.Request.Headers["Last-Event-ID"];
    long cursor = 0;
    if (requestedCursor.Count > 1 || !string.IsNullOrEmpty(requestedCursor.ToString())
        && !long.TryParse(requestedCursor.ToString(), System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out cursor))
        return Results.BadRequest(new { code = "invalid_event_cursor", message = "Last-Event-ID must be a non-negative integer." });
    return Results.ServerSentEvents(JobEventStream.Read(bus, jobId, Authorized,
        () => store.LoadJob(jobId), cursor, cancellation));
});

app.MapGet("/", () => Results.Ok(new { service = "LeviathanText", contract = ContractVersion.Current }));

app.Run();

public sealed record CreateProjectRequest(string Name, MaterialTrack? Track);
public sealed record ImportPageRequest(string PageXmlPath, string? Kind = null);
public sealed record ImportIiifRequest(string ManifestPath, bool ManuscriptPages = false);

public sealed record ImportLegacyRequest(string DocumentPath, string ImagePath, string Format, string? Kind = null);

public sealed record ImportImageRequest(string ImagePath, string? Kind = null);

public sealed record PresenceRequest(string EditorId, string? SessionId = null);

public sealed record CreateInviteRequest(UserRole Role, int ExpiresInHours = 24);

public sealed record AcceptInviteRequest(string Token, string Name);

public sealed record ImportPdfRequest(string PdfPath, string? OutputDirectory = null, string? Kind = null,
    int Dpi = 200, int MaxPages = 500, bool ExtractText = false);

public sealed record ImportEpiDocRequest(string DocumentPath, string ImagePath, string? Kind = null);

public sealed record ImportTeiRequest(string DocumentPath, string ImagePath, string? Kind = null,
    bool SkipDuplicate = false, string? Page = null);

public sealed record RestoreGeometryRequest(string? AuthorId = null);

public sealed record AddFragmentRequest(
    Dictionary<string, string>? ExternalRefs = null,
    Dictionary<string, string>? Metadata = null,
    string[]? SurfaceIds = null);

public sealed record RegistryIndexRequest(string IndexUrl);

public sealed record RegistryPullRequest(string IndexUrl, string ModelId);

public sealed record CreateSessionRequest(string? SurfaceId = null, int? TtlMinutes = null);

public sealed record HeartbeatSessionRequest(int? TtlMinutes = null);

public sealed record ImportLineTextRequest(string CsvText, TextLayer Layer = TextLayer.L1Diplomatic, string? AuthorId = null);
public sealed record RecognizeRequest(string Model);

public sealed record CreateJobRequest(string Type, string OwnerId, string? IdempotencyKey, string? SurfaceId = null,
    string? ModelPackagePath = null, string? ProjectId = null, string? SourceDirectory = null, int Priority = 0, string? Model = null,
    IReadOnlyList<string>? SurfaceIds = null, string? LocalModelName = null, bool SearchWritingColumns = false);
public sealed record AppendRevisionRequest(TextLayer Layer, string Text, string AuthorId, string? ParentRevisionId, bool Merge = false);

public sealed record DiplomaticBatchRequest(EntityId FrameRef, string? ImageSha256, long ProjectVersion,
    IReadOnlyList<DiplomaticBatchRow>? Rows, string? AuthorId = null);

public sealed record CreateUserRequest(string Name, UserRole Role);

public sealed record AddProjectMemberRequest(string UserId);

public sealed record RetractAnnotationRequest(string Reviewer, string? Reason = null);

public sealed record ReviewRequest(string Reviewer, ReviewOutcome Outcome, string? Note = null,
    string? CorrectionText = null, string? RevisionId = null);

public sealed record AddAnnotationRequest(
    AnnotationKind Kind,
    ScalarRange Range,
    string? Id = null,
    string? AnchoredRevisionId = null,
    GapExtent? GapExtent = null,
    string? AlternativeText = null,
    string? HandLabel = null,
    string? Description = null,
    string? ExpansionText = null,
    string? ExpansionRevisionId = null,
    ScalarRange? ExpansionRange = null,
    string? SequenceId = null,
    int? SequenceIndex = null,
    AnnotationOrderBasis? OrderBasis = null,
    int? EstimatedScalarCount = null);

public sealed record LineGeometryRequest(IReadOnlyList<PointD> Polygon, IReadOnlyList<PointD> Baseline,
    string? AuthorId = null, LineGeometrySnapshot? ExpectedGeometry = null);

public sealed record OrientationRequest(TextDirection? Direction = null, string? Script = null, string? AuthorId = null);

public sealed record ReadingOrderRequest(IReadOnlyList<EntityId> RegionIds, string? AuthorId = null,
    IReadOnlyList<EntityId>? ExpectedRegionIds = null);

public sealed record LineOrderRequest(IReadOnlyList<EntityId> LineIds, string? AuthorId = null,
    IReadOnlyList<EntityId>? ExpectedLineIds = null);

public sealed record SplitLineRequest(double Y, string? AuthorId = null);

public sealed record MergeLinesRequest(string OtherLineId, string? AuthorId = null);

public sealed record AddLineRequest(IReadOnlyList<PointD> Polygon, IReadOnlyList<PointD> Baseline, EntityId? RegionId = null, string? AuthorId = null);

/// <summary>Server-side credential resolution: environment variables only, referenced by name in settings (project-plan §2).</summary>
file sealed class EnvironmentCredentialSource : IAiCredentialSource
{
    public string? Resolve(string reference) => Environment.GetEnvironmentVariable(reference);
}

public partial class Program;
