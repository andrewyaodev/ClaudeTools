# Power BI Agent 平台 — 快速入门指南

本指南帮助您快速安装、配置并使用 Power BI Agent 平台，通过 Claude Code CLI 或 HTTP API 以自然语言方式构建和修改 Power BI 报表。

---

## 目录

1. [环境要求](#1-环境要求)
2. [安装步骤](#2-安装步骤)
3. [快速体验：完整示例](#3-快速体验完整示例)
4. [使用 Claude Code 自然语言交互](#4-使用-claude-code-自然语言交互)
5. [常用操作手册](#5-常用操作手册)
6. [配置说明](#6-配置说明)
7. [错误代码速查](#7-错误代码速查)
8. [常见问题](#8-常见问题)

---

## 1. 环境要求

| 组件 | 版本 | 验证命令 |
|---|---|---|
| .NET SDK | 6.0 或更高 | `dotnet --version` |
| Git | 任意版本 | `git --version` |
| Claude Code CLI | 最新版 | `claude --version` |
| PowerShell (Windows) | 5.1+ | `$PSVersionTable.PSVersion` |

---

## 2. 安装步骤

### 2.1 获取代码

```bash
git clone <仓库地址> powerbi-agent
cd powerbi-agent
```

### 2.2 编译运行时

```bash
cd powerbi-agent-runtime
dotnet build PowerBIAgent.Runtime.sln
```

预期输出：
```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### 2.3 验证安装（运行测试）

```bash
dotnet test PowerBIAgent.Runtime.sln
```

预期输出：41 个测试全部通过。

### 2.4 启动 Runtime API 服务

```bash
dotnet run --project src/Runtime.Host/
```

服务启动在 `http://localhost:5100`。验证方法：

```bash
curl http://localhost:5100/health
# 返回: {"status":"healthy","version":"0.1.0"}
```

### 2.5 安装 Claude Code 插件（可选）

```powershell
powershell -ExecutionPolicy Bypass -File powerbi-agent-plugin-claude/install.ps1
```

---

## 3. 快速体验：完整示例

以下使用自带的 `simple-sales` 示例项目，演示从打开项目到生成报表页面的完整流程。

> **请先确保 Runtime 服务已启动**（参见 2.4）

### 第一步：打开项目

```bash
curl -X POST http://localhost:5100/api/project/open \
  -H "Content-Type: application/json" \
  -d "{\"path\": \"C:/你的路径/powerbi-agent/powerbi-agent-samples/simple-sales\"}"
```

返回结果示例：
```json
{
  "sessionId": "sess-20260326-a1b2c3",
  "manifest": {
    "projectRoot": "C:\\你的路径\\simple-sales",
    "report": {"path": "SalesAnalytics.Report", "format": "PBIR"},
    "model": {"path": "SalesAnalytics.SemanticModel", "format": "TMDL"}
  },
  "warnings": []
}
```

> **记下 `sessionId`**，后续所有操作都需要它。

### 第二步：查看语义模型结构

```bash
curl -X POST http://localhost:5100/api/model/describe \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\"}"
```

返回内容包含所有表、列、度量值和关系：
```json
{
  "tables": [
    {
      "name": "Sales",
      "columns": [
        {"name": "OrderDate", "dataType": "dateTime"},
        {"name": "Revenue", "dataType": "double"},
        {"name": "Quantity", "dataType": "int64"},
        {"name": "ProductKey", "dataType": "int64"}
      ],
      "measures": [
        {"name": "Total Revenue", "expression": "SUM(Sales[Revenue])", "formatString": "#,##0.00"}
      ]
    }
  ],
  "relationships": [
    {"fromColumn": "Sales.OrderDate", "toColumn": "Date.Date"},
    {"fromColumn": "Sales.ProductKey", "toColumn": "Product.ProductKey"}
  ]
}
```

### 第三步：创建新度量值

```bash
curl -X POST http://localhost:5100/api/model/apply-tmdl \
  -H "Content-Type: application/json" \
  -d '{
    "sessionId": "sess-20260326-a1b2c3",
    "operations": [
      {
        "type": "createMeasure",
        "tableName": "Sales",
        "name": "平均收入",
        "expression": "AVERAGE(Sales[Revenue])",
        "formatString": "#,##0.00"
      }
    ]
  }'
```

成功后，`Sales.tmdl` 文件会自动追加：
```
	measure '平均收入' = AVERAGE(Sales[Revenue])
		formatString: #,##0.00
		lineageTag: msr-xxxxxxxx
```

### 第四步：查看报表结构

```bash
curl -X POST http://localhost:5100/api/report/describe \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\"}"
```

### 第五步：生成新的仪表板页面

```bash
curl -X POST http://localhost:5100/api/report/generate-page \
  -H "Content-Type: application/json" \
  -d '{
    "sessionId": "sess-20260326-a1b2c3",
    "pageName": "销售仪表板",
    "layout": "dashboard",
    "visuals": [
      {
        "type": "card",
        "title": "总收入",
        "fields": {"values": "Sales.Total Revenue"}
      },
      {
        "type": "card",
        "title": "平均收入",
        "fields": {"values": "Sales.平均收入"}
      },
      {
        "type": "clusteredBarChart",
        "title": "按产品分类收入",
        "fields": {"category": "Product.ProductName", "values": "Sales.Revenue"}
      },
      {
        "type": "lineChart",
        "title": "收入趋势",
        "fields": {"axis": "Date.Date", "values": "Sales.Revenue"}
      }
    ]
  }'
```

仪表板布局引擎自动排列：
- **KPI 行**（顶部）：2 张卡片，y=20，高度=100
- **主网格**（下方）：2 个图表，2x2 布局

### 第六步：验证项目

```bash
curl -X POST http://localhost:5100/api/validate/run \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\", \"profile\": \"standard\"}"
```

返回：
```json
{
  "profile": "standard",
  "passed": true,
  "issues": []
}
```

### 第七步：关闭会话

```bash
curl -X POST http://localhost:5100/api/session/close \
  -H "Content-Type: application/json" \
  -d "{\"sessionId\": \"sess-20260326-a1b2c3\"}"
```

---

## 4. 使用 Claude Code 自然语言交互

安装插件后，可以直接在 Claude Code 中用自然语言操作 Power BI 项目。

### 启动方式

```bash
# 终端 1：启动 Runtime 服务
cd powerbi-agent-runtime
dotnet run --project src/Runtime.Host/

# 终端 2：进入你的 PBIP 项目目录，启动 Claude Code
cd C:/projects/my-sales-report
claude
```

### 示例对话

```
你: 打开这个 Power BI 项目，告诉我模型里有什么表和度量值

Claude: [调用 pbi-project-open 和 pbi-model-describe]
        项目包含 3 张表：
        - Sales (4 列, 1 个度量值)
        - Date (4 列)
        - Product (3 列)
        已有度量值：Total Revenue = SUM(Sales[Revenue])

你: 在 Sales 表创建一个"同比增长率"度量值

Claude: [调用 pbi-model-apply_tmdl]
        已创建度量值：
        measure '同比增长率' = DIVIDE(...)
            formatString: 0.0%

你: 生成一个叫"管理层仪表板"的新页面，
    包含总收入卡片、同比增长率卡片、
    按产品的柱状图和收入趋势折线图

Claude: [调用 pbi-report-generate_page]
        已生成页面"管理层仪表板"，包含 4 个可视化组件：
        - 2 个 KPI 卡片（顶部行）
        - 2 个图表（下方 2x2 网格）

你: 验证一下项目有没有问题

Claude: [调用 pbi-validate-run]
        验证通过！未发现任何问题。
```

### 内置技能（Skills）

| 技能 | 用途 |
|---|---|
| `/build-report` | 从自然语言描述生成完整报表页面 |
| `/refactor-model` | 清理语义模型（添加格式、文件夹、描述） |
| `/audit-report` | 运行质量审计，输出发现的问题 |

---

## 5. 常用操作手册

### 创建多个度量值

一次请求中可以包含多个操作：

```bash
curl -X POST http://localhost:5100/api/model/apply-tmdl \
  -H "Content-Type: application/json" \
  -d '{
    "sessionId": "SESSION_ID",
    "operations": [
      {
        "type": "createMeasure",
        "tableName": "Sales",
        "name": "总数量",
        "expression": "SUM(Sales[Quantity])",
        "formatString": "#,##0"
      },
      {
        "type": "createMeasure",
        "tableName": "Sales",
        "name": "客单价",
        "expression": "DIVIDE([Total Revenue], COUNTROWS(Sales))",
        "formatString": "¥#,##0.00"
      }
    ]
  }'
```

### 使用网格布局（非仪表板）

将 `layout` 设为 `"grid"` 可以使用均匀网格布局：

```json
{
  "sessionId": "SESSION_ID",
  "pageName": "详细分析",
  "layout": "grid",
  "visuals": [
    {"type": "table", "title": "销售明细", "fields": {}},
    {"type": "matrix", "title": "交叉分析", "fields": {}},
    {"type": "lineChart", "title": "趋势", "fields": {}},
    {"type": "pieChart", "title": "占比", "fields": {}}
  ]
}
```

### 只扫描不创建会话

如果只需要查看项目结构而不需要修改，使用 `/api/project/scan`：

```bash
curl -X POST http://localhost:5100/api/project/scan \
  -H "Content-Type: application/json" \
  -d "{\"path\": \"C:/projects/my-report\"}"
```

---

## 6. 配置说明

### 配置文件层级

| 优先级 | 位置 | 说明 |
|---|---|---|
| 低 | 内置默认值 | 代码中编译的安全默认值 |
| 中 | `~/.pbi-agent/runtime.config.json` | 用户级个人偏好 |
| 高 | `{项目}/.agent/agent.config.json` 或 `{项目}/agent.config.json` | 项目级配置（`.agent/` 优先） |

### 配置项一览

```json
{
  "pbirEnabled": true,
  "tmdlEnabled": true,
  "desktopFallbackEnabled": false,
  "autoValidateOnWrite": true,
  "screenshotDiffEnabled": false,
  "sessionTimeoutMinutes": 30
}
```

| 配置项 | 默认值 | 说明 |
|---|---|---|
| `pbirEnabled` | `true` | 启用 PBIR 报表编辑 |
| `tmdlEnabled` | `true` | 启用 TMDL 模型编辑 |
| `desktopFallbackEnabled` | `false` | 启用 Desktop 预览（尚未实现） |
| `autoValidateOnWrite` | `true` | 写入后自动验证 |
| `sessionTimeoutMinutes` | `30` | 会话超时时间（分钟） |

---

## 7. 错误代码速查

| 错误代码 | 说明 | 解决方法 |
|---|---|---|
| PBI-PROJ-001 | 找不到 .pbip 文件 | 检查路径是否指向包含 .pbip 文件的目录 |
| PBI-PROJ-003 | 项目已有活跃会话 | 先关闭已有会话，或重启服务 |
| PBI-SESS-002 | 会话不存在 | 重新打开项目创建新会话 |
| PBI-TMDL-002 | 度量值名称重复 | 使用不同的度量值名称 |
| PBI-TMDL-003 | 找不到表 | 确认表名正确，检查 SemanticModel 目录 |
| PBI-PBIR-003 | 页面名称重复 | 使用不同的页面名称 |
| PBI-PBIR-004 | 文件只读 | `definition.pbir` 等系统文件不可修改 |
| PBI-VALD-002 | 字段引用不存在 | 检查可视化组件的字段绑定是否匹配模型中的列/度量值 |
| PBI-MCP-001 | 请求 JSON 格式错误 | 检查请求体是否为有效 JSON |
| PBI-MCP-002 | 缺少必填字段 | 确认请求中包含所有必需的字段 |

---

## 8. 常见问题

### Q: 路径应该怎么写？

路径应指向包含 `.pbip` 文件的**目录**，而不是 `.pbip` 文件本身：

```
# 正确
{"path": "C:/projects/my-report"}

# 错误
{"path": "C:/projects/my-report/MyReport.pbip"}
```

### Q: 如何处理"已有活跃会话"错误？

每个项目同一时间只能有一个活跃会话。解决方法：

1. 关闭已有会话：`POST /api/session/close`
2. 或重启 Runtime 服务（会清除所有内存中的会话）

### Q: 支持哪些可视化类型？

常用类型包括：`card`、`clusteredBarChart`、`lineChart`、`table`、`matrix`、`pieChart`。系统接受任意字符串作为类型名。

### Q: 验证配置文件有哪些 profile？

| Profile | 检查内容 | 适用场景 |
|---|---|---|
| `quick` | 仅 JSON/TMDL 语法 | 编辑过程中快速反馈 |
| `standard` | 语法 + 语义（字段引用、重复度量值） | 日常开发默认 |
| `strict` | 全部检查，警告视为错误 | 提交前质量门控 |
| `publish-ready` | 完整验证套件 | 发布前检查 |

### Q: 生成的文件在哪里？

所有生成的文件直接写入 PBIP 项目目录中：
- 新度量值 → `{项目}.SemanticModel/definition/tables/{表名}.tmdl`
- 新页面 → `{项目}.Report/definition/pages/{page-id}/page.json`
- 新可视化 → `{项目}.Report/definition/pages/{page-id}/visuals/{visual-id}.json`
- 审计日志 → `{项目}/.agent/audits/{日期}.jsonl`

### Q: `.agent` 目录需要提交到 Git 吗？

不需要。建议将 `.agent/` 添加到 `.gitignore`：

```
# .gitignore
.agent/
```

---

## 架构概览

```
┌─────────────────────────────────────────────────────┐
│                  Claude Code CLI                     │
│              (自然语言 → 结构化指令)                   │
└───────────────┬─────────────────────────────────────┘
                │ JSON-RPC (stdio)
┌───────────────▼─────────────────────────────────────┐
│               MCP Server (7 个工具)                   │
│          pbi-project-open / pbi-model-describe       │
│     pbi-model-apply_tmdl / pbi-report-generate_page │
│          pbi-report-describe / pbi-validate-run      │
└───────────────┬─────────────────────────────────────┘
                │ HTTP API
┌───────────────▼─────────────────────────────────────┐
│              Runtime API Server                      │
│  ┌──────────┐ ┌──────────┐ ┌────────────────────┐   │
│  │ Session  │ │ TMDL     │ │ PBIR Engine        │   │
│  │ Manager  │ │ Engine   │ │ (报表/页面/布局)    │   │
│  └──────────┘ └──────────┘ └────────────────────┘   │
│  ┌──────────┐ ┌──────────┐ ┌────────────────────┐   │
│  │ Project  │ │ Validation│ │ Audit Logger       │   │
│  │ Scanner  │ │ 验证引擎  │ │ (JSONL 审计日志)   │   │
│  └──────────┘ └──────────┘ └────────────────────┘   │
└───────────────┬─────────────────────────────────────┘
                │ 文件读写
┌───────────────▼─────────────────────────────────────┐
│            PBIP 项目文件 (磁盘)                      │
│     .pbip / .Report (PBIR) / .SemanticModel (TMDL)  │
└─────────────────────────────────────────────────────┘
```
