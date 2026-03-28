# Power BI Agent MCP Server

Model Context Protocol (MCP) server that exposes Power BI Agent tools to Claude Code and Copilot CLI via stdio JSON-RPC transport.

## Start the Server

```bash
dotnet run --project src/McpServer/McpServer.csproj
```

The MCP server reads JSON-RPC messages from stdin and writes responses to stdout. It forwards tool calls to the Runtime Host via HTTP.

## Environment Variables

| Variable | Default | Description |
|----------|---------|-------------|
| `PBI_RUNTIME_URL` | `http://localhost:5100` | Runtime Host base URL |

## Tool Catalog

### pbi-project-open

Opens a PBIP project and creates an agent session.

**Input:**
```json
{ "path": "/path/to/project", "readOnly": false }
```

**Output:**
```json
{ "sessionId": "sess-...", "manifest": {...}, "warnings": [] }
```

### pbi-project-scan

Scans a project without creating a session.

**Input:**
```json
{ "path": "/path/to/project" }
```

### pbi-model-describe

Returns structured model summary (tables, columns, measures, relationships).

**Input:**
```json
{ "sessionId": "sess-..." }
```

### pbi-model-apply_tmdl

Applies TMDL operations (e.g., create measures).

**Input:**
```json
{
  "sessionId": "sess-...",
  "operations": [
    { "type": "createMeasure", "tableName": "Sales", "name": "YoY Growth", "expression": "..." }
  ]
}
```

### pbi-report-describe

Returns report structure (pages, visuals, field bindings).

**Input:**
```json
{ "sessionId": "sess-..." }
```

### pbi-report-generate_page

Generates a new report page with layout and visuals.

**Input:**
```json
{
  "sessionId": "sess-...",
  "pageName": "Dashboard",
  "layout": "dashboard",
  "visuals": [
    { "type": "card", "title": "Revenue", "fields": { "value": "Sales.TotalRevenue" } }
  ]
}
```

### pbi-validate-run

Runs validation at the specified profile level.

**Input:**
```json
{ "sessionId": "sess-...", "profile": "standard" }
```
