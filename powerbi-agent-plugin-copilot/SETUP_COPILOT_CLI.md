# Setup Guide: Power BI Agent MCP Server for GitHub Copilot CLI

This guide walks you through registering the Power BI Agent MCP server in GitHub Copilot CLI (`gh copilot`).

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download) or later
- [GitHub CLI](https://cli.github.com/) with Copilot extension:
  ```bash
  gh extension install github/gh-copilot
  ```
- GitHub Copilot license (Individual, Business, or Enterprise)

## Option A: Automatic Setup (Installer)

### Windows

```powershell
cd powerbi-agent
powershell -ExecutionPolicy Bypass -File powerbi-agent-plugin-copilot\install.ps1
```

### macOS / Linux

```bash
cd powerbi-agent
bash powerbi-agent-plugin-copilot/install.sh
```

The installer creates:
- `.copilot/mcp-config.json` in the repo (repo-level config)
- `~/.copilot/mcp-config.json` with absolute paths (user-level config)

Skip to [Step 3: Start the Runtime](#step-3-start-the-runtime).

---

## Option B: Manual Setup

### Step 1: Create the MCP Config File

Create `.copilot/mcp-config.json` in your project root:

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

> **Note:** The `args` path is relative to the project root. Adjust if your directory structure is different.

### Step 2: (Optional) Create User-Level Config

To make the MCP server available from any directory, create `~/.copilot/mcp-config.json` with an absolute path:

**Windows** (`C:\Users\<you>\.copilot\mcp-config.json`):

```json
{
  "mcpServers": {
    "pbi-agent": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "C:\\path\\to\\powerbi-agent-mcp\\src\\McpServer\\McpServer.csproj"],
      "env": {
        "PBI_RUNTIME_URL": "http://localhost:5100"
      },
      "tools": ["*"]
    }
  }
}
```

**macOS / Linux** (`~/.copilot/mcp-config.json`):

```json
{
  "mcpServers": {
    "pbi-agent": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "/path/to/powerbi-agent-mcp/src/McpServer/McpServer.csproj"],
      "env": {
        "PBI_RUNTIME_URL": "http://localhost:5100"
      },
      "tools": ["*"]
    }
  }
}
```

> **Config precedence:** User-level (`~/.copilot/mcp-config.json`) takes priority over repo-level (`.copilot/mcp-config.json`). Copilot CLI discovers configs at every directory level from the current working directory up to the git root.

### Step 3: Start the Runtime

The MCP server needs the Runtime Host running on port 5100:

```bash
cd powerbi-agent
dotnet run --project powerbi-agent-runtime/src/Runtime.Host/ --urls http://localhost:5100
```

Keep this terminal open.

### Step 4: Start Copilot CLI

In a new terminal:

```bash
cd powerbi-agent
gh copilot
```

### Step 5: Verify MCP Server is Registered

Inside the Copilot CLI session, run:

```
/mcp show
```

You should see `pbi-agent` listed. To see all available tools:

```
/mcp show pbi-agent
```

Expected tools:

| Tool | Description |
|------|-------------|
| `pbi-project-open` | Open a PBIP project and create a session |
| `pbi-project-scan` | Scan project structure (read-only) |
| `pbi-model-describe` | Describe tables, columns, measures, relationships |
| `pbi-model-apply_tmdl` | Apply TMDL operations (create measures, etc.) |
| `pbi-report-describe` | Describe pages, visuals, field bindings |
| `pbi-report-generate_page` | Generate a new report page with visuals |
| `pbi-validate-run` | Run validation (quick/standard/strict/publish-ready) |

### Step 6: Try It

```
Open the simple-sales sample project and describe its data model
Create a Total Orders measure on the Sales table
Generate a revenue dashboard with KPI cards and a bar chart
Run strict validation on the project
```

---

## Option C: Register Interactively Inside Copilot CLI

You can also add the MCP server directly from within a Copilot CLI session:

```
/mcp add
```

Fill in the fields (use Tab to navigate, Ctrl+S to save):

| Field | Value |
|-------|-------|
| **Name** | `pbi-agent` |
| **Type** | `stdio` |
| **Command** | `dotnet` |
| **Args** | `run --project <absolute-path-to>/powerbi-agent-mcp/src/McpServer/McpServer.csproj` |
| **Env** | `PBI_RUNTIME_URL=http://localhost:5100` |
| **Tools** | `*` |

Then verify with `/mcp show`.

---

## Managing the MCP Server

These commands work inside a Copilot CLI session:

| Command | Purpose |
|---------|---------|
| `/mcp show` | List all configured MCP servers |
| `/mcp show pbi-agent` | Show pbi-agent details and tools |
| `/mcp add` | Add a new MCP server interactively |
| `/mcp edit pbi-agent` | Edit the pbi-agent configuration |
| `/mcp delete pbi-agent` | Remove pbi-agent |
| `/mcp disable pbi-agent` | Temporarily disable pbi-agent |
| `/mcp enable pbi-agent` | Re-enable pbi-agent |

## Troubleshooting

### `/mcp show` does not list pbi-agent

- Check that `.copilot/mcp-config.json` exists in the current directory (or a parent up to git root)
- Verify the `args` path points to the actual `McpServer.csproj` file
- Try the user-level config at `~/.copilot/mcp-config.json` with an absolute path

### MCP server fails to start

- Ensure .NET 8 SDK is installed: `dotnet --version`
- Try building manually: `dotnet build powerbi-agent-mcp/src/McpServer/McpServer.csproj`
- Check for process locks: if build fails with "file is locked", kill stale McpServer processes

### Tools return errors

- Ensure the Runtime Host is running: `curl http://localhost:5100/health`
- Expected response: `{"status":"healthy","version":"0.1.0"}`
- If port 5100 is in use: `netstat -ano | findstr 5100` (Windows) or `lsof -i :5100` (macOS/Linux)

### Schema validation errors

- Tool names must match `^[a-zA-Z0-9_-]+$` (no dots)
- Array fields in tool schemas must include `items` definition
- If you see schema errors after an update, restart the Copilot CLI session to pick up the new MCP server binary
