# Build Report

Generate a Power BI report from a natural language description.

## Workflow

1. **Understand the request**: Parse the user's description to identify:
   - What data to show (measures, dimensions)
   - What visualizations to use (bar charts, line charts, cards, tables)
   - Layout preferences (dashboard, detailed, executive summary)

2. **Open the project**: Call `pbi-project-open` with the PBIP project path.

3. **Describe the model**: Call `pbi-model-describe` with `includeExpressions: true` to understand available tables, columns, and measures.

4. **Create missing measures**: If the user's request requires measures that don't exist, use `pbi-model-apply_tmdl` to create them. Example operation:
   ```json
   {
     "type": "createMeasure",
     "tableName": "Sales",
     "name": "Total Revenue",
     "expression": "SUM(Sales[Revenue])",
     "formatString": "#,##0.00"
   }
   ```

5. **Generate the page**: Call `pbi-report-generate_page` with:
   - A descriptive `pageName`
   - The `layout` type (`"dashboard"` for overview pages with KPI cards, `"grid"` for equal-sized visuals)
   - `visuals` array where each visual has `type`, `title`, and `fields` mapping data roles to `Table.Column` references

6. **Validate**: Call `pbi-validate-run` with profile `"standard"` to ensure everything is correct.

7. **Report results**: Show the user what was created, including any validation warnings.

## Supported Visual Types

card, clusteredBarChart, barChart, lineChart, clusteredColumnChart, pieChart, donutChart, table, matrix, treemap, map, filledMap, funnel, gauge, multiRowCard, areaChart, stackedBarChart, stackedColumnChart, waterfallChart, scatter, ribbon, decompositionTree, keyInfluencers, anomalyDetection

## Field Role Names

- `category` — dimension/axis (e.g., `"Product.Category"`)
- `value` — measure/Y-axis (e.g., `"Sales.Total Revenue"`)
- `values` — for card visuals (e.g., `"Sales.Total Revenue"`)
- `legend` — series grouping (e.g., `"Product.Segment"`)

## Example

User: "Create a sales dashboard showing revenue by category and monthly trends"

Actions:
- Open project
- Describe model to discover available fields
- Check if "Total Revenue" measure exists; create if missing
- Generate page "Sales Dashboard" with layout "dashboard":
  - Card: `{ "type": "card", "title": "Revenue", "fields": { "values": "Sales.Total Revenue" } }`
  - Clustered bar chart: `{ "type": "clusteredBarChart", "title": "Revenue by Category", "fields": { "category": "Product.Category", "value": "Sales.Total Revenue" } }`
  - Line chart: `{ "type": "lineChart", "title": "Monthly Trend", "fields": { "category": "Date.Month", "value": "Sales.Total Revenue" } }`
- Validate with "standard" profile
