using System.Text.Json;
using PowerBIAgent.Runtime.Audit;
using PowerBIAgent.Runtime.Config;
using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.Desktop;
using PowerBIAgent.Runtime.ExternalTools;
using PowerBIAgent.Runtime.PBIR;
using PowerBIAgent.Runtime.ProjectModel;
using PowerBIAgent.Runtime.Publish;
using PowerBIAgent.Runtime.TMDL;
using PowerBIAgent.Runtime.Validation;

var builder = WebApplication.CreateBuilder(args);

// Default to port 5100 unless overridden by command-line or env
builder.WebHost.UseUrls(
    Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://localhost:5100");

// Register all services
builder.Services.AddSingleton<IConfigReader, ConfigReader>();
builder.Services.AddSingleton<IAuditLogger, AuditLogger>();
builder.Services.AddSingleton<IProjectScanner, ProjectScanner>();
builder.Services.AddSingleton<ISessionManager, SessionManager>();
builder.Services.AddSingleton<IExecutionEngine, ExecutionEngine>();
builder.Services.AddSingleton<IPatchSetApplier, PatchSetApplier>();
builder.Services.AddSingleton<IPbirEngine, PbirEngine>();
builder.Services.AddSingleton<ITmdlEngine, TmdlEngine>();
builder.Services.AddSingleton<IValidationOrchestrator, ValidationOrchestrator>();
builder.Services.AddSingleton<IToolBridge, ToolBridge>();
builder.Services.AddSingleton<IDesktopAdapter, DesktopAdapter>();
builder.Services.AddSingleton<IPublishAdapter, PublishAdapter>();

var app = builder.Build();

// Health endpoint
app.MapGet("/health", () => Results.Ok(new { status = "healthy", version = "0.1.0" }));

// API endpoints for MCP server to call
app.MapPost("/api/project/open", async (HttpContext ctx, ISessionManager sessions, IAuditLogger audit) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("path", out var pathProp) || pathProp.GetString() is not { Length: > 0 } path)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: path" });

    var openReadOnly = body.TryGetProperty("readOnly", out var oroProp) && oroProp.GetBoolean();

    try
    {
        var session = await sessions.CreateSessionAsync(path);
        session.ReadOnly = openReadOnly;
        return Results.Ok(new { sessionId = session.SessionId, manifest = session.Manifest, warnings = session.Manifest?.Warnings });
    }
    catch (AgentException ex)
    {
        return Results.BadRequest(new { error = ex.ErrorCode, message = ex.Message });
    }
});

app.MapPost("/api/project/scan", async (HttpContext ctx, IProjectScanner scanner) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("path", out var pathProp) || pathProp.GetString() is not { Length: > 0 } path)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: path" });

    try
    {
        var manifest = await scanner.ScanAsync(path);
        return Results.Ok(new { manifest, warnings = manifest.Warnings });
    }
    catch (AgentException ex)
    {
        return Results.BadRequest(new { error = ex.ErrorCode, message = ex.Message });
    }
});

app.MapPost("/api/model/describe", async (HttpContext ctx, ISessionManager sessions, ITmdlEngine tmdl) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("sessionId", out var sidProp) || sidProp.GetString() is not { Length: > 0 } sessionId)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: sessionId" });

    var session = await sessions.GetSessionAsync(sessionId);
    if (session?.Manifest == null)
        return Results.BadRequest(new { error = "PBI-SESS-002", message = "Session not found" });

    var summary = await tmdl.DescribeModelAsync(session.Manifest);
    return Results.Ok(summary);
});

app.MapPost("/api/model/apply-tmdl", async (HttpContext ctx, ISessionManager sessions, ITmdlEngine tmdl,
    IPatchSetApplier applier, IValidationOrchestrator validator, IProjectScanner scanner, IAuditLogger audit) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("sessionId", out var sidProp) || sidProp.GetString() is not { Length: > 0 } sessionId)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: sessionId" });

    var session = await sessions.GetSessionAsync(sessionId);
    if (session?.Manifest == null)
        return Results.BadRequest(new { error = "PBI-SESS-002", message = "Session not found" });

    // readOnly mode — reject mutations (per-request or session-level)
    var readOnly = (body.TryGetProperty("readOnly", out var ro) && ro.GetBoolean()) || session.ReadOnly;
    if (readOnly)
        return Results.BadRequest(new { error = "PBI-MCP-003", message = "Session is read-only; mutations are not allowed" });

    var dryRun = body.TryGetProperty("dryRun", out var dr) && dr.GetBoolean();

    if (!body.TryGetProperty("operations", out var operations) || operations.ValueKind != JsonValueKind.Array)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing or invalid field: operations (expected array)" });

    var results = new List<object>();

    foreach (var op in operations.EnumerateArray())
    {
        if (!op.TryGetProperty("type", out var typeProp))
            continue;

        var opType = typeProp.GetString();
        if (opType == "createMeasure")
        {
            if (!op.TryGetProperty("tableName", out var tn) || tn.GetString() is not { Length: > 0 } tableName)
            { results.Add(new { success = false, error = "PBI-MCP-002", message = "Missing tableName" }); continue; }
            if (!op.TryGetProperty("name", out var nm) || nm.GetString() is not { Length: > 0 } name)
            { results.Add(new { success = false, error = "PBI-MCP-002", message = "Missing name" }); continue; }
            if (!op.TryGetProperty("expression", out var expr) || expr.GetString() is not { Length: > 0 } expression)
            { results.Add(new { success = false, error = "PBI-MCP-002", message = "Missing expression" }); continue; }

            var measure = new MeasureDefinition
            {
                Name = name,
                Expression = expression
            };
            if (op.TryGetProperty("formatString", out var fmt))
                measure.FormatString = fmt.GetString();

            try
            {
                // Generate PatchSet without writing to disk
                var patchSet = await tmdl.CreateMeasureAsync(session.ProjectPath, tableName, measure, applyToDisk: false);

                if (!dryRun)
                {
                    // Apply patch set to disk first
                    await applier.ApplyAsync(session.ProjectPath, patchSet);

                    // Validation gate: re-scan and validate the post-mutation state
                    var updatedManifest = await scanner.ScanAsync(session.ProjectPath);
                    var validationResult = validator.ValidateProject(updatedManifest, "standard");
                    if (!validationResult.Passed)
                    {
                        var errors = validationResult.Issues.Where(i => i.Severity == "error").ToList();
                        if (errors.Any())
                        {
                            // Rollback the applied changes
                            await applier.RollbackAsync(session.ProjectPath, patchSet);
                            results.Add(new { success = false, error = "PBI-VALD-001", message = "Post-write validation failed; changes rolled back", validationResult, patchSet });
                            continue;
                        }
                    }
                }

                // Audit
                await audit.LogAsync(new AuditEvent
                {
                    Actor = "agent",
                    Action = dryRun ? "model.createMeasure.dryRun" : "model.createMeasure",
                    Target = $"{tableName}.{name}",
                    Outcome = "success",
                    SessionId = sessionId,
                    ProjectPath = session.ProjectPath,
                    RiskLevel = "medium"
                });

                results.Add(new { success = true, dryRun, patchSet });
            }
            catch (AgentException ex)
            {
                await audit.LogAsync(new AuditEvent
                {
                    Actor = "agent",
                    Action = "model.createMeasure",
                    Target = $"{tableName}.{name}",
                    Outcome = "failure",
                    SessionId = sessionId,
                    ProjectPath = session.ProjectPath,
                    ErrorCode = ex.ErrorCode,
                    RiskLevel = "medium"
                });
                results.Add(new { success = false, error = ex.ErrorCode, message = ex.Message });
            }
        }
    }

    return Results.Ok(new { results });
});

app.MapPost("/api/report/describe", async (HttpContext ctx, ISessionManager sessions, IPbirEngine pbir) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("sessionId", out var sidProp) || sidProp.GetString() is not { Length: > 0 } sessionId)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: sessionId" });

    var session = await sessions.GetSessionAsync(sessionId);
    if (session?.Manifest == null)
        return Results.BadRequest(new { error = "PBI-SESS-002", message = "Session not found" });

    var summary = await pbir.DescribeReportAsync(session.Manifest);
    return Results.Ok(summary);
});

app.MapPost("/api/report/generate-page", async (HttpContext ctx, ISessionManager sessions, IPbirEngine pbir,
    IPatchSetApplier applier, IValidationOrchestrator validator, IProjectScanner scanner, IAuditLogger audit) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("sessionId", out var sidProp) || sidProp.GetString() is not { Length: > 0 } sessionId)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: sessionId" });

    var session = await sessions.GetSessionAsync(sessionId);
    if (session?.Manifest == null)
        return Results.BadRequest(new { error = "PBI-SESS-002", message = "Session not found" });

    // readOnly mode — reject mutations (per-request or session-level)
    var readOnly = (body.TryGetProperty("readOnly", out var ro) && ro.GetBoolean()) || session.ReadOnly;
    if (readOnly)
        return Results.BadRequest(new { error = "PBI-MCP-003", message = "Session is read-only; mutations are not allowed" });

    var dryRun = body.TryGetProperty("dryRun", out var dr) && dr.GetBoolean();

    if (!body.TryGetProperty("pageName", out var pnProp) || pnProp.GetString() is not { Length: > 0 } pageName)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: pageName" });

    var layout = body.TryGetProperty("layout", out var l) ? l.GetString() ?? "dashboard" : "dashboard";
    var visualSpecs = new List<VisualSpec>();

    if (body.TryGetProperty("visuals", out var visuals) && visuals.ValueKind == JsonValueKind.Array)
    {
        foreach (var v in visuals.EnumerateArray())
        {
            if (!v.TryGetProperty("type", out var vt) || vt.GetString() is not { Length: > 0 } visualType)
                continue;

            var spec = new VisualSpec
            {
                Type = visualType,
                Title = v.TryGetProperty("title", out var t) ? t.GetString() : null
            };
            if (v.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object)
            {
                foreach (var f in fields.EnumerateObject())
                {
                    var fv = f.Value.GetString();
                    if (fv != null) spec.Fields[f.Name] = fv;
                }
            }
            visualSpecs.Add(spec);
        }
    }

    try
    {
        // Generate PatchSet without writing to disk
        var patchSet = await pbir.GeneratePageAsync(session.ProjectPath, pageName, layout, visualSpecs, applyToDisk: false);

        if (!dryRun)
        {
            // Apply patch set to disk first
            await applier.ApplyAsync(session.ProjectPath, patchSet);

            // Validation gate: re-scan and validate the post-mutation state
            var updatedManifest = await scanner.ScanAsync(session.ProjectPath);
            var validationResult = validator.ValidateProject(updatedManifest, "standard");
            if (!validationResult.Passed)
            {
                var errors = validationResult.Issues.Where(i => i.Severity == "error").ToList();
                if (errors.Any())
                {
                    // Rollback the applied changes
                    await applier.RollbackAsync(session.ProjectPath, patchSet);
                    return Results.Ok(new { success = false, error = "PBI-VALD-001", message = "Post-write validation failed; changes rolled back", validationResult, patchSet });
                }
            }
        }

        // Audit
        await audit.LogAsync(new AuditEvent
        {
            Actor = "agent",
            Action = dryRun ? "report.generatePage.dryRun" : "report.generatePage",
            Target = pageName,
            Outcome = "success",
            SessionId = sessionId,
            ProjectPath = session.ProjectPath,
            RiskLevel = "medium"
        });

        return Results.Ok(new { dryRun, patchSet });
    }
    catch (AgentException ex)
    {
        await audit.LogAsync(new AuditEvent
        {
            Actor = "agent",
            Action = "report.generatePage",
            Target = pageName,
            Outcome = "failure",
            SessionId = sessionId,
            ProjectPath = session.ProjectPath,
            ErrorCode = ex.ErrorCode,
            RiskLevel = "medium"
        });
        return Results.BadRequest(new { error = ex.ErrorCode, message = ex.Message });
    }
});

app.MapPost("/api/validate/run", async (HttpContext ctx, ISessionManager sessions, IValidationOrchestrator validator, IAuditLogger audit) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("sessionId", out var sidProp) || sidProp.GetString() is not { Length: > 0 } sessionId)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: sessionId" });

    var session = await sessions.GetSessionAsync(sessionId);
    var projectPath = session?.ProjectPath;

    var profile = body.TryGetProperty("profile", out var p) ? p.GetString() ?? "standard" : "standard";
    var scope = body.TryGetProperty("scope", out var s) ? s.GetString() : null;

    try
    {
        var result = await validator.ValidateAsync(sessionId, profile, scope);

        await audit.LogAsync(new AuditEvent
        {
            Actor = "agent",
            Action = "validate.run",
            Target = $"profile={profile}",
            Outcome = result.Passed ? "success" : "failure",
            SessionId = sessionId,
            ProjectPath = projectPath,
            RiskLevel = "low"
        });

        return Results.Ok(result);
    }
    catch (AgentException ex)
    {
        return Results.BadRequest(new { error = ex.ErrorCode, message = ex.Message });
    }
});

app.MapPost("/api/session/close", async (HttpContext ctx, ISessionManager sessions) =>
{
    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body); }
    catch (JsonException) { return Results.BadRequest(new { error = "PBI-MCP-001", message = "Invalid JSON in request body" }); }

    if (!body.TryGetProperty("sessionId", out var sidProp) || sidProp.GetString() is not { Length: > 0 } sessionId)
        return Results.BadRequest(new { error = "PBI-MCP-002", message = "Missing required field: sessionId" });

    await sessions.CloseSessionAsync(sessionId);
    return Results.Ok(new { closed = true });
});

app.Run();

/// <summary>Partial class to support WebApplicationFactory in integration tests.</summary>
public partial class Program { }
