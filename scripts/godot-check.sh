#!/usr/bin/env bash
# Runs the headless Godot checks from docs/plan.md section 6 plus a long soak run.
# Fails on a non-zero exit code or on any ERROR / SCRIPT ERROR / USER ERROR / FATAL / "leaked" line (including at shutdown).
# Usage: scripts/godot-check.sh [soak-minutes]   (default 6 minutes of simulated game time)
set -uo pipefail
cd "$(dirname "$0")/.."
soak_minutes="${1:-6}"
log=$(mktemp)
fail=0
bad_lines='^(ERROR|SCRIPT ERROR|USER ERROR|FATAL)|leak'
run() {
  local expect="$1"; shift
  echo "+ $*"
  "$@" >"$log" 2>&1
  local code=$?
  cat "$log"
  if [ $code -ne 0 ]; then echo "!! exit code $code"; fail=1; fi
  if grep -iE "$bad_lines" "$log" >/dev/null; then echo "!! error/leak lines found:"; grep -iE "$bad_lines" "$log"; fail=1; fi
  if [ -n "$expect" ] && ! grep -q "$expect" "$log"; then echo "!! '$expect' not printed"; fail=1; fi
}
run "" dotnet build godot/WhatDidIDo.Godot.csproj # first: the autoload has to exist when Godot starts
run "" godot --headless --path godot --import
run "SMOKE TEST PASSED" godot --headless --path godot res://Tests/SmokeTest.tscn --quit-after 900
run "MENU TEST PASSED" godot --headless --path godot res://Tests/MenuTest.tscn --quit-after 6000
run "SOUND CHECK PASSED" godot --headless --path godot res://Tests/SoundCheck.tscn --quit-after 6000
run "SOAK TEST PASSED" godot --headless --path godot res://Tests/SoakTest.tscn -- --minutes "$soak_minutes" --script "$PWD/scripts/chaotic.json" --script "$PWD/scripts/chaotic-role.json" --script "$PWD/scripts/conductor-role.json"
rm -f "$log"
if [ $fail -ne 0 ]; then echo "GODOT CHECKS FAILED"; exit 1; fi
echo "GODOT CHECKS OK"
