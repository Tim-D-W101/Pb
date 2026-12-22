#!/usr/bin/env bash
# Builds the three players' models and pictures from the two generated men (tools/art/players/source_a.glb, source_b.glb):
#   tools/art/players.sh [a b c]
# Blender shapes them (tools/art/players/shape.py), Python with numpy and Pillow paints them (paint.py). Then import:
#   godot --headless --path game --import
# BLENDER names another Blender (4.2).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export PYTHONDONTWRITEBYTECODE=1
"${BLENDER:-blender}" -b --factory-startup --python-exit-code 1 -P "$here/players/shape.py" -- "$work" "$@" | grep -E "PLAYERS|GLOVE|Error" || exit 1
python3 "$here/players/paint.py" "$work" "$@"
