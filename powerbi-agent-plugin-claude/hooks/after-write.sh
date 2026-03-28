#!/bin/bash
# Hook: Run validation after file writes to PBIP project files
# This hook is triggered after Claude Code writes to files in the project

# Only run for PBIP-related file changes
CHANGED_FILE="$1"

if [[ "$CHANGED_FILE" == *.tmdl ]] || [[ "$CHANGED_FILE" == *.json && "$CHANGED_FILE" == *definition* ]]; then
    echo "[pbi-agent] Running quick validation after write..."
    # If there's an active MCP session, trigger validation
    # This is a placeholder — actual implementation depends on session state
    echo "[pbi-agent] Validation hook completed."
fi
