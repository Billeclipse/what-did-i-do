#!/usr/bin/env bash
# Runs the headless Godot checks from docs/plan.md section 6 and fails on any ERROR line.
set -uo pipefail
cd "$(dirname "$0")/.."
log=$(mktemp)
fail=0
run() {
  echo "+ $*"
  "$@" >"$log" 2>&1
  local code=$?
  cat "$log"
  if [ $code -ne 0 ]; then echo "!! exit code $code"; fail=1; fi
  if grep -E "^(ERROR|SCRIPT ERROR|USER ERROR):" "$log" >/dev/null; then echo "!! ERROR lines found"; fail=1; fi
}
run godot --headless --path godot --import
run dotnet build godot/WhatDidIDo.Godot.csproj
run godot --headless --path godot res://Tests/SmokeTest.tscn --quit-after 900
grep -q "SMOKE TEST PASSED" "$log" || { echo "!! SMOKE TEST PASSED not printed"; fail=1; }
rm -f "$log"
if [ $fail -ne 0 ]; then echo "GODOT CHECKS FAILED"; exit 1; fi
echo "GODOT CHECKS OK"
