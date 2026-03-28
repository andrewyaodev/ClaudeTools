# Power BI Agent Platform — API Reference

Complete reference for the Runtime HTTP API and MCP Server tools.

---

## Runtime HTTP API

Base URL: `http://localhost:5100`

---

### GET /health

Health check endpoint.

**Response** `200 OK`
```json
{"status": "healthy", "version": "0.1.0"}
```

---

### POST /api/project/open

Opens a PBIP project, creates a session with an exclusive lock, scans the project structure, and returns a manifest.

**Request Body**
```json
{
  "path": "C:/projects/my-report"    // Required. Absolute path to directory containing .pbip file
}
```

**Response** `200 OK`
```json
{
  "sessionId": "sess-20260326-a1b2c3",
  "manifest": {
    "projectRoot": "C:\\projects\\my-report",
    "pbipFile": "MyReport.pbip",
    "report": {
      "path": "MyReport.Report",
      "format": "PBIR",
      "themePath": "StaticResources/SharedResources/BaseThemes/theme.json",
      "pages": ["Overview"]
    },
    "model": {
      "path": "MyReport.SemanticModel",
      "format": "TMDL",
      "tables": ["Sales", "Date", "Product"],
      "measures": ["Total Revenue"]
    },
    "featureFlags": {
      "pbirEnabled": true,
      "tmdlEnabled": true,
      "desktopFallbackEnabled": false
    },
    "warnings": []
  },
  "warnings": []
}
```

**Error Responses**

| Status | Error Code | Condition |
|---|---|---|
| 400 | PBI-MCP-001 | Invalid JSON body |
| 400 | PBI-MCP-002 | Missing `path` field |
| 400 | PBI-PROJ-001 | No .pbip file in directory |
| 400 | PBI-PROJ-003 | Another session already active for this project |

---

### POST /api/project/scan

Scans a project without creating a session. Use this for read-only inspection.

**Request Body**
```json
{
  "path": "C:/projects/my-report"
}
```

**Response** `200 OK` — Same manifest format as `/api/project/open`, without `sessionId`.

---

### POST /api/model/describe

Returns the semantic model structure: tables, columns, measures, and relationships.

**Request Body**
```json
{
  "sessionId": "sess-20260326-a1b2c3"    // Required
}
```

**Response** `200 OK`
```json
{
  "tables": [
    {
      "name": "Sales",
      "columns": [
        {"name": "OrderDate", "dataType": "dateTime"},
        {"name": "Revenue", "dataType": "double"},
        {"name": "Quantity", "dataType": "int64"},
        {"name": "ProductKey", "dataType": "int64"}
      ],
      "measures": [
        {
          "name": "Total Revenue",
          "expression": "SUM(Sales[Revenue])",
          "formatString": "#,##0.00"
        }
      ]
    }
  ],
  "relationships": [
    {
      "fromColumn": "Sales.OrderDate",
      "toColumn": "Date.Date"
    }
  ]
}
```

**Error Responses**

| Status | Error Code | Condition |
|---|---|---|
| 400 | PBI-SESS-002 | Session not found |
| 400 | PBI-TMDL-003 | No semantic model in manifest |

---

### POST /api/model/apply-tmdl

Applies TMDL operations (currently: create measures). Each operation is executed independently; partial success is possible. Supports `dryRun` (preview changes without writing) and `readOnly` (reject mutations).

**Request Body**
```json
{
  "sessionId": "sess-20260326-a1b2c3",
  "dryRun": false,
  "readOnly": false,
  "operations": [
    {
      "type": "createMeasure",
      "tableName": "Sales",
      "name": "Average Revenue",
      "expression": "AVERAGE(Sales[Revenue])",
      "formatString": "#,##0.00"           // Optional
    }
  ]
}
```

**Global options**

| Field | Type | Default | Description |
|---|---|---|---|
| `dryRun` | boolean | `false` | Generate PatchSet without writing files |
| `readOnly` | boolean | `false` | Reject all mutations (returns PBI-MCP-003) |

**Operation: createMeasure**

| Field | Type | Required | Description |
|---|---|---|---|
| `type` | string | Yes | Must be `"createMeasure"` |
| `tableName` | string | Yes | Target table name |
| `name` | string | Yes | Measure name (must be unique in model) |
| `expression` | string | Yes | DAX expression |
| `formatString` | string | No | DAX format string (e.g., `"#,##0.00"`, `"0.0%"`) |

**Response** `200 OK`
```json
{
  "results": [
    {
      "success": true,
      "patchSet": {
        "patchSetId": "guid",
        "generatedBy": "tmdl-engine",
        "targetFiles": [
          {
            "relativePath": "MyReport.SemanticModel\\definition\\tables\\Sales.tmdl",
            "action": "modify",
            "contentBefore": "...",
            "contentAfter": "..."
          }
        ]
      }
    }
  ]
}
```

**Per-operation Error Codes**

| Error Code | Condition |
|---|---|
| PBI-TMDL-002 | Duplicate measure name |
| PBI-TMDL-003 | Table not found |

---

### POST /api/report/describe

Returns the report structure: pages, visuals, field bindings, and theme info.

**Request Body**
```json
{
  "sessionId": "sess-20260326-a1b2c3"
}
```

**Response** `200 OK`
```json
{
  "format": "PBIR",
  "themeName": "default-theme",
  "pages": [
    {
      "id": "page-001",
      "name": "Overview",
      "visuals": [
        {
          "id": "visual-001",
          "type": "clusteredBarChart",
          "title": "Revenue by Product",
          "position": {
            "x": 20,
            "y": 20,
            "width": 600,
            "height": 400
          },
          "fieldBindings": {
            "category": "Product.ProductName",
            "values": "Sales.Revenue"
          }
        }
      ]
    }
  ]
}
```

---

### POST /api/report/generate-page

Generates a new report page with auto-positioned visuals. Supports `dryRun` and `readOnly`.

**Request Body**
```json
{
  "sessionId": "sess-20260326-a1b2c3",
  "pageName": "Sales Dashboard",                // Required. Must be unique.
  "dryRun": false,                               // Optional. Preview without writing.
  "layout": "dashboard",                         // Optional. "dashboard" (default) or "grid"
  "visuals": [                                   // Optional. Array of visual specs.
    {
      "type": "card",                            // Required. Visual type string.
      "title": "Total Revenue",                  // Optional.
      "fields": {                                // Optional. Role → field reference.
        "values": "Sales.Total Revenue"
      }
    }
  ]
}
```

**Layout Types**

| Layout | Behavior |
|---|---|
| `dashboard` | First 2 visuals in a KPI header row (y=20, h=100); remaining in 2-column grid below |
| `grid` | All visuals in an auto-sized square grid (cols = ceil(sqrt(n))) |

**Visual Spec**

| Field | Type | Required | Description |
|---|---|---|---|
| `type` | string | Yes | Visual type (e.g., `card`, `clusteredBarChart`, `lineChart`, `table`) |
| `title` | string | No | Visual title text |
| `fields` | object | No | Data role name → `Table.Column` or `Table.Measure` reference |

**Response** `200 OK`
```json
{
  "patchSet": {
    "patchSetId": "guid",
    "generatedBy": "pbir-engine",
    "targetFormatVersion": "4.0",
    "targetFiles": [
      {
        "relativePath": "MyReport.Report\\definition\\pages\\page-abc123\\page.json",
        "action": "create",
        "contentAfter": "{\"name\":\"Sales Dashboard\",\"displayOption\":\"fitToPage\",\"width\":1280,\"height\":720}"
      },
      {
        "relativePath": "MyReport.Report\\definition\\pages\\page-abc123\\visuals\\visual-def456.json",
        "action": "create",
        "contentAfter": "..."
      }
    ]
  }
}
```

**Error Responses**

| Status | Error Code | Condition |
|---|---|---|
| 400 | PBI-PBIR-001 | No Report directory found |
| 400 | PBI-PBIR-003 | Duplicate page name |

---

### POST /api/validate/run

Runs validation on the project within a session.

**Request Body**
```json
{
  "sessionId": "sess-20260326-a1b2c3",
  "profile": "standard",      // Optional. Default: "standard". Options: quick, standard, strict, publish-ready
  "scope": null                // Optional. Reserved for future file-level scoping.
}
```

**Response** `200 OK`
```json
{
  "profile": "standard",
  "passed": true,
  "issues": []
}
```

**Response with Issues**
```json
{
  "profile": "strict",
  "passed": false,
  "issues": [
    {
      "ruleId": "PBI-VALD-002",
      "severity": "error",
      "message": "Visual references non-existent field 'Sales.NonExistent'",
      "file": "MyReport.Report\\definition\\pages\\page-001\\visuals\\visual-001.json"
    },
    {
      "ruleId": "PBI-VALD-004",
      "severity": "error",
      "message": "Missing required field 'name'",
      "file": "MyReport.Report\\definition\\pages\\page-002\\page.json"
    }
  ]
}
```

**Validation Rules**

| Rule ID | Severity | Profile | Description |
|---|---|---|---|
| PBI-VALD-002 | error | standard+ | Field reference in visual does not exist in model |
| PBI-VALD-003 | error | standard+ | Duplicate measure name across tables |
| PBI-VALD-004 | error | quick+ | Missing required JSON field |
| PBI-VALD-005 | error | quick+ | Invalid JSON syntax |
| PBI-VALD-006 | error | quick+ | Invalid TMDL syntax |

---

### POST /api/session/close

Closes a session, releases the project lock, and deletes the lock file.

**Request Body**
```json
{
  "sessionId": "sess-20260326-a1b2c3"
}
```

**Response** `200 OK`
```json
{"closed": true}
```

---

## MCP Server Tools

The MCP server wraps the HTTP API in JSON-RPC 2.0 over stdio. Each tool maps to one API endpoint.

### Tool: pbi-project-open

```json
{
  "name": "pbi-project-open",
  "arguments": {"path": "C:/projects/my-report"}
}
```

### Tool: pbi-project-scan

```json
{
  "name": "pbi-project-scan",
  "arguments": {"path": "C:/projects/my-report"}
}
```

### Tool: pbi-model-describe

```json
{
  "name": "pbi-model-describe",
  "arguments": {"sessionId": "sess-20260326-a1b2c3"}
}
```

### Tool: pbi-model-apply_tmdl

```json
{
  "name": "pbi-model-apply_tmdl",
  "arguments": {
    "sessionId": "sess-20260326-a1b2c3",
    "operations": [
      {
        "type": "createMeasure",
        "tableName": "Sales",
        "name": "Total Qty",
        "expression": "SUM(Sales[Quantity])"
      }
    ]
  }
}
```

### Tool: pbi-report-describe

```json
{
  "name": "pbi-report-describe",
  "arguments": {"sessionId": "sess-20260326-a1b2c3"}
}
```

### Tool: pbi-report-generate_page

```json
{
  "name": "pbi-report-generate_page",
  "arguments": {
    "sessionId": "sess-20260326-a1b2c3",
    "pageName": "Dashboard",
    "layout": "dashboard",
    "visuals": [
      {"type": "card", "title": "KPI", "fields": {"values": "Sales.Revenue"}}
    ]
  }
}
```

### Tool: pbi-validate-run

```json
{
  "name": "pbi-validate-run",
  "arguments": {
    "sessionId": "sess-20260326-a1b2c3",
    "profile": "standard"
  }
}
```

---

## JSON-RPC Protocol

The MCP server uses JSON-RPC 2.0. Example request/response over stdio:

**Request (stdin)**
```json
{"jsonrpc": "2.0", "id": 1, "method": "tools/list", "params": {}}
```

**Response (stdout)**
```json
{"jsonrpc": "2.0", "id": 1, "result": {"tools": [{"name": "pbi-project-open", "description": "...", "inputSchema": {...}}, ...]}}
```

**Tool call request**
```json
{"jsonrpc": "2.0", "id": 2, "method": "tools/call", "params": {"name": "pbi-project-open", "arguments": {"path": "C:/projects/my-report"}}}
```

**Tool call response**
```json
{"jsonrpc": "2.0", "id": 2, "result": {"content": [{"type": "text", "text": "{\"sessionId\": \"...\", ...}"}]}}
```

---

## Common Error Response Format

All API errors return HTTP 400 with:

```json
{
  "error": "PBI-XXXX-NNN",
  "message": "Human-readable error description"
}
```
