# Build Report

Generate a Power BI report from a natural language description.

## Workflow

1. **Understand the request**: Parse the user's description to identify:
   - What data to show (measures, dimensions)
   - What visualizations to use (bar charts, line charts, cards, tables)
   - Layout preferences (dashboard, detailed, executive summary)

2. **Open the project**: Call `pbi-project-open` with the PBIP project path.

3. **Describe the model**: Call `pbi-model-describe` to understand available tables, columns, and measures.

4. **Create missing measures**: If the user's request requires measures that don't exist, use `pbi-model-apply_tmdl` to create them.

5. **Generate the page**: Call `pbi-report-generate_page` with:
   - A descriptive page name
   - The layout type ("dashboard" for overview pages)
   - Visual specifications mapping to model fields

6. **Validate**: Call `pbi-validate-run` with profile "standard" to ensure everything is correct.

7. **Report results**: Show the user what was created, including any validation warnings.

## Example

User: "Create a sales dashboard showing revenue by category and monthly trends"

Actions:
- Open project
- Check if "Total Revenue" measure exists; create if missing
- Generate page "Sales Dashboard" with:
  - Card: Total Revenue
  - Clustered bar chart: Revenue by Product.Category
  - Line chart: Revenue by Date.Month
  - Table: Top products by revenue
- Validate
