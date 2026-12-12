#!/usr/bin/env python3
import ast
import json
from pathlib import Path

root = Path(__file__).resolve().parent

expected = {
    "deviceListGet.json",
    "deviceGet.json",
    "recordListGet.json",
    "deviceListPSSGet.json",
    "panelCondGet.json",
}

actual = {p.name for p in (root / "fixtures").glob("*.json")}
if actual != expected:
    raise RuntimeError("Unexpected fixture inventory")

for name in sorted(expected):
    data = json.loads((root / "fixtures" / name).read_text())
    if not isinstance(data, (dict, list)):
        raise RuntimeError(f"Invalid JSON response: {name}")
    print(f"[PASS] {name}")

ast.parse((root / "mock-panel.py").read_text())
print("[PASS] HTTPS simulator syntax")
