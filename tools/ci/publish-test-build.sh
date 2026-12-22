#!/usr/bin/env bash
# Publishes one commit's builds together on one release page: the Windows build, the dedicated servers and the Android app
# (builds/windows/release, builds/server/release, builds/android/Pb.apk). One build at a time.
#   tools/ci/publish-test-build.sh <commit>                     the finished game: the "test-build" release, which Play.bat
#                                                               and the servers update from. Only main and version tags.
#   tools/ci/publish-test-build.sh <commit> <number> <title>    a pull request's: a release of its own, "preview-<number>",
#                                                               which only copies downloaded from it update from, and which
#                                                               goes when the pull request closes (tools/ci/remove-previews.sh)
# (GH_TOKEN and GITHUB_REPOSITORY set, as CI has them.) The package has to have been made for that release: PB_CHANNEL,
# tools/package/windows-build.sh.
#
# Two runs publishing at once (two pull requests updated within a minute of each other, when they all published to
# test-build; now two pushes to main) fought over the same files: an upload replaces a file by taking the old one down and
# adding the new, and one run's add met the other's ("HTTP 422: Validation Failed"), which failed that run's build job. Had
# neither failed, the release could have been left with files from two builds under one manifest. So the release holds a
# lock while a build goes up: a file (publishing.lock) that can be added only if it isn't there. A run that finds it waits
# its turn. A lock a quarter of an hour old was left by a run that died, and is taken down.
set -euo pipefail
sha="${1:?the commit being published}"
number="${2:-}"
repo="${GITHUB_REPOSITORY:?}"
tag=test-build
if [ -n "$number" ]; then
  [[ "$number" =~ ^[0-9]+$ ]] || { echo "::error::'$number' isn't a pull request's number"; exit 1; }
  tag="preview-$number"
fi

lock=publishing.lock
# How long between looks at a lock that's held (s), how old a lock is before it's taken for dead (s), and how many
# looks before giving up.
wait_s="${PUBLISH_WAIT_S:-10}"
stale_s="${PUBLISH_STALE_S:-900}"
tries="${PUBLISH_TRIES:-120}"

manifest=builds/windows/release/manifest.txt
apk=builds/android/Pb.apk
version="$(sed -n 's/^version=//p' "$manifest")"
date="$(sed -n 's/^date=//p' "$manifest")"

# A package that updates itself from another release than the one it's on would leave its players on the wrong build.
channel="$(sed -n 's/^channel=//p' "$manifest")"
[ "$channel" = "$tag" ] || { echo "::error::This build was packaged for '$channel', not for $tag (PB_CHANNEL)"; exit 1; }
# The phone's build is the same commit's: a phone and a PC play together only on the same one.
[ -f "$apk" ] || { echo "::error::There's no $apk to publish beside the Windows build"; exit 1; }
apk_version="$(unzip -p "$apk" assets/build.txt | head -n1 | tr -d '\r' || true)"
[ "$apk_version" = "$version" ] || { echo "::error::The Android build is $apk_version and the Windows build $version"; exit 1; }

files="https://github.com/${repo}/releases/download/${tag}"
if [ -z "$number" ]; then
  title="Pb: latest test build"
  about="**The newest finished build of Pb: ${version}** (${date}). A PC and a phone can play together when both are on the same build; the title screen says which yours is."
  updates="From then on Play.bat keeps the game up to date: before starting the game it downloads only the files that changed (the art comes in packs of its own, one per asset, Pb-art-*.pck)."
else
  title="Pb preview ${number}, not finished: ${3:-pull request $number}"
  about="**A look at something still being made: build ${version}** (${date}), from [pull request ${number}](https://github.com/${repo}/pull/${number}). For the finished game, go to the [latest test build](https://github.com/${repo}/releases/tag/test-build)."
  updates="Unzip it to a folder of its own to keep your game as it is. This copy's Play.bat keeps it up to date with this preview. When the preview is over this page goes, and the copy turns into the finished game by itself the next time you double-click Play.bat."
fi

notes="${about}

**On a Windows PC:** download [Pb-windows.zip](${files}/Pb-windows.zip), unzip it and double-click Play.bat. If Windows says it protected your PC, click More info, then Run anyway: the game isn't signed. ${updates}

**On an Android phone** (64-bit, Android 7 or later): open this page on the phone and download [Pb.apk](${files}/Pb.apk). Tap it when it's down; if Android asks, allow the app you opened it from to install apps, then tap Install. If Play Protect says it doesn't know the developer, tap More details, then Install anyway. To update, install the newer Pb.apk over the old one: your settings stay. If Android won't put it over the one you have (a newer build is on the phone), uninstall Pb first.

**A dedicated server:** Pb-server-windows.zip (Server.bat) or Pb-server-linux.tar.gz (run-server.sh), which keep themselves up to date the same way. Step by step: https://github.com/${repo}/blob/${sha}/docs/hosting.md"

# (Two runs may both find no release and both make one: the second's attempt fails, and the release is there.) A preview's
# tag is put on the main branch, not on its commit: GitHub refuses a workflow's token a release on a commit that changes
# the workflows themselves. Nothing is taken from the tag; the notes name the commit.
target=()
[ -n "$number" ] || target=(--target "$sha")
gh release view "$tag" --repo "$repo" >/dev/null 2>&1 ||
  gh release create "$tag" --repo "$repo" --prerelease "${target[@]}" --title "$title" --notes "$notes" ||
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
  echo "::error::Couldn't publish the build to $tag: another build has held the release's lock all the while"
  exit 1
fi

trap 'gh release delete-asset "$tag" "$lock" --repo "$repo" -y >/dev/null 2>&1 || true; rm -rf "$work"' EXIT

# The files first and the manifest last, so a launcher or a server's update never reads a manifest whose files aren't
# up yet.
{
  find builds/windows/release builds/server/release -maxdepth 1 -type f ! -name manifest.txt -print0
  printf '%s\0' "$apk"
} | xargs -0 gh release upload "$tag" --repo "$repo" --clobber
gh release upload "$tag" "$manifest" --repo "$repo" --clobber
# Then whatever an older build published and this one doesn't (an art pack whose asset is gone, the single art pack of
# builds before there was one per asset). Not the lock: that goes as this ends.
gh release view "$tag" --repo "$repo" --json assets -q '.assets[].name' | while read -r name; do
  [ "$name" = "$lock" ] || [ "$name" = "$(basename "$apk")" ] || [ -f "builds/windows/release/$name" ] || [ -f "builds/server/release/$name" ] ||
    gh release delete-asset "$tag" "$name" --repo "$repo" -y
done
gh release edit "$tag" --repo "$repo" --title "$title" --notes "$notes"
echo "Published build $version to https://github.com/${repo}/releases/tag/${tag}"
