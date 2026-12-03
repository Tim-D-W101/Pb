#!/usr/bin/env bash
# Publishes the Windows build and the dedicated servers (builds/windows/release, builds/server/release) as the "latest
# test build" release, which Play.bat and the servers update from. One build at a time.
#   tools/ci/publish-test-build.sh <commit>        (GH_TOKEN and GITHUB_REPOSITORY set, as CI has them)
#
# Two runs publishing at once (two pull requests updated within a minute of each other) fought over the same files:
# an upload replaces a file by taking the old one down and adding the new, and one run's add met the other's ("HTTP
# 422: Validation Failed"), which failed that run's build job. Had neither failed, the release could have been left
# with files from two builds under one manifest. So the release holds a lock while a build goes up: a file
# (publishing.lock) that can be added only if it isn't there. A run that finds it waits its turn. A lock a quarter of
# an hour old was left by a run that died, and is taken down.
set -euo pipefail
sha="${1:?the commit being published}"
repo="${GITHUB_REPOSITORY:?}"
tag=test-build
lock=publishing.lock
# How long between looks at a lock that's held (s), how old a lock is before it's taken for dead (s), and how many
# looks before giving up.
wait_s="${PUBLISH_WAIT_S:-10}"
stale_s="${PUBLISH_STALE_S:-900}"
tries="${PUBLISH_TRIES:-120}"

manifest=builds/windows/release/manifest.txt
notes="The newest build of Pb ($(grep '^version=' "$manifest" | cut -d= -f2), $(grep '^date=' "$manifest" | cut -d= -f2)).
First time: download Pb-windows.zip, unzip it and double-click Play.bat. Play.bat keeps the game up to date: before starting the game it downloads only the files that changed (the art comes in packs of its own, one per asset, Pb-art-*.pck).
To run a dedicated server: Pb-server-windows.zip (Server.bat) or Pb-server-linux.tar.gz (run-server.sh), which keep themselves up to date the same way. Step by step: https://github.com/${repo}/blob/${sha}/docs/hosting.md"

# (Two runs may both find no release and both make one: the second's attempt fails, and the release is there.)
gh release view "$tag" --repo "$repo" >/dev/null 2>&1 ||
  gh release create "$tag" --repo "$repo" --prerelease --target "$sha" --title "Pb: latest test build" --notes "$notes" ||
  gh release view "$tag" --repo "$repo" >/dev/null

work="$(mktemp -d)"
date -u +%FT%TZ > "$work/$lock"
held=
for _ in $(seq 1 "$tries"); do
  # Without --clobber an upload fails if the file is there already: that's the lock.
  if gh release upload "$tag" "$work/$lock" --repo "$repo" >/dev/null 2>&1; then
    held=1
    break
  fi

  made="$(gh release view "$tag" --repo "$repo" --json assets -q ".assets[] | select(.name == \"$lock\") | .createdAt" 2>/dev/null || true)"
  if [ -n "$made" ] && [ $(( $(date -u +%s) - $(date -u -d "$made" +%s) )) -gt "$stale_s" ]; then
    echo "The release's lock is from $made: left by a run that died. Taking it down."
    gh release delete-asset "$tag" "$lock" --repo "$repo" -y >/dev/null 2>&1 || true
  else
    echo "Another build is being published (its lock is from ${made:-just now}); waiting."
    sleep "$wait_s"
  fi
done

if [ -z "$held" ]; then
  echo "::error::Couldn't publish the test build: another build has held the release's lock all the while"
  exit 1
fi

trap 'gh release delete-asset "$tag" "$lock" --repo "$repo" -y >/dev/null 2>&1 || true; rm -rf "$work"' EXIT

# The files first and the manifest last, so a launcher or a server's update never reads a manifest whose files aren't
# up yet.
find builds/windows/release builds/server/release -maxdepth 1 -type f ! -name manifest.txt -print0 |
  xargs -0 gh release upload "$tag" --repo "$repo" --clobber
gh release upload "$tag" "$manifest" --repo "$repo" --clobber
# Then whatever an older build published and this one doesn't (an art pack whose asset is gone, the single art pack of
# builds before there was one per asset). Not the lock: that goes as this ends.
gh release view "$tag" --repo "$repo" --json assets -q '.assets[].name' | while read -r name; do
  [ "$name" = "$lock" ] || [ -f "builds/windows/release/$name" ] || [ -f "builds/server/release/$name" ] ||
    gh release delete-asset "$tag" "$name" --repo "$repo" -y
done
gh release edit "$tag" --repo "$repo" --notes "$notes"
