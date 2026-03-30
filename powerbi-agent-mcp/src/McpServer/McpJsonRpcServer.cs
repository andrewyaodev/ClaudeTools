using System.Text.Json;
using System.Text.Json.Serialization;

namespace PowerBIAgent.McpServer;

/// <summary>
/// MCP JSON-RPC server over stdio transport.
/// </summary>
public class McpJsonRpcServer
{
    private readonly HttpClient _http;
    private readonly string _runtimeBaseUrl;

    private static readonly ToolDefinition[] Tools = new[]
    {
        new ToolDefinition
        {
            Name = "pbi-project-open",
            Description = "Opens a Power BI project and creates a session",
            InputSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["path"] = new { type = "string", description = "Path to the PBIP project directory" },
                    ["readOnly"] = new { type = "boolean", description = "Open in read-only mode (mutations will be rejected)" }
                },
                required = new[] { "path" }
            }
        },
        new ToolDefinition
        {
            Name = "pbi-project-scan",
            Description = "Scans a Power BI project without creating a session",
            InputSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["path"] = new { type = "string", description = "Path to the PBIP project directory" }
                },
                required = new[] { "path" }
            }
        },
        new ToolDefinition
        {
            Name = "pbi-model-describe",
            Description = "Returns a structured description of the semantic model",
            InputSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["sessionId"] = new { type = "string" },
                    ["includeExpressions"] = new { type = "boolean" },
                    ["tableFilter"] = new { type = "string" }
                },
                required = new[] { "sessionId" }
            }
        },
        new ToolDefinition
        {
            Name = "pbi-model-apply_tmdl",
            Description = "Applies TMDL operations (create measures, etc.) to the model",
            InputSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["sessionId"] = new { type = "string" },
                    ["operations"] = new { type = "array", description = "List of TMDL operations", items = new { type = "object", properties = new Dictionary<string, object> { ["type"] = new { type = "string", description = "Operation type (e.g. createMeasure)" }, ["tableName"] = new { type = "string", description = "Target table name" }, ["name"] = new { type = "string", description = "Measure name" }, ["expression"] = new { type = "string", description = "DAX expression" }, ["formatString"] = new { type = "string", description = "Format string" } }, required = new[] { "type" } } },
                    ["dryRun"] = new { type = "boolean", description = "Preview changes without writing to disk" },
                    ["readOnly"] = new { type = "boolean", description = "Reject mutations (returns PBI-MCP-003)" }
                },
                required = new[] { "sessionId", "operations" }
            }
        },
        new ToolDefinition
        {
            Name = "pbi-report-describe",
            Description = "Returns a structured description of the report",
            InputSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["sessionId"] = new { type = "string" }
                },
                required = new[] { "sessionId" }
            }
        },
        new ToolDefinition
        {
            Name = "pbi-report-generate_page",
            Description = "Generates a new report page with specified layout and visuals. IMPORTANT: Each visual MUST include a 'fields' object that maps data roles to 'Table.Column' or 'Table.Measure' references from the semantic model. Use pbi.model.describe to discover available tables, columns, and measures first. Example fields: {\"category\": \"Products.Product category\", \"value\": \"Sales.Revenue\"}. Common role names: 'category' (dimension axis), 'value' (measure/Y axis), 'values' (for card visuals), 'legend' (series grouping).",
            InputSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["sessionId"] = new { type = "string", description = "Session ID from pbi.project.open" },
                    ["pageName"] = new { type = "string", description = "Display name for the new page" },
                    ["layout"] = new { type = "string", description = "Layout type: 'dashboard' (KPI row + grid) or 'grid' (equal cells). Default: dashboard", @enum = new[] { "dashboard", "grid" } },
                    ["visuals"] = new
                    {
                        type = "array",
                        description = "List of visuals to create on the page. Each visual MUST have 'type' and 'fields'.",
                        items = new
                        {
                            type = "object",
                            properties = new Dictionary<string, object>
                            {
                                ["type"] = new { type = "string", description = "Visual type: card, clusteredBarChart, barChart, lineChart, clusteredColumnChart, pieChart, donutChart, table, matrix, treemap, map, filledMap, funnel, gauge, multiRowCard, areaChart, stackedBarChart, stackedColumnChart, waterfallChart, scatter, ribbon, decompositionTree, keyInfluencers, anomalyDetection" },
                                ["title"] = new { type = "string", description = "Display title shown above the visual" },
                                ["fields"] = new
                                {
                                    type = "object",
                                    description = "Data bindings mapping role names to 'Table.ColumnOrMeasure' references. Role names: 'category' (dimension/axis), 'value' (measure/Y-axis), 'values' (for card visuals), 'legend' (series). Values must reference existing tables and columns/measures from the semantic model (use pbi.model.describe to discover them).",
                                    additionalProperties = new { type = "string" }
                                }
                            },
                            required = new[] { "type", "fields" }
                        }
                    },
                    ["dryRun"] = new { type = "boolean", description = "Preview changes without writing to disk" },
                    ["readOnly"] = new { type = "boolean", description = "Reject mutations (returns PBI-MCP-003)" }
                },
                required = new[] { "sessionId", "pageName", "visuals" }
            }
        },
        new ToolDefinition
        {
            Name = "pbi-validate-run",
            Description = "Runs validation on the project",
            InputSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["sessionId"] = new { type = "string" },
                    ["profile"] = new { type = "string", @enum = new[] { "quick", "standard", "strict", "publish-ready" } },
                    ["scope"] = new { type = "string" }
                },
                required = new[] { "sessionId" }
            }
        }
    };

    /// <summary>Maps MCP tool names to runtime API endpoints.</summary>
    private static readonly Dictionary<string, string> ToolEndpoints = new()
    {
        ["pbi-project-open"] = "/api/project/open",
        ["pbi-project-scan"] = "/api/project/scan",
        ["pbi-model-describe"] = "/api/model/describe",
        ["pbi-model-apply_tmdl"] = "/api/model/apply-tmdl",
        ["pbi-report-describe"] = "/api/report/describe",
        ["pbi-report-generate_page"] = "/api/report/generate-page",
        ["pbi-validate-run"] = "/api/validate/run",
    };

    /// <summary>Creates a new MCP server.</summary>
    public McpJsonRpcServer()
    {
        _runtimeBaseUrl = Environment.GetEnvironmentVariable("PBI_RUNTIME_URL") ?? "http://localhost:5100";
        _http = new HttpClient { BaseAddress = new Uri(_runtimeBaseUrl) };
    }

    /// <summary>Runs the MCP server, reading from stdin and writing to stdout.</summary>
    public async Task RunAsync()
    {
        using var reader = new StreamReader(Console.OpenStandardInput());

        while (true)
        {
            var line = await reader.ReadLineAsync();
            if (line == null) break; // EOF
            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                var request = JsonSerializer.Deserialize<JsonElement>(line);

                // JSON-RPC 2.0: notifications (no "id") must not receive a response
                bool isNotification = !request.TryGetProperty("id", out _);
                if (isNotification)
                {
                    // Silently accept notifications (e.g. notifications/initialized)
                    continue;
                }

                var response = await HandleRequestAsync(request);
                var responseJson = JsonSerializer.Serialize(response);
                Console.WriteLine(responseJson);
                Console.Out.Flush();
            }
            catch (Exception ex)
            {
                var error = new
                {
                    jsonrpc = "2.0",
                    id = (object?)null,
                    error = new { code = -32603, message = ex.Message }
                };
                Console.WriteLine(JsonSerializer.Serialize(error));
                Console.Out.Flush();
            }
        }
    }

    private async Task<object> HandleRequestAsync(JsonElement request)
    {
        var id = request.TryGetProperty("id", out var idProp) ? idProp.Clone() : (JsonElement?)null;
        var method = request.GetProperty("method").GetString();

        switch (method)
        {
            case "initialize":
                return new
                {
                    jsonrpc = "2.0",
                    id,
                    result = new
                    {
                        protocolVersion = "2024-11-05",
                        serverInfo = new { name = "pbi-agent", version = "0.1.0" },
                        capabilities = new { tools = new { } }
                    }
                };

            case "tools/list":
                return new
                {
                    jsonrpc = "2.0",
                    id,
                    result = new { tools = Tools }
                };

            case "tools/call":
                return await HandleToolCallAsync(id, request);

            default:
                return new
                {
                    jsonrpc = "2.0",
                    id,
                    error = new { code = -32601, message = $"Method not found: {method}" }
                };
        }
    }

    private async Task<object> HandleToolCallAsync(JsonElement? id, JsonElement request)
    {
        var @params = request.GetProperty("params");
        var toolName = @params.GetProperty("name").GetString()!;
        var arguments = @params.TryGetProperty("arguments", out var args) ? args : default;

        if (!ToolEndpoints.TryGetValue(toolName, out var endpoint))
        {
            return new
            {
                jsonrpc = "2.0",
                id,
                error = new { code = -32602, message = $"Unknown tool: {toolName}" }
            };
        }

        try
        {
            // Validate path inputs
            if (arguments.ValueKind != JsonValueKind.Undefined && arguments.TryGetProperty("path", out var path))
            {
                var pathStr = path.GetString();
                if (pathStr != null && (pathStr.Contains("..") || pathStr.Contains("~")))
                {
                    return new
                    {
                        jsonrpc = "2.0",
                        id,
                        result = new
                        {
                            content = new[] { new { type = "text", text = "Error: Path contains disallowed characters" } },
                            isError = true
                        }
                    };
                }
            }

            var content = new StringContent(
                arguments.ValueKind != JsonValueKind.Undefined ? arguments.GetRawText() : "{}",
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await _http.PostAsync(endpoint, content);
            var responseBody = await response.Content.ReadAsStringAsync();

            return new
            {
                jsonrpc = "2.0",
                id,
                result = new
                {
                    content = new[] { new { type = "text", text = responseBody } },
                    isError = !response.IsSuccessStatusCode
                }
            };
        }
        catch (Exception ex)
        {
            return new
            {
                jsonrpc = "2.0",
                id,
                result = new
                {
                    content = new[] { new { type = "text", text = $"Error: {ex.Message}" } },
                    isError = true
                }
            };
        }
    }
}

/// <summary>MCP tool definition.</summary>
public class ToolDefinition
{
    /// <summary>Tool name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Tool description.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>JSON Schema for tool inputs.</summary>
    [JsonPropertyName("inputSchema")]
    public object InputSchema { get; set; } = new { };
}
