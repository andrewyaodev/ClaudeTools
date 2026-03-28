# Power BI Agent Platform — Getting Started Guide

A step-by-step guide to install, configure, and use the Power BI Agent Platform to build and modify Power BI reports via Claude Code CLI.

---

## Table of Contents

1. [Prerequisites](#1-prerequisites)
2. [Installation](#2-installation)
3. [Quick Start — Your First Session](#3-quick-start--your-first-session)
4. [Working with the Runtime HTTP API](#4-working-with-the-runtime-http-api)
5. [Working with the MCP Server (Claude Code)](#5-working-with-the-mcp-server-claude-code)
6. [Claude Code Plugin & Skills](#6-claude-code-plugin--skills)
7. [Common Workflows (Step-by-Step)](#7-common-workflows-step-by-step)
8. [Configuration](#8-configuration)
9. [Validation Profiles](#9-validation-profiles)
10. [Error Code Reference](#10-error-code-reference)
11. [Troubleshooting](#11-troubleshooting)

---

## 1. Prerequisites

| Requirement | Version | Check Command |
|---|---|---|
| .NET SDK | 6.0 or later | `dotnet --version` |
| Git | any | `git --version` |
| Claude Code CLI | latest | `claude --version` |
| PowerShell (Windows) | 5.1+ | `$PSVersionTable.PSVersion` |

> **Note**: .NET 8 is recommended. The solution is compatible with .NET 6.0+.

### Optional

- **Python 3.8+** with `jsonschema` package — only needed to run contract schema validation
- **Power BI Desktop** — only needed for the Desktop Adapter (preview/screenshot feature, not yet available)

---

## 2. Installation

### 2.1 Clone the Repository

```bash
git clone <repository-url> powerbi-agent
cd powerbi-agent
```

### 2.2 Build the Runtime

```bash
cd powerbi-agent-runtime
dotnet build PowerBIAgent.Runtime.sln
```

Expected output:
```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### 2.3 Run the Tests (Optional but Recommended)

```bash
dotnet test PowerBIAgent.Runtime.sln
```

Expected output:
```
Passed!  - Failed: 0, Passed: 37, Skipped: 0, Total: 37  (Unit)
Passed!  - Failed: 0, Passed:  4, Skipped: 0, Total:  4  (Integration)
```

### 2.4 Start the Runtime API Server

```bash
dotnet run --project src/Runtime.Host/
```

The server starts on `http://localhost:5100`. Verify:

```bash
curl http://localhost:5100/health
```

Expected response:
```json
{"status":"healthy","version":"0.1.0"}
```

### 2.5 Install the Claude Code Plugin (Optional)

If you use Claude Code CLI, install the plugin:

```powershell
# From the repo root
powershell -ExecutionPolicy Bypass -File powerbi-agent-plugin-claude/install.ps1
```

This copies the plugin files to `~/.claude/plugins/powerbi-agent/`.

---

## 3. Quick Start — Your First Session

This walkthrough uses the included `simple-sales` sample project and the HTTP API directly with `curl`. Make sure the Runtime server is running on `http://localhost:5100`.

### Step 1: Open a Project

```bash
curl -X POST http://localhost:5100/api/project/open \
  -H "Content-Type: application/json" \
  -d "{\"path\": \"C:/path/to/powerbi-agent/powerbi-agent-samples/simple-sales\"}"
```

> **Important**: Replace the path with the actual absolute path to `powerbi-agent-samples/simple-sales` on your machine.

Response:
```json
{
  "sessionId": "sess-20260326-a1b2c3",
  "manifest": {
    "projectRoot": "C:\\path\\to\\simple-sales",
    "report": { "path": "SalesAnalytics.Report", "format": "PBIR" },
    "model": { "path": "SalesAnalytics.SemanticModel", "format": "TMDL" },
    "featureFlags": { "pbirEnabled": true, "tmdlEnabled": true }
  },
  "warnings": []
}
```

Save the `sessionId` — you will use it in all subsequent calls.

### Step 2: Describe the Semantic Model

```bash
curl -X POST http://localhost:5100/api/model/describe \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\"}"
```

Response:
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
        {"name": "Total Revenue", "expression": "SUM(Sales[Revenue])", "formatString": "#,##0.00"}
      ]
    },
    {"name": "Date", "columns": [...]},
    {"name": "Product", "columns": [...]}
  ],
  "relationships": [
    {"fromColumn": "Sales.OrderDate", "toColumn": "Date.Date"},
    {"fromColumn": "Sales.ProductKey", "toColumn": "Product.ProductKey"}
  ]
}
```

### Step 3: Create a New Measure

```bash
curl -X POST http://localhost:5100/api/model/apply-tmdl \
  -H "Content-Type: application/json" \
  -d '{
    "sessionId": "sess-20260326-a1b2c3",
    "operations": [
      {
        "type": "createMeasure",
        "tableName": "Sales",
        "name": "Average Revenue",
        "expression": "AVERAGE(Sales[Revenue])",
        "formatString": "#,##0.00"
      }
    ]
  }'
```

Response:
```json
{
  "results": [
    {
      "success": true,
      "patchSet": {
        "patchSetId": "...",
        "generatedBy": "tmdl-engine",
        "targetFiles": [
          {
            "relativePath": "SalesAnalytics.SemanticModel\\definition\\tables\\Sales.tmdl",
            "action": "modify"
          }
        ]
      }
    }
  ]
}
```

The measure is now appended to `Sales.tmdl`:
```
	measure 'Average Revenue' = AVERAGE(Sales[Revenue])
		formatString: #,##0.00
		lineageTag: msr-a1b2c3d4
```

### Step 4: Describe the Report

```bash
curl -X POST http://localhost:5100/api/report/describe \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\"}"
```

Response:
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
          "position": {"x": 20, "y": 20, "width": 600, "height": 400},
          "fieldBindings": {"category": "Product.ProductName", "values": "Sales.Revenue"}
        }
      ]
    }
  ]
}
```

### Step 5: Generate a New Page

```bash
curl -X POST http://localhost:5100/api/report/generate-page \
  -H "Content-Type: application/json" \
  -d '{
    "sessionId": "sess-20260326-a1b2c3",
    "pageName": "Sales Dashboard",
    "layout": "dashboard",
    "visuals": [
      {
        "type": "card",
        "title": "Total Revenue",
        "fields": {"values": "Sales.Total Revenue"}
      },
      {
        "type": "card",
        "title": "Average Revenue",
        "fields": {"values": "Sales.Average Revenue"}
      },
      {
        "type": "clusteredBarChart",
        "title": "Revenue by Product",
        "fields": {"category": "Product.ProductName", "values": "Sales.Revenue"}
      },
      {
        "type": "lineChart",
        "title": "Revenue Over Time",
        "fields": {"axis": "Date.Date", "values": "Sales.Revenue"}
      }
    ]
  }'
```

The dashboard layout engine places:
- 2 cards in the **KPI row** (top, y=20, height=100)
- 2 charts in the **main grid** (below, 2x2 layout)

### Step 6: Validate the Project

```bash
curl -X POST http://localhost:5100/api/validate/run \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\", \"profile\": \"standard\"}"
```

Response:
```json
{
  "profile": "standard",
  "passed": true,
  "issues": []
}
```

### Step 7: Close the Session

```bash
curl -X POST http://localhost:5100/api/session/close \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\"}"
```

---

## 4. Working with the Runtime HTTP API

### API Endpoint Reference

| Method | Endpoint | Request Body | Description |
|---|---|---|---|
| GET | `/health` | — | Health check |
| POST | `/api/project/open` | `{"path": "..."}` | Open project, create session |
| POST | `/api/project/scan` | `{"path": "..."}` | Scan project (no session) |
| POST | `/api/model/describe` | `{"sessionId": "..."}` | Describe semantic model |
| POST | `/api/model/apply-tmdl` | `{"sessionId": "...", "operations": [...]}` | Apply TMDL operations |
| POST | `/api/report/describe` | `{"sessionId": "..."}` | Describe report structure |
| POST | `/api/report/generate-page` | `{"sessionId": "...", "pageName": "...", ...}` | Generate a new page |
| POST | `/api/validate/run` | `{"sessionId": "...", "profile": "..."}` | Run validation |
| POST | `/api/session/close` | `{"sessionId": "..."}` | Close session, release lock |

### Mutation Options: `dryRun` and `readOnly`

Both `/api/model/apply-tmdl` and `/api/report/generate-page` support:

| Parameter | Type | Default | Description |
|---|---|---|---|
| `dryRun` | boolean | `false` | Generate the PatchSet and validate, but do not write files to disk |
| `readOnly` | boolean | `false` | Reject all mutations with `PBI-MCP-003` |

Example dry-run request:
```json
{
  "sessionId": "sess-20260326-a1b2c3",
  "dryRun": true,
  "operations": [
    {"type": "createMeasure", "tableName": "Sales", "name": "Test", "expression": "1+1"}
  ]
}
```

The response includes `"dryRun": true` and the full `patchSet` showing what _would_ be written.

### Operations for `/api/model/apply-tmdl`

Currently supported operation types in the `operations` array:

**createMeasure**
```json
{
  "type": "createMeasure",
  "tableName": "Sales",
  "name": "Total Quantity",
  "expression": "SUM(Sales[Quantity])",
  "formatString": "#,##0"
}
```

### Visual Spec for `/api/report/generate-page`

```json
{
  "type": "clusteredBarChart",
  "title": "My Chart Title",
  "fields": {
    "category": "Product.ProductName",
    "values": "Sales.Revenue"
  }
}
```

Supported visual types (any string is accepted, common types):
- `card` — single KPI value
- `clusteredBarChart` — bar chart
- `lineChart` — line/trend chart
- `table` — data table
- `pieChart` — pie/donut chart
- `matrix` — matrix/pivot table

---

## 5. Working with the MCP Server (Claude Code)

The MCP server exposes the same capabilities as the HTTP API, but over JSON-RPC 2.0 via stdio — designed for use with Claude Code CLI.

### 5.1 Start the MCP Server

```bash
# Terminal 1: Start the Runtime API first
cd powerbi-agent-runtime
dotnet run --project src/Runtime.Host/

# Terminal 2: Start the MCP server
cd powerbi-agent-mcp
PBI_RUNTIME_URL=http://localhost:5100 dotnet run --project src/McpServer/
```

The MCP server reads from stdin and writes to stdout using JSON-RPC 2.0.

### 5.2 MCP Tool Names

| MCP Tool | Maps to API Endpoint |
|---|---|
| `pbi-project-open` | `POST /api/project/open` |
| `pbi-project-scan` | `POST /api/project/scan` |
| `pbi-model-describe` | `POST /api/model/describe` |
| `pbi-model-apply_tmdl` | `POST /api/model/apply-tmdl` |
| `pbi-report-describe` | `POST /api/report/describe` |
| `pbi-report-generate_page` | `POST /api/report/generate-page` |
| `pbi-validate-run` | `POST /api/validate/run` |

### 5.3 Example JSON-RPC Calls (stdin)

**List available tools:**
```json
{"jsonrpc": "2.0", "id": 1, "method": "tools/list", "params": {}}
```

**Open a project:**
```json
{"jsonrpc": "2.0", "id": 2, "method": "tools/call", "params": {"name": "pbi-project-open", "arguments": {"path": "C:/projects/my-report"}}}
```

**Describe the model:**
```json
{"jsonrpc": "2.0", "id": 3, "method": "tools/call", "params": {"name": "pbi-model-describe", "arguments": {"sessionId": "sess-20260326-a1b2c3"}}}
```

---

## 6. Claude Code Plugin & Skills

### 6.1 Install the Plugin

```powershell
powershell -ExecutionPolicy Bypass -File powerbi-agent-plugin-claude/install.ps1
```

This installs:
- `plugin.json` — tells Claude Code to launch the MCP server
- 3 skills — pre-built workflow prompts
- 1 hook — auto-validates after TMDL/JSON writes

### 6.2 Available Skills

After installing the plugin, you can use these skills in Claude Code:

#### Skill: `build-report`
Generates a new Power BI report page from a natural language description.

```
claude> /build-report

> Build me a sales dashboard with total revenue, average order value,
> and a bar chart of revenue by product category
```

What it does internally:
1. Opens the project (`pbi-project-open`)
2. Scans the semantic model (`pbi-model-describe`)
3. Creates any missing measures (`pbi-model-apply_tmdl`)
4. Generates a new page with dashboard layout (`pbi-report-generate_page`)
5. Validates the result (`pbi-validate-run`)

#### Skill: `refactor-model`
Cleans up a semantic model — adds format strings, display folders, and descriptions.

```
claude> /refactor-model

> Clean up the Sales table — add proper format strings for currency columns,
> organize measures into display folders, and add descriptions
```

#### Skill: `audit-report`
Runs a quality audit on the project and reports findings.

```
claude> /audit-report

> Run a full quality check on this project
```

### 6.3 After-Write Hook

The plugin includes a hook that automatically runs quick validation after you edit `.tmdl` or `definition/*.json` files:

```bash
# Triggered automatically — you don't need to run this manually
# Hook script: powerbi-agent-plugin-claude/hooks/after-write.sh
```

---

## 7. Common Workflows (Step-by-Step)

### Workflow A: Add a KPI Measure and Dashboard Page

**Goal**: Add a "Year-over-Year Growth" measure and create a KPI dashboard.

```bash
# 1. Start the runtime
dotnet run --project powerbi-agent-runtime/src/Runtime.Host/

# 2. Open the project
curl -X POST http://localhost:5100/api/project/open \
  -H "Content-Type: application/json" \
  -d "{\"path\": \"C:/projects/my-sales-report\"}"
# Save the sessionId from the response

# 3. Check existing model structure
curl -X POST http://localhost:5100/api/model/describe \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"SESSION_ID\"}"

# 4. Create the YoY Growth measure
curl -X POST http://localhost:5100/api/model/apply-tmdl \
  -H "Content-Type: application/json" \
  -d '{
    "sessionId": "SESSION_ID",
    "operations": [
      {
        "type": "createMeasure",
        "tableName": "Sales",
        "name": "YoY Growth %",
        "expression": "DIVIDE([Total Revenue] - CALCULATE([Total Revenue], SAMEPERIODLASTYEAR(Date[Date])), CALCULATE([Total Revenue], SAMEPERIODLASTYEAR(Date[Date])))",
        "formatString": "0.0%"
      }
    ]
  }'

# 5. Generate the KPI dashboard page
curl -X POST http://localhost:5100/api/report/generate-page \
  -H "Content-Type: application/json" \
  -d '{
    "sessionId": "SESSION_ID",
    "pageName": "KPI Dashboard",
    "layout": "dashboard",
    "visuals": [
      {"type": "card", "title": "Total Revenue", "fields": {"values": "Sales.Total Revenue"}},
      {"type": "card", "title": "YoY Growth", "fields": {"values": "Sales.YoY Growth %"}},
      {"type": "lineChart", "title": "Revenue Trend", "fields": {"axis": "Date.Date", "values": "Sales.Revenue"}},
      {"type": "clusteredBarChart", "title": "Revenue by Product", "fields": {"category": "Product.ProductName", "values": "Sales.Revenue"}}
    ]
  }'

# 6. Validate
curl -X POST http://localhost:5100/api/validate/run \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"SESSION_ID\", \"profile\": \"standard\"}"

# 7. Close session
curl -X POST http://localhost:5100/api/session/close \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"SESSION_ID\"}"
```

### Workflow B: Validate an Existing Project for Errors

```bash
# 1. Scan the project (no session needed)
curl -X POST http://localhost:5100/api/project/scan \
  -H "Content-Type: application/json" \
  -d "{\"path\": \"C:/projects/my-report\"}"

# 2. Open a session for full validation
curl -X POST http://localhost:5100/api/project/open \
  -H "Content-Type: application/json" \
  -d "{\"path\": \"C:/projects/my-report\"}"

# 3. Run strict validation
curl -X POST http://localhost:5100/api/validate/run \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"SESSION_ID\", \"profile\": \"strict\"}"

# Response example with issues:
# {
#   "profile": "strict",
#   "passed": false,
#   "issues": [
#     {
#       "ruleId": "PBI-VALD-002",
#       "severity": "error",
#       "message": "Visual references non-existent field 'Sales.NonExistent'",
#       "file": "SalesAnalytics.Report\\definition\\pages\\page-001\\visuals\\visual-001.json"
#     }
#   ]
# }

# 4. Close session
curl -X POST http://localhost:5100/api/session/close \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"SESSION_ID\"}"
```

### Workflow C: Using Claude Code CLI (Natural Language)

```bash
# Start the runtime server first
dotnet run --project powerbi-agent-runtime/src/Runtime.Host/ &

# Open Claude Code in your PBIP project directory
cd C:/projects/my-sales-report
claude

# Then in the Claude Code session:
claude> Open this Power BI project and show me the model structure

claude> Create a measure called "Average Order Value" on the Sales table
        that divides Total Revenue by count of orders, formatted as currency

claude> Generate a new dashboard page called "Executive Summary" with:
        - A card showing Total Revenue
        - A card showing Average Order Value
        - A bar chart of revenue by product
        - A line chart showing revenue over time

claude> Validate the project and show me any issues
```

---

## 8. Configuration

### 8.1 Configuration Layers

The config system uses three layers (later layers override earlier ones):

| Layer | Location | Purpose |
|---|---|---|
| Built-in defaults | Compiled in code | Safe fallbacks |
| User-level | `~/.pbi-agent/runtime.config.json` | Personal preferences |
| Project-level | `{project}/.agent/agent.config.json` or `{project}/agent.config.json` | Project-specific settings (`.agent/` checked first) |

### 8.2 Configuration File Format

Create `agent.config.json` in your project's `.agent/` directory:

```json
{
  "pbirEnabled": true,
  "tmdlEnabled": true,
  "desktopFallbackEnabled": false,
  "autoValidateOnWrite": true,
  "screenshotDiffEnabled": false,
  "sessionTimeoutMinutes": 30
}
```

### 8.3 Feature Flags

| Flag | Default | Description |
|---|---|---|
| `pbirEnabled` | `true` | Enable PBIR report editing |
| `tmdlEnabled` | `true` | Enable TMDL model editing |
| `desktopFallbackEnabled` | `false` | Enable Power BI Desktop preview (not yet available) |
| `autoValidateOnWrite` | `true` | Auto-validate after file writes |
| `screenshotDiffEnabled` | `false` | Enable screenshot comparison (not yet available) |

---

## 9. Validation Profiles

| Profile | Checks | Use Case |
|---|---|---|
| `quick` | Schema only (JSON structure, TMDL syntax) | Fast feedback during editing |
| `standard` | Schema + Semantic (field references, duplicate measures) | Default for most workflows |
| `strict` | Schema + Semantic + all warnings treated as errors | Pre-commit quality gate |
| `publish-ready` | Full validation suite | Before publishing to Power BI Service |

### Validation Rules

| Rule ID | Severity | Description |
|---|---|---|
| PBI-VALD-002 | error | Visual references a field that doesn't exist in the model |
| PBI-VALD-003 | error | Duplicate measure name across tables |
| PBI-VALD-004 | error | Missing required field in JSON (e.g., `name` in page.json) |
| PBI-VALD-005 | error | Invalid JSON syntax |
| PBI-VALD-006 | error | Invalid TMDL syntax |

---

## 10. Error Code Reference

All errors use the format `PBI-{DOMAIN}-{NUMBER}`.

### Project Errors (PBI-PROJ-xxx)

| Code | Message | Recovery |
|---|---|---|
| PBI-PROJ-001 | No .pbip file found | Ensure the path points to a valid PBIP project directory |
| PBI-PROJ-002 | Invalid project structure | Check that .Report and .SemanticModel directories exist |
| PBI-PROJ-003 | Concurrent session conflict | Close the existing session first, or use a different project path |

### Session Errors (PBI-SESS-xxx)

| Code | Message | Recovery |
|---|---|---|
| PBI-SESS-001 | Backup not found | Check the backup ID is valid |
| PBI-SESS-002 | Session not found | Open a new session with `/api/project/open` |
| PBI-SESS-003 | Session timeout | Sessions expire after the configured timeout (default: 30 min) |

### TMDL Errors (PBI-TMDL-xxx)

| Code | Message | Recovery |
|---|---|---|
| PBI-TMDL-001 | TMDL syntax error | Fix the TMDL file syntax (check indentation) |
| PBI-TMDL-002 | Duplicate measure name | Use a different measure name |
| PBI-TMDL-003 | Table/model not found | Check that the table exists in the semantic model |

### PBIR Errors (PBI-PBIR-xxx)

| Code | Message | Recovery |
|---|---|---|
| PBI-PBIR-001 | No report found | Ensure a .Report directory exists |
| PBI-PBIR-003 | Duplicate page name | Use a different page name |
| PBI-PBIR-004 | Read-only file | Cannot modify `definition.pbir`, `mobileState.json`, or `semanticModelDiagramLayout.json` |

### MCP Errors (PBI-MCP-xxx)

| Code | Message | Recovery |
|---|---|---|
| PBI-MCP-001 | Invalid JSON in request body | Check that the request body is valid JSON |
| PBI-MCP-002 | Missing required field | Include all required fields in the request |

---

## 11. Troubleshooting

### "No .pbip file found" when opening a project

Make sure you are pointing to the directory that **contains** the `.pbip` file, not the `.pbip` file itself.

```
# Correct:
{"path": "C:/projects/my-report"}

# Wrong:
{"path": "C:/projects/my-report/MyReport.pbip"}
```

### "A session is already active for project"

Only one session can be active per project. Close the existing session:

```bash
curl -X POST http://localhost:5100/api/session/close \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"THE_EXISTING_SESSION_ID\"}"
```

If you don't know the session ID, restart the runtime server to clear all sessions.

### MCP server won't connect

1. Ensure the Runtime API is running: `curl http://localhost:5100/health`
2. Check the `PBI_RUNTIME_URL` environment variable is set:
   ```bash
   export PBI_RUNTIME_URL=http://localhost:5100
   ```
3. Check the MCP server stderr output for connection errors

### Validation reports field reference errors

Field references use the format `TableName.ColumnOrMeasureName`. Common issues:
- Case mismatch: field references are case-insensitive, but check spelling
- The field was deleted or renamed in the TMDL model
- Auto-generated tables (like `LocalDateTable_*`) are excluded from validation

### Build errors after pulling updates

```bash
cd powerbi-agent-runtime
dotnet clean PowerBIAgent.Runtime.sln
dotnet build PowerBIAgent.Runtime.sln
```

---

## Project File Structure Reference

```
my-report/                              # Your PBIP project root
├── MyReport.pbip                       # PBIP manifest file
├── MyReport.Report/                    # Report definition (PBIR)
│   ├── definition.pbir                 # DO NOT EDIT (read-only)
│   └── definition/
│       ├── version.json
│       └── pages/
│           └── page-001/
│               ├── page.json           # Page name, dimensions
│               └── visuals/
│                   └── visual-001.json # Visual type, position, field bindings
├── MyReport.SemanticModel/             # Semantic model (TMDL)
│   └── definition/
│       ├── model.tmdl                  # Model metadata
│       ├── tables/
│       │   ├── Sales.tmdl             # Table with columns and measures
│       │   ├── Date.tmdl
│       │   └── Product.tmdl
│       └── relationships.tmdl          # Table relationships
└── .agent/                             # Created by the agent (gitignore this)
    ├── session.lock                    # Active session lock file
    ├── agent.config.json               # Project-level config (optional)
    ├── audits/
    │   └── 2026-03-26.jsonl           # Audit log entries
    └── sessions/
        └── sess-20260326-a1b2c3/      # Session data and backups
```

---

## Next Steps

- Explore the [sample projects](../powerbi-agent-samples/) to see working examples
- Read the [contract schemas](../powerbi-agent-contracts/schemas/) for detailed API specs
- Check the [architecture documentation](PowerBI_Agent_Detailed_Design.docx) for design details
