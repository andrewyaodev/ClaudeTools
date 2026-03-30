# Power BI Agent Plugin for GitHub Copilot

This plugin connects GitHub Copilot to the Power BI Agent MCP server, enabling natural language interaction with Power BI projects (PBIP/PBIR/TMDL format).

## Supported Integration Surfaces

| Surface | MCP Config | How tools are discovered |
|---------|-----------|--------------------------|
| **GitHub Copilot CLI** (`gh copilot`) | `.copilot/mcp-config.json` | Auto-discovered when you `cd` into the workspace |
| **VS Code Copilot Chat** | `.vscode/mcp.json` | Auto-discovered when you open the workspace |

Both connect to the same MCP server and Runtime Host backend.

## Architecture

```
┌──────────────────────┐     ┌──────────────────┐     ┌──────────────────┐
│  GitHub Copilot      │────▶│  MCP Server      │────▶│  Runtime Host    │
│  (CLI or VS Code)    │     │  (stdio JSON-RPC)│     │  (HTTP :5100)    │
│                      │     │                  │     │                  │
│  .copilot/           │     │  7 MCP tools     │     │  Project Scanner │
│    mcp-config.json   │     │                  │     │  Session Manager │
│  .vscode/mcp.json    │     │                  │     │  TMDL Engine     │
│  .github/            │     │                  │     │  PBIR Engine     │
│    copilot-instruct. │     │                  │     │  Validation      │
│    prompts/          │     │                  │     │  Audit Logger    │
└──────────────────────┘     └──────────────────┘     └──────────────────┘
```

## Prerequisites

- .NET 8 SDK or later
- GitHub Copilot license
- For CLI: `gh` CLI with Copilot extension (`gh extension install github/gh-copilot`)
- For VS Code: GitHub Copilot Chat extension
- A Power BI project in PBIP format (enable Developer Mode in Power BI Desktop)

## Installation

### Windows (PowerShell)

```powershell
# Install into repo root (default)
powershell -ExecutionPolicy Bypass -File powerbi-agent-plugin-copilot\install.ps1

# Install into a different workspace
powershell -ExecutionPolicy Bypass -File powerbi-agent-plugin-copilot\install.ps1 -TargetDir C:\my-pbi-project
```

### macOS / Linux (Bash)

```bash
# Install into repo root (default)
bash powerbi-agent-plugin-copilot/install.sh

# Install into a different workspace
bash powerbi-agent-plugin-copilot/install.sh /path/to/my-pbi-project
```

### What the installer does

**Repo-level** (into target directory):
| File | Purpose |
|------|---------|
| `.copilot/mcp-config.json` | MCP server config for GitHub Copilot CLI |
| `.vscode/mcp.json` | MCP server config for VS Code Copilot Chat |
| `.vscode/settings.json` | Enables Copilot instruction files and prompt files |
| `.vscode/tasks.json` | VS Code tasks for starting the runtime |
| `.github/copilot-instructions.md` | Custom instructions (workflow, tools, error codes) |
| `.github/prompts/` | Reusable prompt files for guided workflows |

**User-level** (into `~/.copilot/`):
| File | Purpose |
|------|---------|
| `~/.copilot/mcp-config.json` | User-level MCP config with absolute path to MCP server (works from any directory) |

## Usage

### Step 1: Start the Runtime Host

```bash
dotnet run --project powerbi-agent-runtime/src/Runtime.Host/ --urls http://localhost:5100
```

Or use the VS Code task: `Ctrl+Shift+P` > `Tasks: Run Task` > `pbi-agent: Start Runtime Host`.

### Step 2: GitHub Copilot CLI

The Copilot CLI auto-discovers MCP servers from `.copilot/mcp-config.json` when you are in (or below) the workspace directory.

```bash
# Start an interactive Copilot session
cd /path/to/workspace
gh copilot

# Verify MCP server is discovered
/mcp show

# See pbi-agent tools
/mcp show pbi-agent
```

**Managing the MCP server from within Copilot CLI:**

| Command | Purpose |
|---------|---------|
| `/mcp show` | List all configured MCP servers and their status |
| `/mcp show pbi-agent` | Show pbi-agent tools and connection details |
| `/mcp add` | Interactively add a new MCP server |
| `/mcp edit pbi-agent` | Edit the pbi-agent configuration |
| `/mcp disable pbi-agent` | Temporarily disable pbi-agent |
| `/mcp enable pbi-agent` | Re-enable pbi-agent |

**Example interactions:**

```
> Open the SalesAnalytics project and show me the data model
> Create a YoY Growth measure on the Sales table
> Generate a revenue dashboard with KPI cards and trend charts
> Run strict validation and fix any issues
```

### Step 3: VS Code Copilot Chat (alternative)

Open the workspace in VS Code. The MCP server starts automatically via `.vscode/mcp.json`.

Use natural language in Copilot Chat, or reference prompt files:

```
#build-report Create an executive summary with KPI cards and trend charts
#refactor-model Clean up the semantic model and add format strings
#audit-report Run a full quality check on this project
```

## MCP Configuration Format

### Copilot CLI: `.copilot/mcp-config.json`

```json
{
  "mcpServers": {
    "pbi-agent": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "../powerbi-agent-mcp/src/McpServer/McpServer.csproj"],
      "env": {
        "PBI_RUNTIME_URL": "http://localhost:5100"
      },
      "tools": "*"
    }
  }
}
```

**Config precedence** (highest to lowest):
1. User-level: `~/.copilot/mcp-config.json`
2. Repo-level: `.copilot/mcp-config.json`

Copilot CLI discovers configs at every directory level from the current working directory up to the git root, supporting monorepo setups.

### VS Code Copilot Chat: `.vscode/mcp.json`

```json
{
  "servers": {
    "pbi-agent": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "../powerbi-agent-mcp/src/McpServer/McpServer.csproj"],
      "env": {
        "PBI_RUNTIME_URL": "http://localhost:5100"
      }
    }
  }
}
```

**Note:** The root key is `"servers"` (VS Code) vs `"mcpServers"` (Copilot CLI). These are different formats.

## Available MCP Tools

| Tool | Description |
|------|-------------|
| `pbi-project-open` | Open a PBIP project and create a session |
| `pbi-project-scan` | Scan project structure (read-only, no session) |
| `pbi-model-describe` | Describe tables, columns, measures, relationships |
| `pbi-model-apply_tmdl` | Apply TMDL operations (create measures, etc.) |
| `pbi-report-describe` | Describe pages, visuals, field bindings |
| `pbi-report-generate_page` | Generate a new page with visuals |
| `pbi-validate-run` | Run validation (quick/standard/strict/publish-ready) |

## Available Prompt Files

| Prompt | Description |
|--------|-------------|
| `#build-report` | Generate report pages from natural language |
| `#refactor-model` | Clean up and improve the semantic model |
| `#audit-report` | Run quality checks and generate findings |

## File Structure

```
powerbi-agent-plugin-copilot/
├── install.ps1                     # Windows installer
├── install.sh                      # Unix installer
├── README.md                       # This file
├── .copilot/
│   └── mcp-config.json             # Copilot CLI MCP server config
├── .vscode/
│   ├── mcp.json                    # VS Code Copilot Chat MCP config
│   ├── settings.json               # VS Code / Copilot settings
│   └── tasks.json                  # VS Code tasks (start runtime)
├── .github/
│   └── copilot-instructions.md     # Custom instructions for Copilot
└── prompts/
    ├── build-report.md             # Build report workflow
    ├── refactor-model.md           # Refactor model workflow
    └── audit-report.md             # Audit report workflow
```

## Version Control

Include in git:
- `.copilot/mcp-config.json` — shared repo-level MCP config

Exclude from git (add to `.gitignore`):
- `.copilot/logs/`
- `.copilot/config.json`

## Comparison with Claude Code Plugin

| Aspect | Claude Code Plugin | Copilot Plugin |
|--------|-------------------|----------------|
| CLI MCP config | `plugin.json` | `.copilot/mcp-config.json` |
| VS Code MCP config | N/A | `.vscode/mcp.json` |
| Workflows | Skills (`/build-report`) | Prompt files (`#build-report`) |
| CLI | `claude` | `gh copilot` |
| MCP management | Automatic | `/mcp show`, `/mcp add`, `/mcp edit` |
| MCP Server | Same `pbi-agent` | Same `pbi-agent` |
| Runtime | Same `http://localhost:5100` | Same `http://localhost:5100` |

## Troubleshooting

**`/mcp show` does not list pbi-agent:**
- Verify `.copilot/mcp-config.json` exists in the workspace (or a parent directory)
- Check that the `args` path to `McpServer.csproj` is correct relative to the workspace
- Try the user-level config: check `~/.copilot/mcp-config.json`

**MCP tools not appearing in VS Code Copilot Chat:**
- Check that `.vscode/mcp.json` exists in the workspace root
- Check VS Code Output panel > "MCP" for server startup errors

**Runtime connection errors:**
- Ensure Runtime Host is running: `curl http://localhost:5100/health`
- Check that port 5100 is not in use: `netstat -an | grep 5100`

**Build errors:**
- Run `dotnet build powerbi-agent-runtime/PowerBIAgent.Runtime.sln` to diagnose
