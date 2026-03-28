#!/bin/bash
# Power BI Agent Plugin Installer for GitHub Copilot
# Usage:
#   bash install.sh                       # installs into repo root
#   bash install.sh /path/to/workspace    # installs into custom workspace

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(dirname "$SCRIPT_DIR")"

# Resolve target directory: first argument > repo root
if [ -n "${1:-}" ]; then
    if [ ! -d "$1" ]; then
        echo "Error: Target directory does not exist: $1" >&2
        exit 1
    fi
    TARGET_DIR="$(cd "$1" && pwd)"
else
    TARGET_DIR="$REPO_ROOT"
fi

echo -e "\033[36mInstalling Power BI Agent plugin for GitHub Copilot...\033[0m"
echo "Target workspace: $TARGET_DIR"

# --- 1. Install Copilot CLI MCP config (.copilot/mcp-config.json) ---
echo ""
echo -e "\033[36mConfiguring GitHub Copilot CLI MCP server...\033[0m"

mkdir -p "$TARGET_DIR/.copilot"
COPILOT_MCP_DEST="$TARGET_DIR/.copilot/mcp-config.json"
COPILOT_MCP_SRC="$SCRIPT_DIR/.copilot/mcp-config.json"

if [ -f "$COPILOT_MCP_DEST" ]; then
    if grep -q '"pbi-agent"' "$COPILOT_MCP_DEST"; then
        echo -e "  \033[90mpbi-agent already present in .copilot/mcp-config.json — skipping\033[0m"
    else
        echo -e "  \033[33m.copilot/mcp-config.json exists — please merge pbi-agent entry manually\033[0m"
        echo "  Source: $COPILOT_MCP_SRC"
    fi
else
    cp "$COPILOT_MCP_SRC" "$COPILOT_MCP_DEST"
    echo -e "  \033[32mCreated .copilot/mcp-config.json\033[0m"
fi

# --- 2. Install user-level Copilot CLI MCP config (~/.copilot/mcp-config.json) ---
USER_COPILOT_DIR="${HOME}/.copilot"
mkdir -p "$USER_COPILOT_DIR"

MCP_CSPROJ="$(cd "$SCRIPT_DIR/../powerbi-agent-mcp/src/McpServer" && pwd)/McpServer.csproj"
USER_MCP_DEST="$USER_COPILOT_DIR/mcp-config.json"

if [ -f "$USER_MCP_DEST" ]; then
    if grep -q '"pbi-agent"' "$USER_MCP_DEST"; then
        echo -e "  \033[90mpbi-agent already present in ~/.copilot/mcp-config.json — skipping\033[0m"
    else
        echo -e "  \033[33m~/.copilot/mcp-config.json exists — please merge pbi-agent entry manually\033[0m"
        echo "  Add pbi-agent to mcpServers with command: dotnet run --project $MCP_CSPROJ"
    fi
else
    cat > "$USER_MCP_DEST" <<MCPEOF
{
  "mcpServers": {
    "pbi-agent": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "$MCP_CSPROJ"],
      "env": {
        "PBI_RUNTIME_URL": "http://localhost:5100"
      },
      "tools": "*"
    }
  }
}
MCPEOF
    echo -e "  \033[32mCreated ~/.copilot/mcp-config.json (user-level, absolute path)\033[0m"
fi

# --- 3. Install VS Code MCP server configuration (.vscode/mcp.json) ---
echo ""
echo -e "\033[36mConfiguring VS Code Copilot Chat...\033[0m"

mkdir -p "$TARGET_DIR/.vscode"
MCP_DEST="$TARGET_DIR/.vscode/mcp.json"
MCP_SRC="$SCRIPT_DIR/.vscode/mcp.json"

if [ -f "$MCP_DEST" ]; then
    echo -e "  \033[33m.vscode/mcp.json already exists — please merge pbi-agent entry manually\033[0m"
    echo "  Source: $MCP_SRC"
else
    cp "$MCP_SRC" "$MCP_DEST"
    echo -e "  \033[32mCreated .vscode/mcp.json\033[0m"
fi

# --- 4. Install VS Code tasks ---
TASKS_DEST="$TARGET_DIR/.vscode/tasks.json"
TASKS_SRC="$SCRIPT_DIR/.vscode/tasks.json"

if [ -f "$TASKS_DEST" ]; then
    echo -e "  \033[33m.vscode/tasks.json already exists — skipping (merge manually if needed)\033[0m"
else
    cp "$TASKS_SRC" "$TASKS_DEST"
    echo -e "  \033[32mCreated .vscode/tasks.json (runtime start + validation tasks)\033[0m"
fi

# --- 5. Install VS Code settings ---
SETTINGS_DEST="$TARGET_DIR/.vscode/settings.json"
SETTINGS_SRC="$SCRIPT_DIR/.vscode/settings.json"

if [ -f "$SETTINGS_DEST" ]; then
    echo -e "  \033[33m.vscode/settings.json already exists — please merge Copilot settings manually\033[0m"
    echo "  Source: $SETTINGS_SRC"
else
    cp "$SETTINGS_SRC" "$SETTINGS_DEST"
    echo -e "  \033[32mCreated .vscode/settings.json\033[0m"
fi

# --- 6. Install Copilot custom instructions ---
echo ""
echo -e "\033[36mInstalling instructions and prompts...\033[0m"

mkdir -p "$TARGET_DIR/.github"
INSTRUCTIONS_DEST="$TARGET_DIR/.github/copilot-instructions.md"
INSTRUCTIONS_SRC="$SCRIPT_DIR/.github/copilot-instructions.md"

if [ -f "$INSTRUCTIONS_DEST" ]; then
    echo -e "  \033[33m.github/copilot-instructions.md already exists — backing up...\033[0m"
    cp "$INSTRUCTIONS_DEST" "${INSTRUCTIONS_DEST}.bak"
fi
cp "$INSTRUCTIONS_SRC" "$INSTRUCTIONS_DEST"
echo -e "  \033[32mInstalled copilot-instructions.md\033[0m"

# --- 7. Install prompt files ---
mkdir -p "$TARGET_DIR/.github/prompts"
cp "$SCRIPT_DIR/prompts/"* "$TARGET_DIR/.github/prompts/"
echo -e "  \033[32mInstalled prompt files to .github/prompts/\033[0m"

# --- Done ---
echo ""
echo -e "\033[32mPlugin installed successfully!\033[0m"
echo ""
echo -e "\033[33mInstalled artifacts:\033[0m"
echo "  Copilot CLI (repo):  $COPILOT_MCP_DEST"
echo "  Copilot CLI (user):  $USER_MCP_DEST"
echo "  VS Code MCP:         $MCP_DEST"
echo "  Instructions:        $INSTRUCTIONS_DEST"
echo "  Prompts:             $TARGET_DIR/.github/prompts/"
echo ""
echo -e "\033[33mNext steps:\033[0m"
echo "  1. Start the runtime:"
echo "     dotnet run --project powerbi-agent-runtime/src/Runtime.Host/ --urls http://localhost:5100"
echo ""
echo "  2. Use GitHub Copilot CLI:"
echo "     cd $TARGET_DIR"
echo "     gh copilot     (start interactive session — MCP tools auto-discovered from .copilot/mcp-config.json)"
echo "     /mcp show      (verify pbi-agent is listed)"
echo ""
echo "  3. Or use VS Code Copilot Chat:"
echo "     Open workspace in VS Code. MCP server auto-starts via .vscode/mcp.json."
echo "     Use #build-report, #refactor-model, #audit-report prompt files."
