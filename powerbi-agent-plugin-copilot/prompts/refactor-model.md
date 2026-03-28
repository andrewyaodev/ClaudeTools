# Refactor Model

Clean up and improve a Power BI semantic model.

## Workflow

1. **Open the project**: Call `pbi-project-open` with the project path.

2. **Describe the model**: Call `pbi-model-describe` with `includeExpressions: true` to get the full model inventory.

3. **Identify improvements**:
   - Measures without format strings
   - Missing display folders for organization
   - Duplicate or similar measure names
   - Missing descriptions on key measures
   - Opportunities for calculated columns or measure groups

4. **Apply changes**: Use `pbi-model-apply_tmdl` for each improvement:
   - Add format strings to numeric measures (e.g., `"#,##0.00"` for currency, `"0.00%"` for percentages)
   - Organize measures into display folders
   - Add descriptions to undocumented measures

5. **Validate**: Run `pbi-validate-run` with profile `"strict"` for comprehensive checks.

6. **Report**: Show a summary of all changes made and any remaining issues.

## Best Practices

- Never modify auto-generated date tables
- Preserve existing lineage tags
- Use consistent naming conventions (Title Case for measures)
- Group related measures in display folders (e.g., "Revenue Metrics", "Growth Rates")
- Use `dryRun: true` first to preview changes before applying
