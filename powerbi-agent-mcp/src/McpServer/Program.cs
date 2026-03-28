using System.Text.Json;
using PowerBIAgent.McpServer;

// MCP Server — reads JSON-RPC from stdin, writes to stdout
var server = new McpJsonRpcServer();
await server.RunAsync();
