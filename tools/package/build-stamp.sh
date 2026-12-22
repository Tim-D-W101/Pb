#!/usr/bin/env bash
# Prints a build's stamp, for the packaging scripts to put in the game's files as res://build.txt:
#   line 1  the version (a commit, or a release's tag). Only copies with the same version play together.
#   line 2  the commit's date, for the title screen, which shows both. (The commit's, not the moment of packaging: the
#           Windows, Linux and Android builds of one commit are made minutes apart, and should say the same.)
#   tools/package/build-stamp.sh <version>
set -euo pipefail
version="${1:?the version}"
root="$(cd "$(dirname "$0")/../.." && pwd)"
date="$(TZ=UTC git -C "$root" log -1 --date=format-local:%Y-%m-%d --format=%cd 2>/dev/null)" || date="$(date -u +%Y-%m-%d)"
printf '%s\n%s\n' "$version" "$date"
