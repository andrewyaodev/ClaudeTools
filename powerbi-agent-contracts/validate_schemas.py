#!/usr/bin/env python3
"""Validate all example JSON files against their corresponding schemas."""

import json
import sys
from pathlib import Path

try:
    import jsonschema
except ImportError:
    print("Installing jsonschema...")
    import subprocess
    subprocess.check_call([sys.executable, "-m", "pip", "install", "jsonschema", "-q"])
    import jsonschema

SCHEMA_DIR = Path(__file__).parent / "schemas"
EXAMPLE_DIR = Path(__file__).parent / "examples"

# Map example file prefixes to schema files
SCHEMA_MAP = {
    "ExecutionPlan": "ExecutionPlan.schema.json",
    "PatchSet": "PatchSet.schema.json",
    "ValidationResult": "ValidationResult.schema.json",
    "AuditEvent": "AuditEvent.schema.json",
    "ProjectManifest": "ProjectManifest.schema.json",
}

def main():
    errors = 0
    validated = 0

    # Check schemas are valid JSON
    for schema_file in SCHEMA_DIR.glob("*.json"):
        try:
            with open(schema_file, "r", encoding="utf-8") as f:
                json.load(f)
            print(f"  [OK] Schema {schema_file.name} is valid JSON")
        except json.JSONDecodeError as e:
            print(f"  [FAIL] Schema {schema_file.name}: {e}")
            errors += 1

    # Validate each example against its schema
    for example_file in sorted(EXAMPLE_DIR.glob("*.json")):
        prefix = example_file.name.split("-")[0]
        # Handle multi-word prefixes like "ValidationResult"
        for key in SCHEMA_MAP:
            if example_file.name.startswith(key):
                prefix = key
                break

        schema_name = SCHEMA_MAP.get(prefix)
        if not schema_name:
            print(f"  [SKIP] {example_file.name}: no matching schema")
            continue

        schema_path = SCHEMA_DIR / schema_name
        with open(schema_path, "r", encoding="utf-8") as f:
            schema = json.load(f)
        with open(example_file, "r", encoding="utf-8") as f:
            example = json.load(f)

        try:
            jsonschema.validate(instance=example, schema=schema)
            print(f"  [OK] {example_file.name} validates against {schema_name}")
            validated += 1
        except jsonschema.ValidationError as e:
            print(f"  [FAIL] {example_file.name}: {e.message}")
            errors += 1

    print(f"\n{'='*60}")
    print(f"Validated: {validated}, Errors: {errors}")
    if errors:
        print("VALIDATION FAILED")
        sys.exit(1)
    else:
        print("ALL VALIDATIONS PASSED")
        sys.exit(0)

if __name__ == "__main__":
    main()
