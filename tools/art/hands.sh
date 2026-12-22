#!/usr/bin/env bash
# Builds your own arms in first person (game/art/models/arms.glb and its pictures): gloves closed on the marker, and sleeves.
#   tools/art/hands.sh
# Blender shapes them (tools/art/players/arms.py), Python with numpy and Pillow paints them (arms_paint.py). Then import:
#   godot --headless --path game --import
# BLENDER names another Blender (4.2).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export PYTHONDONTWRITEBYTECODE=1
"${BLENDER:-blender}" -b --factory-startup --python-exit-code 1 -P "$here/players/arms.py" -- "$work" | grep -E "ARMS|GLOVE|Error" || exit 1
python3 "$here/players/arms_paint.py" "$work"
