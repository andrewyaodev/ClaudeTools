# Power BI Agent Platform — Implementation Steps

## How to Use This File

This file is the master implementation plan. Claude Code should execute each step
sequentially. After completing each step:

1. Run the validation checks listed in that step
2. Log the result to `log.txt` in the project root
3. If validation passes, update `progress.json` to mark the step complete
4. Move to the next step

If a step fails validation, fix the issues before moving on.

To resume after interruption: read `progress.json` to find the last completed step,
then continue from the next one.

---

## STEP 01: Contracts Package

**Goal:** Create the shared JSON schemas that all components depend on.

**Actions:**
1. Create directory `powerbi-agent-contracts/schemas/`
2. Create `ExecutionPlan.schema.json` — JSON Schema draft-07:
   - Required fields: taskId (string, pattern `^task-[0-9]{8}-[0-9]{3}$`), intent (string), targetProject (string), steps (array, minItems 1), rollbackPlan (array of strings), validationProfile (enum: quick/standard/strict/publish-ready)
   - steps items: id (string), type (string), inputs (object), preconditions (string[]), postconditions (string[])
   - constraints object: workspace (string), theme (string), riskMode (enum: auto-write/confirmed-write/dry-run-only)
3. Create `PatchSet.schema.json`:
   - Required: patchSetId, taskId, planStepId, targetFiles (array), generatedBy (enum: pbir-engine/tmdl-engine/template-engine/manual)
   - targetFiles items: relativePath (string), action (enum: create/modify/delete), contentBefore (string), contentAfter (string), diff (string)
   - Additional: reversible (boolean), targetFormatVersion (string), timestamp (date-time)
4. Create `ValidationResult.schema.json`:
   - Required: passed (boolean), profile (enum: quick/standard/strict/publish-ready), issues (array)
   - issues items: ruleId (string), severity (enum: error/warning/info), message (string), file (string), line (integer), autoFixAvailable (boolean)
   - screenshots array: pageName (string), filePath (string), diffFromBaseline (number)
5. Create `AuditEvent.schema.json`:
   - Required: eventId (uuid), timestamp (date-time), actor (enum: user/agent/system/hook), action (string), target (string), outcome (enum: success/failure/rolled_back/blocked/skipped)
   - Additional: sessionId, taskId, riskLevel (enum: low/medium/high), errorCode (string), durationMs (integer), details (object)
6. Create `ProjectManifest.schema.json`:
   - Required: projectRoot, pbipFile
   - report object: path, format (enum: PBIR/LEGACY), definitionFile, pagesDir, pages array, bookmarksDir, themePath, schemaVersion
   - model object: path, format (enum: TMDL/BIM), definitionFile, tablesDir, tables (string[]), measures array, schemaVersion
   - featureFlags object: pbirEnabled, tmdlEnabled, desktopFallbackEnabled (all boolean)
   - warnings (string[])
7. Create `powerbi-agent-contracts/examples/` with 2 valid example JSON files per schema
8. Create `powerbi-agent-contracts/README.md`

**Validation:**
- [ ] All 5 schema files exist and are valid JSON
- [ ] All 10 example files exist and are valid JSON
- [ ] Each example validates against its schema (write a Node.js or Python script to check)
- [ ] README.md exists

**Log entry on success:** `STEP 01 COMPLETE: Contracts package created. 5 schemas, 10 examples, validation script passes.`

---

## STEP 02: Sample PBIP Projects

**Goal:** Create sample Power BI project structures for testing.

**Actions:**
1. Create `powerbi-agent-samples/simple-sales/` with this structure:
   ```
   simple-sales/
     SalesAnalytics.pbip
     SalesAnalytics.Report/
       definition.pbir
       definition/
         version.json
         pages/
           page-001/
             page.json
             visuals/
               visual-001.json
         bookmarks/
       StaticResources/
         SharedResources/
           BaseThemes/
             theme.json
     SalesAnalytics.SemanticModel/
       definition.pbism
       definition/
         model.tmdl
         tables/
           Sales.tmdl
           Date.tmdl
           Product.tmdl
         relationships.tmdl
   ```
2. `SalesAnalytics.pbip` — valid PBIP file with version and artifacts references
3. `definition.pbir` — minimal valid PBIR definition
4. `version.json` — schema version "4.0"
5. `page.json` — page named "Overview" with displayOption "fitToPage", width 1280, height 720
6. `visual-001.json` — a clusteredBarChart visual with position {x:20, y:20, width:600, height:340}, dataRoles binding to Sales.Revenue by Product.Category
7. `theme.json` — minimal Power BI theme with a corporate blue palette
8. `model.tmdl` — model-level metadata
9. `Sales.tmdl` — table with columns (OrderDate dateTime, Revenue double, Quantity int64) and one measure "Total Revenue" = SUM(Sales[Revenue])
10. `Date.tmdl` — standard date table with Date, Year, Month, Quarter columns
11. `Product.tmdl` — table with ProductName, Category, SubCategory columns
12. `relationships.tmdl` — Sales[OrderDate] -> Date[Date] and Sales[ProductKey] -> Product[ProductKey]
13. Create `powerbi-agent-samples/broken-fields/` — copy of simple-sales but with visual-001.json referencing a non-existent column "Sales.NonExistent"
14. Create `powerbi-agent-samples/missing-resources/` — copy of simple-sales but with theme.json referencing a non-existent image

**Validation:**
- [ ] simple-sales/ has all files listed above
- [ ] All JSON files are valid JSON
- [ ] TMDL files follow correct TMDL syntax (indentation, keywords)
- [ ] broken-fields/ has the intentional error
- [ ] missing-resources/ has the intentional error

**Log entry on success:** `STEP 02 COMPLETE: 3 sample PBIP projects created (simple-sales, broken-fields, missing-resources).`

---

## STEP 03: Runtime Solution Scaffold

**Goal:** Create the .NET 8 solution with all projects, interfaces, and dependency injection.

**Actions:**
1. Create `powerbi-agent-runtime/PowerBIAgent.Runtime.sln`
2. Create class library projects:
   - `src/Runtime.Host/` — console app, entry point, DI container, health endpoint
   - `src/Runtime.Core/` — ISession, IExecutionEngine, IPatchSetApplier
   - `src/Runtime.ProjectModel/` — IProjectScanner, ProjectManifest
   - `src/Runtime.PBIR/` — IPbirEngine, page/visual models
   - `src/Runtime.TMDL/` — ITmdlEngine, measure/table models
   - `src/Runtime.Validation/` — IValidationOrchestrator, ValidationResult
   - `src/Runtime.ExternalTools/` — IToolBridge
   - `src/Runtime.Desktop/` — IDesktopAdapter, IDesktopSession
   - `src/Runtime.Publish/` — IPublishAdapter
   - `src/Runtime.Audit/` — IAuditLogger, AuditEvent
   - `src/Runtime.Config/` — IConfigReader, FeatureFlags
3. Create test projects:
   - `tests/Unit/Unit.csproj` referencing all src projects
   - `tests/Integration/Integration.csproj`
4. Set all projects to .NET 8, enable nullable reference types, file-scoped namespaces
5. Add project references: Host references all, Core references ProjectModel/Config/Audit, PBIR references Core/ProjectModel, TMDL references Core/ProjectModel, Validation references Core/PBIR/TMDL/ExternalTools
6. Create public interfaces in each project (method signatures only, throw NotImplementedException)
7. Set up DI in Runtime.Host Program.cs registering all services
8. Add a `/health` HTTP endpoint in Runtime.Host that returns `{ "status": "healthy", "version": "0.1.0" }`
9. Ensure `dotnet build` succeeds with zero errors
10. Ensure `dotnet test` runs (all tests should be placeholder/passing)

**Validation:**
- [ ] `dotnet build powerbi-agent-runtime/PowerBIAgent.Runtime.sln` succeeds with 0 errors
- [ ] `dotnet test powerbi-agent-runtime/PowerBIAgent.Runtime.sln` passes
- [ ] All 11 src projects exist with .csproj files
- [ ] All interfaces have XML doc comments
- [ ] Runtime.Host starts and `/health` returns 200

**Log entry on success:** `STEP 03 COMPLETE: .NET 8 solution created. 11 src projects, 2 test projects. Build: 0 errors. Health endpoint: OK.`

---

## STEP 04: Project Scanner Implementation

**Goal:** Implement the PBIP project scanner that reads a project directory and returns a ProjectManifest.

**Actions:**
1. In `Runtime.ProjectModel`, implement `ProjectScanner : IProjectScanner`
2. Scan logic:
   - Find *.pbip file in directory
   - Find .Report/ subfolder, check for definition.pbir (PBIR) or report.json (LEGACY)
   - Find .SemanticModel/ subfolder, check for model.tmdl (TMDL) or model.bim (BIM)
   - Read version.json for schema versions
   - Enumerate pages/ subdirectories
   - Enumerate tables/ .tmdl files
   - Parse measures from .tmdl files (name and table)
   - Read agent.config.json if present for feature flags
   - Return ProjectManifest matching the contract schema
3. Handle errors: directory not found, no .pbip file, missing Report/Model folders
4. Use error codes: PBI-PROJ-001 (no pbip file), PBI-PROJ-002 (invalid structure)
5. Write unit tests:
   - Scan simple-sales sample → assert correct manifest
   - Scan non-existent directory → assert PBI-PROJ-001 error
   - Scan directory without .pbip → assert PBI-PROJ-001 error
   - Scan broken-fields sample → assert manifest with warnings

**Validation:**
- [ ] `dotnet build` succeeds
- [ ] `dotnet test` passes all new tests
- [ ] Scanning simple-sales/ returns a valid ProjectManifest with correct page count, table names, measure names
- [ ] Error cases return correct error codes

**Log entry on success:** `STEP 04 COMPLETE: ProjectScanner implemented. X tests pass. Scans simple-sales correctly.`

---

## STEP 05: Session Manager Implementation

**Goal:** Implement session lifecycle, locking, backup, and the execution engine skeleton.

**Actions:**
1. In `Runtime.Core`, implement `SessionManager : ISessionManager`
2. `CreateSession(projectPath)` → locks project directory (file-based lock), creates session directory under `.agent/sessions/{sessionId}/`, loads ProjectManifest via scanner
3. Session states: Created → Active → Validating → Publishing → Closed | Failed
4. `CreateBackup()` → copies current project files to session backup directory
5. `Rollback(backupId)` → restores files from backup
6. `Close()` → releases file lock, cleans up temp files
7. Session timeout: 30-minute idle timeout (configurable via IConfigReader)
8. Concurrency: only one active session per project directory at a time
9. Implement `ExecutionEngine : IExecutionEngine` skeleton — receives ExecutionPlan, iterates steps, calls appropriate engine per step.type, checks pre/postconditions
10. Write unit tests:
    - Create session → assert state = Active, lock file exists
    - Create backup → assert backup directory exists with files
    - Rollback → modify a file, rollback, assert original content restored
    - Close → assert lock file removed
    - Concurrent session attempt → assert rejected with PBI-PROJ-003

**Validation:**
- [ ] `dotnet build` succeeds
- [ ] `dotnet test` passes all new tests
- [ ] Session lock prevents concurrent access
- [ ] Backup and rollback work correctly

**Log entry on success:** `STEP 05 COMPLETE: SessionManager implemented. Locking, backup, rollback working. X tests pass.`

---

## STEP 06: TMDL Engine — Read and Create Measures

**Goal:** Parse TMDL files and implement measure creation.

**Actions:**
1. In `Runtime.TMDL`, implement a TMDL parser:
   - Read .tmdl files into object model (Table → Columns[], Measures[], properties)
   - Handle indentation-based TMDL syntax
   - Parse measure blocks: name, expression (multi-line), formatString, displayFolder, description, lineageTag
2. Implement `CreateMeasure(tableName, measureDef)`:
   - Find the target table .tmdl file
   - Generate a unique lineageTag (format: msr-{guid-short})
   - Append the measure block with correct TMDL indentation
   - Return a PatchSet with the file modification
3. Implement `DescribeModel(projectManifest)`:
   - Parse all .tmdl files
   - Return structured model summary (tables, columns, measures, relationships)
4. Protected object detection: skip auto date/time tables, changedProperties
5. Error codes: PBI-TMDL-001 (syntax error), PBI-TMDL-002 (duplicate measure name), PBI-TMDL-003 (table not found)
6. Write unit tests:
   - Parse Sales.tmdl from simple-sales → assert correct columns and measures
   - Create a new measure → assert valid TMDL output
   - Create duplicate measure → assert PBI-TMDL-002 error
   - Create measure on non-existent table → assert PBI-TMDL-003 error
   - DescribeModel → assert all tables, columns, measures listed

**Validation:**
- [ ] `dotnet build` succeeds
- [ ] `dotnet test` passes all new tests
- [ ] Created measure output is valid TMDL syntax (check indentation, keywords, lineageTag)
- [ ] PatchSet contains correct file path and diff

**Log entry on success:** `STEP 06 COMPLETE: TMDL engine implemented. Parser, CreateMeasure, DescribeModel working. X tests pass.`

---

## STEP 07: PBIR Engine — Read and Create Pages

**Goal:** Parse PBIR files and implement page/visual generation.

**Actions:**
1. In `Runtime.PBIR`, implement PBIR reader:
   - Read page.json files → page name, dimensions, display option
   - Read visual JSON files → type, position, dataRoles, title
   - Build report summary (pages, visuals per page, field bindings)
2. Implement `DescribeReport(projectManifest)`:
   - Return structured report summary
3. Implement `GeneratePage(pageName, layout, visuals[])`:
   - Create page directory: `definition/pages/page-{guid-short}/`
   - Generate page.json with name, displayOption, width=1280, height=720
   - Layout engine: implement "dashboard" layout (2x2 grid with header KPI row):
     - Canvas: 1280x720, margins: 20px, gap: 10px
     - KPI row: y=20, height=100
     - Main grid starts at y=130
     - 2x2 cells: each ~615x280
   - For each visual: generate visual-{guid-short}.json with type, position, dataRoles, title
   - Return PatchSet with all created files
4. Read-only file enforcement: reject patches targeting definition.pbir, mobileState.json, semanticModelDiagramLayout.json (error code PBI-PBIR-004)
5. Error codes: PBI-PBIR-001 (schema validation), PBI-PBIR-002 (bad field reference), PBI-PBIR-003 (duplicate page ID), PBI-PBIR-004 (read-only file)
6. Write unit tests:
   - DescribeReport on simple-sales → assert correct page/visual count
   - GeneratePage with 4 visuals in dashboard layout → assert no overlaps, all within canvas
   - GeneratePage → validate all generated JSON against PBIR schema structure
   - Attempt to patch definition.pbir → assert PBI-PBIR-004 error

**Validation:**
- [ ] `dotnet build` succeeds
- [ ] `dotnet test` passes all new tests
- [ ] Generated page.json and visual JSON files are valid JSON
- [ ] Layout positions have no overlapping visuals
- [ ] PatchSet contains all created files

**Log entry on success:** `STEP 07 COMPLETE: PBIR engine implemented. DescribeReport, GeneratePage with dashboard layout. X tests pass.`

---

## STEP 08: Validation Orchestrator — Schema Layer

**Goal:** Implement schema validation for PBIR and TMDL files.

**Actions:**
1. In `Runtime.Validation`, implement `ValidationOrchestrator : IValidationOrchestrator`
2. Implement `Validate(session, profile, scope)`:
   - Profile "quick": schema validation only
   - Profile "standard": schema + semantic (field reference checking)
   - Profile "strict": schema + semantic + rules (placeholder for BPA)
   - Profile "publish-ready": all above + publish readiness checks (placeholder)
3. Schema validation layer:
   - Validate PBIR JSON files: check required fields (name, position for visuals, name for pages)
   - Validate TMDL files: check syntax (table keyword, column/measure blocks, indentation)
   - Validate agent.config.json if present
4. Semantic validation layer:
   - Check that visual field references (Table.Column / Table.Measure) exist in the model
   - Check for duplicate page IDs
   - Check for duplicate measure names
5. Return ValidationResult matching the contract schema
6. Error codes: PBI-VALD-001 through PBI-VALD-010
7. Write unit tests:
   - Validate simple-sales → passes
   - Validate broken-fields → fails with field-reference error
   - Validate after creating a valid measure → passes
   - Validate with duplicate measure → fails

**Validation:**
- [ ] `dotnet build` succeeds
- [ ] `dotnet test` passes all new tests
- [ ] simple-sales validates clean
- [ ] broken-fields correctly reports the non-existent field
- [ ] ValidationResult matches the contract schema

**Log entry on success:** `STEP 08 COMPLETE: Validation orchestrator implemented. Schema + semantic layers. X tests pass.`

---

## STEP 09: MCP Server

**Goal:** Create the MCP server that exposes tools to Claude Code / Copilot CLI.

**Actions:**
1. Create `powerbi-agent-mcp/` as a .NET 8 console app (or Node.js)
2. Implement MCP JSON-RPC handler for stdio transport:
   - Read JSON-RPC messages from stdin
   - Write JSON-RPC responses to stdout
   - Support: initialize, tools/list, tools/call
3. Register these tools:
   - `pbi.project.open` — input: {path, readOnly?}, output: {sessionId, manifest, warnings}
   - `pbi.project.scan` — input: {path}, output: {manifest, warnings}
   - `pbi.model.describe` — input: {sessionId, includeExpressions?, tableFilter?}, output: model summary
   - `pbi.model.apply_tmdl` — input: {sessionId, operations[], dryRun?}, output: {patchSet, validationResult}
   - `pbi.report.describe` — input: {sessionId}, output: report summary
   - `pbi.report.generate_page` — input: {sessionId, pageName, layout, visuals[], dryRun?}, output: {patchSet, validationResult}
   - `pbi.validate.run` — input: {sessionId, profile, scope}, output: validationResult
4. Wire each tool to Runtime via localhost HTTP (Runtime.Host must expose HTTP API)
5. Add Runtime.Host HTTP API endpoints matching each tool
6. Add parameter sanitization: validate path inputs against allowed directories
7. Add health and version endpoints
8. Write tests: each tool success path + error path

**Validation:**
- [ ] MCP server starts and responds to `initialize` message
- [ ] `tools/list` returns all 7 tools with correct schemas
- [ ] Calling `pbi.project.open` with simple-sales path returns a valid manifest
- [ ] Calling with invalid path returns proper error
- [ ] Build succeeds

**Log entry on success:** `STEP 09 COMPLETE: MCP server with 7 tools. stdio transport working. E2E: project.open returns manifest.`

---

## STEP 10: Claude Code Plugin Package

**Goal:** Create the Claude Code plugin that users install to get Power BI agent capabilities.

**Actions:**
1. Create `powerbi-agent-plugin-claude/`
2. Create `plugin.json`:
   ```json
   {
     "name": "powerbi-agent",
     "version": "0.1.0",
     "description": "Power BI Agent — build and modify reports via natural language",
     "mcpServers": {
       "pbi-agent": {
         "command": "dotnet",
         "args": ["run", "--project", "PATH_TO_MCP_SERVER"],
         "env": { "PBI_RUNTIME_PORT": "5100" }
       }
     }
   }
   ```
3. Create skills:
   - `skills/build-report.md` — workflow for generating a report from natural language
   - `skills/refactor-model.md` — workflow for model cleanup
   - `skills/audit-report.md` — workflow for running quality checks
4. Create hooks:
   - `hooks/after-write.sh` — runs pbi.validate.run after file writes
5. Create `install.ps1` — PowerShell script to install the plugin
6. Create `README.md` with installation and usage instructions

**Validation:**
- [ ] plugin.json is valid JSON
- [ ] All skill files exist and contain meaningful workflow descriptions
- [ ] install.ps1 runs without errors
- [ ] README.md has clear installation steps

**Log entry on success:** `STEP 10 COMPLETE: Claude Code plugin created. 3 skills, 1 hook, install script ready.`

---

## STEP 11: Audit Logger

**Goal:** Implement structured audit logging for all operations.

**Actions:**
1. In `Runtime.Audit`, implement `AuditLogger : IAuditLogger`
2. `Log(AuditEvent)` → write structured JSON to audit log file
3. Each AuditEvent matches the contract schema: eventId, timestamp, actor, action, target, outcome, errorCode, durationMs
4. Log file location: `.agent/audits/{date}.jsonl` (one JSON per line)
5. Implement `ExportAuditBundle(sessionId)` → collects all events for a session into a single JSON file
6. Integrate into SessionManager: log session.create, session.close events
7. Integrate into ExecutionEngine: log step.start, step.complete, step.failed events
8. Write unit tests

**Validation:**
- [ ] Creating a session generates an audit event in the log file
- [ ] Audit events match the AuditEvent contract schema
- [ ] ExportAuditBundle returns correct events for a session
- [ ] Tests pass

**Log entry on success:** `STEP 11 COMPLETE: Audit logger implemented. Session and step events logged. X tests pass.`

---

## STEP 12: Config System

**Goal:** Implement layered configuration with feature flags.

**Actions:**
1. In `Runtime.Config`, implement `ConfigReader : IConfigReader`
2. Configuration hierarchy (lower overrides higher):
   - Built-in defaults (hardcoded)
   - User-level: `~/.pbi-agent/runtime.config.json`
   - Project-level: `{PBIP_ROOT}/agent.config.json`
3. Feature flags: pbirEnabled, tmdlEnabled, desktopFallbackEnabled, autoValidateOnWrite, screenshotDiffEnabled
4. Create config schema and template files
5. Write unit tests:
   - Default values when no config files exist
   - Project config overrides user config
   - Feature flag reads correctly

**Validation:**
- [ ] `dotnet build` succeeds
- [ ] Tests pass
- [ ] Config templates are valid JSON

**Log entry on success:** `STEP 12 COMPLETE: Config system implemented. Layered resolution, feature flags. X tests pass.`

---

## STEP 13: Error Code Catalog

**Goal:** Formalize error handling with structured error codes.

**Actions:**
1. Create `powerbi-agent-runtime/src/Runtime.Core/Errors/ErrorCatalog.cs`
2. Define all error codes from the design doc (PBI-PROJ-001 through PBI-CONF-001, ~20 codes)
3. Each error: code, message template, severity, recovery suggestion
4. Create `AgentException` base class that carries error code + details
5. Ensure all existing code uses AgentException instead of generic exceptions
6. Write unit tests verifying error code format and uniqueness

**Validation:**
- [ ] All error codes follow PBI-{DOMAIN}-{NUMBER} format
- [ ] No duplicate error codes
- [ ] All existing throw statements use AgentException
- [ ] Tests pass

**Log entry on success:** `STEP 13 COMPLETE: Error catalog with X error codes. All exceptions standardized.`

---

## STEP 14: End-to-End Integration Test

**Goal:** Verify the full chain works from project open to validated measure creation.

**Actions:**
1. Create an integration test in `tests/Integration/EndToEndTests.cs`
2. Test scenario:
   - Start Runtime.Host
   - Call project.open on simple-sales sample
   - Call model.describe → assert tables and measures
   - Call model.apply_tmdl to create a "YoY Growth" measure on Sales table
   - Call validate.run with profile=standard → assert passes
   - Verify the TMDL file on disk contains the new measure
   - Verify audit log contains the events
   - Call session.close
3. Also test error scenario:
   - Create measure with duplicate name → assert correct error code
   - Open non-existent project → assert correct error code

**Validation:**
- [ ] Integration test passes end-to-end
- [ ] New measure appears in the TMDL file with correct syntax
- [ ] Audit events are recorded
- [ ] Error scenarios return correct codes

**Log entry on success:** `STEP 14 COMPLETE: E2E integration test passes. Full chain: open → describe → create measure → validate → audit → close.`

---

## STEP 15: Final Polish and Documentation

**Goal:** Clean up, add documentation, verify everything builds and tests pass.

**Actions:**
1. Ensure all projects build with zero warnings
2. Add XML doc comments to all public interfaces and methods
3. Create `powerbi-agent-runtime/README.md` with:
   - Architecture overview
   - How to build
   - How to run tests
   - Module descriptions
4. Create `powerbi-agent-mcp/README.md` with:
   - How to start the server
   - Tool catalog with input/output examples
5. Run full test suite: `dotnet test --verbosity normal`
6. Generate a final summary of what was built

**Validation:**
- [ ] `dotnet build` — 0 errors, 0 warnings
- [ ] `dotnet test` — all tests pass
- [ ] All READMEs exist and are accurate
- [ ] All public APIs have doc comments

**Log entry on success:** `STEP 15 COMPLETE: Final polish done. Build: 0 errors, 0 warnings. All X tests pass. Documentation complete.`

---

## Implementation Complete

When all 15 steps are done, the project has:
- Contracts package with 5 JSON schemas
- 3 sample PBIP projects
- .NET 8 runtime with 11 modules
- Working TMDL engine (parse + create measures)
- Working PBIR engine (parse + create pages with dashboard layout)
- Validation orchestrator (schema + semantic layers)
- MCP server with 7 tools
- Claude Code plugin with skills and hooks
- Audit logger
- Config system with feature flags
- Error code catalog with ~20 codes
- End-to-end integration test
- Full documentation