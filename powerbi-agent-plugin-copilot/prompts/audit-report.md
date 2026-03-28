# Audit Report

Run quality checks on a Power BI project and generate a findings report.

## Workflow

1. **Open the project**: Call `pbi-project-open` with `readOnly: true` to prevent accidental modifications.

2. **Run validation**: Call `pbi-validate-run` with profile `"strict"` for comprehensive checks.

3. **Describe model and report**: Call `pbi-model-describe` and `pbi-report-describe` for full context.

4. **Analyze findings**:
   - Schema issues (malformed JSON, missing required fields)
   - Semantic issues (broken field references, orphan measures)
   - Quality issues (missing format strings, undocumented measures)
   - Layout issues (overlapping visuals, off-canvas elements)

5. **Generate report**: Present findings organized by severity:
   - **Errors** — must fix before publishing
   - **Warnings** — should fix for quality
   - **Info** — suggestions for improvement

6. **Suggest fixes**: For each issue, provide a recommended action:
   - Auto-fixable issues: offer to fix immediately (requires re-opening without `readOnly`)
   - Manual issues: describe what needs to change

## Output Format

```
## Audit Results for [Project Name]

### Errors (X)
- [PBI-VALD-002] Visual references non-existent field 'Sales.NonExistent'
  Fix: Update visual binding to use an existing field

### Warnings (Y)
- Missing format string on measure 'Total Revenue'
  Fix: Add formatString: #,##0.00

### Passed Checks
- All page.json files have required fields
- No duplicate measure names
- All visual positions within canvas bounds
```
