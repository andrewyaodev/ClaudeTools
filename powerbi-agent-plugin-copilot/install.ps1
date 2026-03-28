# Power BI Agent Plugin Installer for GitHub Copilot
# Usage:
#   powershell -ExecutionPolicy Bypass -File install.ps1
#   powershell -ExecutionPolicy Bypass -File install.ps1 -TargetDir C:\myproj

param(
    [string]$TargetDir
)

$ErrorActionPreference = "Stop"

Write-Host "Installing Power BI Agent plugin for GitHub Copilot..." -ForegroundColor Cyan

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot  = Split-Path -Parent $scriptDir

if ($TargetDir) {
    if (-not (Test-Path $TargetDir)) {
        Write-Error "Target directory does not exist: $TargetDir"
        exit 1
    }
    $targetDir = (Resolve-Path $TargetDir).Path
} else {
    $targetDir = $repoRoot
}

Write-Host "Target workspace: $targetDir" -ForegroundColor Gray

# --- 1. Install Copilot CLI MCP config (.copilot/mcp-config.json) ---
Write-Host ""
Write-Host "Configuring GitHub Copilot CLI MCP server..." -ForegroundColor Cyan

$copilotDir = Join-Path $targetDir ".copilot"
if (-not (Test-Path $copilotDir)) {
    New-Item -ItemType Directory -Path $copilotDir -Force | Out-Null
}

$copilotMcpSrc  = Join-Path $scriptDir ".copilot\mcp-config.json"
$copilotMcpDest = Join-Path $copilotDir "mcp-config.json"
if (Test-Path $copilotMcpDest) {
    Write-Host "  .copilot/mcp-config.json exists - merging pbi-agent..." -ForegroundColor Yellow
    $existing = Get-Content $copilotMcpDest -Raw | ConvertFrom-Json
    if (-not $existing.mcpServers.PSObject.Properties["pbi-agent"]) {
        $incoming = Get-Content $copilotMcpSrc -Raw | ConvertFrom-Json
        $existing.mcpServers | Add-Member -NotePropertyName "pbi-agent" -NotePropertyValue $incoming.mcpServers."pbi-agent"
        $existing | ConvertTo-Json -Depth 10 | Set-Content $copilotMcpDest -Encoding UTF8
        Write-Host "  Merged pbi-agent into .copilot/mcp-config.json" -ForegroundColor Green
    } else {
        Write-Host "  pbi-agent already present - skipping" -ForegroundColor Gray
    }
} else {
    Copy-Item $copilotMcpSrc -Destination $copilotMcpDest -Force
    Write-Host "  Created .copilot/mcp-config.json" -ForegroundColor Green
}

# --- 2. Install user-level Copilot CLI MCP config (~/.copilot/mcp-config.json) ---
# Uses a helper Python script for JSON merge to avoid PowerShell encoding/formatting issues
$userCopilotDir = Join-Path $env:USERPROFILE ".copilot"
if (-not (Test-Path $userCopilotDir)) {
    New-Item -ItemType Directory -Path $userCopilotDir -Force | Out-Null
}

$mcpCsProj = (Resolve-Path (Join-Path $scriptDir "..\powerbi-agent-mcp\src\McpServer\McpServer.csproj")).Path
$userMcpDest = Join-Path $userCopilotDir "mcp-config.json"

$mergeScript = Join-Path $scriptDir "merge-mcp-config.py"
$result = python $mergeScript $userMcpDest $mcpCsProj
switch ($result) {
    "SKIP"    { Write-Host "  pbi-agent already present in ~/.copilot/mcp-config.json - skipping" -ForegroundColor Gray }
    "MERGED"  { Write-Host "  Merged pbi-agent into ~/.copilot/mcp-config.json" -ForegroundColor Green }
    "CREATED" { Write-Host "  Created ~/.copilot/mcp-config.json" -ForegroundColor Green }
}

# --- 3. Install VS Code MCP server configuration (.vscode/mcp.json) ---
Write-Host ""
Write-Host "Configuring VS Code Copilot Chat..." -ForegroundColor Cyan

$vscodeDest = Join-Path $targetDir ".vscode"
if (-not (Test-Path $vscodeDest)) {
    New-Item -ItemType Directory -Path $vscodeDest -Force | Out-Null
}

$mcpConfigSrc  = Join-Path $scriptDir ".vscode\mcp.json"
$mcpConfigDest = Join-Path $vscodeDest "mcp.json"
if (Test-Path $mcpConfigDest) {
    Write-Host "  .vscode/mcp.json exists - merging pbi-agent..." -ForegroundColor Yellow
    $existing = Get-Content $mcpConfigDest -Raw | ConvertFrom-Json
    if (-not $existing.servers.PSObject.Properties["pbi-agent"]) {
        $incoming = Get-Content $mcpConfigSrc -Raw | ConvertFrom-Json
        $existing.servers | Add-Member -NotePropertyName "pbi-agent" -NotePropertyValue $incoming.servers."pbi-agent"
        $existing | ConvertTo-Json -Depth 10 | Set-Content $mcpConfigDest -Encoding UTF8
        Write-Host "  Merged pbi-agent into .vscode/mcp.json" -ForegroundColor Green
    } else {
        Write-Host "  pbi-agent already present - skipping" -ForegroundColor Gray
    }
} else {
    Copy-Item $mcpConfigSrc -Destination $mcpConfigDest -Force
    Write-Host "  Created .vscode/mcp.json" -ForegroundColor Green
}

# --- 4. Install VS Code tasks ---
$tasksSrc  = Join-Path $scriptDir ".vscode\tasks.json"
$tasksDest = Join-Path $vscodeDest "tasks.json"
if (Test-Path $tasksDest) {
    Write-Host "  .vscode/tasks.json exists - skipping" -ForegroundColor Yellow
} else {
    Copy-Item $tasksSrc -Destination $tasksDest -Force
    Write-Host "  Created .vscode/tasks.json" -ForegroundColor Green
}

# --- 5. Install VS Code settings ---
$settingsSrc  = Join-Path $scriptDir ".vscode\settings.json"
$settingsDest = Join-Path $vscodeDest "settings.json"
if (Test-Path $settingsDest) {
    Write-Host "  .vscode/settings.json exists - merging Copilot settings..." -ForegroundColor Yellow
    $existing = Get-Content $settingsDest -Raw | ConvertFrom-Json
    $incoming = Get-Content $settingsSrc  -Raw | ConvertFrom-Json
    foreach ($prop in $incoming.PSObject.Properties) {
        if (-not $existing.PSObject.Properties[$prop.Name]) {
            $existing | Add-Member -NotePropertyName $prop.Name -NotePropertyValue $prop.Value
        }
    }
    $existing | ConvertTo-Json -Depth 10 | Set-Content $settingsDest -Encoding UTF8
    Write-Host "  Merged Copilot settings" -ForegroundColor Green
} else {
    Copy-Item $settingsSrc -Destination $settingsDest -Force
    Write-Host "  Created .vscode/settings.json" -ForegroundColor Green
}

# --- 6. Install Copilot custom instructions ---
Write-Host ""
Write-Host "Installing instructions and prompts..." -ForegroundColor Cyan

$githubDir = Join-Path $targetDir ".github"
if (-not (Test-Path $githubDir)) {
    New-Item -ItemType Directory -Path $githubDir -Force | Out-Null
}

$instructionsSrc  = Join-Path $scriptDir ".github\copilot-instructions.md"
$instructionsDest = Join-Path $githubDir "copilot-instructions.md"
if (Test-Path $instructionsDest) {
    Write-Host "  copilot-instructions.md exists - backing up..." -ForegroundColor Yellow
    Copy-Item $instructionsDest "$instructionsDest.bak" -Force
}
Copy-Item $instructionsSrc -Destination $instructionsDest -Force
Write-Host "  Installed copilot-instructions.md" -ForegroundColor Green

# --- 7. Install prompt files ---
$promptsDest = Join-Path $githubDir "prompts"
if (-not (Test-Path $promptsDest)) {
    New-Item -ItemType Directory -Path $promptsDest -Force | Out-Null
}
Copy-Item (Join-Path $scriptDir "prompts\*") -Destination $promptsDest -Force
Write-Host "  Installed prompt files to .github/prompts/" -ForegroundColor Green

# --- Done ---
Write-Host ""
Write-Host "Plugin installed successfully!" -ForegroundColor Green
Write-Host ""
Write-Host "Installed artifacts:" -ForegroundColor Yellow
Write-Host "  Copilot CLI (repo):  $copilotMcpDest"
Write-Host "  Copilot CLI (user):  $userMcpDest"
Write-Host "  VS Code MCP:         $mcpConfigDest"
Write-Host "  VS Code tasks:       $tasksDest"
Write-Host "  VS Code settings:    $settingsDest"
Write-Host "  Instructions:        $instructionsDest"
Write-Host "  Prompts:             $promptsDest"
Write-Host ""
Write-Host "Next steps:" -ForegroundColor Yellow
Write-Host "  1. Start the runtime:" -ForegroundColor White
Write-Host "     dotnet run --project powerbi-agent-runtime/src/Runtime.Host/ --urls http://localhost:5100"
Write-Host ""
Write-Host "  2. Use GitHub Copilot CLI:" -ForegroundColor White
Write-Host "     cd $targetDir"
Write-Host "     gh copilot"
Write-Host "     /mcp show    (verify pbi-agent is listed)"
Write-Host ""
Write-Host "  3. Or use VS Code Copilot Chat:" -ForegroundColor White
Write-Host "     Open workspace in VS Code. MCP server auto-starts via .vscode/mcp.json."
Write-Host "     Use #build-report, #refactor-model, #audit-report prompt files."
