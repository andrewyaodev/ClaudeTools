# Power BI Agent Platform

## Project Overview
This project implements the Power BI Agent Platform — a system that lets
Power BI developers build and modify reports via Claude Code CLI or
Copilot CLI using PBIP/PBIR/TMDL as the primary editing surface.

## Design Documents (READ BEFORE ANY WORK)
- `docs/PowerBI_Agent_Platform_Developer_Documentation_CN.docx` — L1 Architecture Spec (Chinese)
- `docs/PowerBI_Agent_Detailed_Design.docx` — L2 Detailed Design (English, API schemas, sequences, specs)

## Implementation Plan
- `steps.md` — Master step-by-step implementation plan (15 steps)
- `progress.json` — Checkpoint tracker. Read this FIRST to know where to resume.
- `log.txt` — Append-only execution log. Log key results after each step.

## How to Execute Steps
1. Read `progress.json` to find `lastCompleted`
2. Go to the next step in `steps.md`
3. Execute all actions listed in that step
4. Run ALL validation checks listed in that step
5. If validation fails: fix issues, re-validate
6. If validation passes:
   - Append the log entry to `log.txt` with timestamp
   - Update `progress.json`: set step status to "complete", update lastCompleted, record testsPassed count
7. Move to next step

## Architecture Rules (Non-Negotiable)
1. **Metadata First**: PBIP/PBIR/TMDL files are the primary editing surface
2. **Deterministic Executor**: LLM generates structured ExecutionPlans, never raw executable scripts
3. **Validation Gate**: No write reaches production without passing the Validation Orchestrator
4. **Audit by Default**: Every action logged with actor, target, outcome, error code
5. **Feature Flags**: All preview-dependent capabilities must be toggleable
6. **Desktop = Fallback**: Desktop Adapter is only for preview/screenshots

## Tech Stack
- **Runtime**: .NET 8 (C#) — `powerbi-agent-runtime/`
- **MCP Server**: .NET 8 — `powerbi-agent-mcp/`
- **Contracts**: JSON Schema — `powerbi-agent-contracts/`
- **Plugins**: Claude Code plugin + Copilot CLI plugin
- **Testing**: xUnit (.NET), pytest (Python where needed)

## Code Style
- C#: .NET conventions, nullable reference types enabled, file-scoped namespaces
- JSON schemas: Draft-07, camelCase property names
- Error codes: PBI-{DOMAIN}-{NUMBER} format (see steps.md Step 13)
- All public interfaces must have XML doc comments

## Repository Structure
```
powerbi-agent/
  CLAUDE.md              ← you are here
  steps.md               ← implementation plan
  progress.json          ← checkpoint tracker
  log.txt                ← execution log
  docs/                  ← design documents
  powerbi-agent-contracts/   ← shared JSON schemas
  powerbi-agent-runtime/     ← .NET 8 core runtime
  powerbi-agent-mcp/         ← MCP server
  powerbi-agent-plugin-claude/  ← Claude Code plugin
  powerbi-agent-plugin-copilot/ ← Copilot CLI plugin
  powerbi-agent-rules/       ← templates, rules, themes
  powerbi-agent-samples/     ← sample PBIP projects for testing
```

## Key Commands
- Build: `dotnet build powerbi-agent-runtime/PowerBIAgent.Runtime.sln`
- Test: `dotnet test powerbi-agent-runtime/PowerBIAgent.Runtime.sln`
- Run runtime: `dotnet run --project powerbi-agent-runtime/src/Runtime.Host/`
- Run MCP: `dotnet run --project powerbi-agent-mcp/src/McpServer/`