#!/usr/bin/env bash
# Exports the art as one pack per asset (each record in game/data/assets.jsonc), into <game>/art/
# Pb-art-<id>.pck, which the exported game mounts when it starts (game/core/ArtFiles.cs). A new or
# re-imported texture or model then costs players just its own pack, not all the art. A file belongs to
# the asset whose id begins its name (dirt_albedo.jpg to dirt, oil_drum_Image_0.jpg to oil_drum).
# Each pack's stamp (a hash of its files with their import settings, the project settings and the
# Godot version) goes into <stamps> as "pack=<stamp> art/Pb-art-<id>.pck". A fresh import doesn't give
# byte-identical files, so with PB_RELEASE_URL set, a pack whose stamp a published manifest already lists is
# downloaded from that release and reused as it is, after checking it against the published SHA-256. It can name
# several releases, looked in one after another (CI gives a pull request its own preview, then the test build: a
# preview's first build reuses the test build's packs). Needs an imported project (tools/ci/import.sh).
#   tools/package/art-packs.sh path/to/godot <game> <stamps>
set -euo pipefail
godot="${1:?path to the Godot .NET binary}"
game="${2:?the exported game folder}"
stamps="${3:?where to write the pack stamps}"
root="$(cd "$(dirname "$0")/../.." && pwd)"
mkdir -p "$game/art"
: > "$stamps"

# Longest ids first, so an id that begins another's name doesn't take its files.
ids="$(grep -o '"id": "[A-Za-z0-9_-]*"' "$root/game/data/assets.jsonc" | cut -d'"' -f4 | awk '{ print length, $0 }' | sort -rn | cut -d' ' -f2-)"
declare -A owned
while IFS= read -r f; do
  name="$(basename "$f")"
  owner=""
  for id in $ids; do
    case "$name" in "${id}_"* | "${id}."*) owner="$id"; break ;; esac
  done
  if [ -z "$owner" ]; then
    echo "::error::$f belongs to no asset in game/data/assets.jsonc"
    exit 1
  fi
  owned[$owner]+="$f"$'\n'
done < <(cd "$root/game" && find art -type f ! -name '*.import' ! -name '.*' | LC_ALL=C sort)

read -r -a releases <<< "${PB_RELEASE_URL:-}"
published=()
for release in "${releases[@]}"; do
  list="$(mktemp)"
  curl -fsSL "$release/manifest.txt" -o "$list" || : > "$list"
  published+=("$list")
done

# Fetches the pack $1 with the stamp $2 from the first release that has it, or fails.
reuse() {
  local pack="$1" stamp="$2" i want
  for i in "${!releases[@]}"; do
    grep -qxF "pack=$stamp $pack" "${published[$i]}" || continue
    want="$(awk -v p="$pack" '$1 ~ /^file=/ && $3 == p { sub(/^file=/, "", $1); print $1 }' "${published[$i]}")"
    if [ -n "$want" ] && curl -fsSL "${releases[$i]}/$(basename "$pack")" -o "$game/$pack" &&
       [ "$(sha256sum "$game/$pack" | cut -d' ' -f1)" = "$want" ]; then
      return 0
    fi
  done
  return 1
}
version="$("$godot" --version)"
reused=0
made=0
for id in $(printf '%s\n' "${!owned[@]}" | LC_ALL=C sort); do
  mapfile -t files < <(printf '%s' "${owned[$id]}")
  pack="art/Pb-art-$id.pck"
  stamp="$( (cd "$root/game" && for f in "${files[@]}"; do
      sha256sum "$f"
      if [ -f "$f.import" ]; then sha256sum "$f.import"; fi
    done && sha256sum project.godot && echo "$version") | sha256sum | cut -c1-16)"
  echo "pack=$stamp $pack" >> "$stamps"
  if reuse "$pack" "$stamp"; then
    reused=$((reused + 1))
    continue
  fi
  "$root/tools/package/art-pack.sh" "$godot" "$game/$pack" "${files[@]}"
  made=$((made + 1))
done
echo "Art packs: $((reused + made)) in $game/art ($(du -sh "$game/art" | cut -f1)): $made exported, $reused unchanged since the published build and reused"
