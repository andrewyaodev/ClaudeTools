# Power BI Agent Plugin Installer for Claude Code
# Run: powershell -ExecutionPolicy Bypass -File install.ps1

$ErrorActionPreference = "Stop"

Write-Host "Installing Power BI Agent plugin for Claude Code..." -ForegroundColor Cyan

# Determine Claude Code config directory
$claudeConfigDir = Join-Path $env:USERPROFILE ".claude"
if (-not (Test-Path $claudeConfigDir)) {
    New-Item -ItemType Directory -Path $claudeConfigDir -Force | Out-Null
}

# Copy plugin.json to Claude Code plugins directory
$pluginsDir = Join-Path $claudeConfigDir "plugins"
if (-not (Test-Path $pluginsDir)) {
    New-Item -ItemType Directory -Path $pluginsDir -Force | Out-Null
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$pluginDest = Join-Path $pluginsDir "powerbi-agent"
if (-not (Test-Path $pluginDest)) {
    New-Item -ItemType Directory -Path $pluginDest -Force | Out-Null
}

# Copy plugin files
Copy-Item (Join-Path $scriptDir "plugin.json") -Destination $pluginDest -Force

# Copy skills
$skillsDest = Join-Path $pluginDest "skills"
if (-not (Test-Path $skillsDest)) {
    New-Item -ItemType Directory -Path $skillsDest -Force | Out-Null
}
Copy-Item (Join-Path $scriptDir "skills\*") -Destination $skillsDest -Force

Write-Host "Plugin installed successfully!" -ForegroundColor Green
Write-Host ""
Write-Host "To use the Power BI Agent:" -ForegroundColor Yellow
Write-Host "1. Start the runtime: dotnet run --project powerbi-agent-runtime/src/Runtime.Host/"
Write-Host "2. Open a PBIP project in Claude Code"
Write-Host "3. Use natural language to build and modify reports"
