# Power BI Agent Plugin for Claude Code

This plugin enables natural language interaction with Power BI projects (PBIP/PBIR/TMDL format) through Claude Code.

## Installation

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

## Prerequisites

- .NET 8 SDK or later
- A Power BI project in PBIP format (Developer Mode enabled in Power BI Desktop)

## Usage

### Start the runtime server

```bash
dotnet run --project ../powerbi-agent-runtime/src/Runtime.Host/ --urls http://localhost:5100
```

### Available Skills

| Skill | Description |
|-------|-------------|
| `build-report` | Generate report pages from natural language |
| `refactor-model` | Clean up and improve the semantic model |
| `audit-report` | Run quality checks and generate findings |

### Available MCP Tools

| Tool | Description |
|------|-------------|
| `pbi-project-open` | Open a PBIP project |
| `pbi-project-scan` | Scan project structure |
| `pbi-model-describe` | Describe the semantic model |
| `pbi-model-apply_tmdl` | Apply TMDL changes |
| `pbi-report-describe` | Describe the report |
| `pbi-report-generate_page` | Generate a new page |
| `pbi-validate-run` | Run validation |

## Examples

```
> Open the SalesAnalytics project and create a revenue dashboard

> Add a YoY Growth measure to the Sales table

> Run an audit on this report and fix any issues
```
