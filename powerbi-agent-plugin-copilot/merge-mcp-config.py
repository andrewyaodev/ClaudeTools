"""Safely merge pbi-agent into an existing mcp-config.json without reformatting.

Usage: python merge-mcp-config.py <dest_path> <csproj_path>
Prints: SKIP | MERGED | CREATED
"""
import json
import os
import sys

dest = sys.argv[1]
csproj = sys.argv[2]

new_entry = {
    "type": "stdio",
    "command": "dotnet",
    "args": ["run", "--project", csproj],
    "env": {"PBI_RUNTIME_URL": "http://localhost:5100"},
    "tools": ["*"]
}

if os.path.exists(dest):
    with open(dest, encoding="utf-8-sig") as f:
        data = json.load(f)
    if "pbi-agent" in data.get("mcpServers", {}):
        print("SKIP")
        sys.exit(0)
    data.setdefault("mcpServers", {})["pbi-agent"] = new_entry
    print("MERGED")
else:
    data = {"mcpServers": {"pbi-agent": new_entry}}
    print("CREATED")

with open(dest, "w", encoding="utf-8", newline="\n") as f:
    json.dump(data, f, indent=2, ensure_ascii=False)
    f.write("\n")
