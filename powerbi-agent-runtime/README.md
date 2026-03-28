# Power BI Agent Runtime

The core runtime for the Power BI Agent Platform. Provides project scanning, session management, TMDL/PBIR engines, validation, audit logging, and configuration.

## Architecture

```
Runtime.Host          — Web API host, DI container, HTTP endpoints
Runtime.Core          — Session management, execution engine, patch sets
Runtime.ProjectModel  — PBIP project scanner, manifest model
Runtime.TMDL          — TMDL parser, measure creation
Runtime.PBIR          — PBIR reader, page/visual generation
Runtime.Validation    — Schema + semantic validation orchestrator
Runtime.Audit         — Structured audit logging (JSONL)
Runtime.Config        — Layered configuration with feature flags
Runtime.ExternalTools — External tool bridge (placeholder)
Runtime.Desktop       — Power BI Desktop adapter (placeholder)
Runtime.Publish       — Publish adapter (placeholder)
```

## Build

```bash
dotnet build PowerBIAgent.Runtime.sln
```

## Run Tests

```bash
dotnet test PowerBIAgent.Runtime.sln
```

## Run the Runtime Host

```bash
dotnet run --project src/Runtime.Host/ --urls http://localhost:5100
```

## API Endpoints

| Method | Path | Description |
|--------|------|-------------|
| GET | `/health` | Health check |
| POST | `/api/project/open` | Open a PBIP project |
| POST | `/api/project/scan` | Scan without session |
| POST | `/api/model/describe` | Describe semantic model |
| POST | `/api/model/apply-tmdl` | Apply TMDL operations |
| POST | `/api/report/describe` | Describe report |
| POST | `/api/report/generate-page` | Generate a page |
| POST | `/api/validate/run` | Run validation |
| POST | `/api/session/close` | Close session |

## Modules

- **ProjectScanner**: Reads PBIP project structure, enumerates pages/tables/measures
- **SessionManager**: File-based locking, backup/rollback, session lifecycle
- **TmdlEngine**: Parses TMDL files, creates measures with lineage tags
- **PbirEngine**: Reads PBIR pages/visuals, generates pages with dashboard layout
- **ValidationOrchestrator**: Schema validation (JSON/TMDL) + semantic validation (field references, duplicates)
- **AuditLogger**: Writes structured JSONL audit events
- **ConfigReader**: Layered config (defaults → user → project), feature flags
- **ErrorCatalog**: 24 structured error codes (PBI-{DOMAIN}-{NUMBER})
