#!/usr/bin/env bash
# Checks tools/ci/publish-test-build.sh and remove-previews.sh against a stand-in for `gh` (a folder for each release,
# whose uploads fail the way GitHub's do when a file of that name is already there):
#   - several builds published at once all succeed, and the release ends up with one build's files, whole, the Android app
#     of the same build among them;
#   - a lock left by a run that died is taken down;
#   - a lock that's held all the while fails the run rather than hanging it;
#   - what an older build published and this one doesn't goes, and the Android app stays;
#   - a pull request's build goes to its own preview, and the finished game's release isn't touched;
#   - a build packaged for another release, or with another commit's Android app, isn't published;
#   - a closed pull request's preview goes, an open one's and the finished game stay.
#   tools/ci/publish-test-build-test.sh            the checks (CI runs this)
#   tools/ci/publish-test-build-test.sh --old      the way it was published before the lock, for comparison: how
#                                                  often two builds at once failed or left a mixed release
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(mktemp -d)"
trap 'rm -rf "$root"' EXIT
export FAKE_RELEASES="$root/releases" # a folder for each release
finished="$FAKE_RELEASES/test-build"
export GITHUB_REPOSITORY="someone/pb"
failed=0

# The stand-in: `gh release list|view|create|upload|delete-asset|edit|delete` and `gh pr view` (pull requests 7 and 9 are
# open, the others closed). A release's title and notes are kept beside its folder.
mkdir -p "$root/bin"
cat > "$root/bin/gh" <<'EOF'
#!/usr/bin/env bash
set -uo pipefail
if [ "${1:-} ${2:-}" = "pr view" ]; then
  case "$3" in 7 | 9) echo OPEN ;; *) echo MERGED ;; esac
  exit 0
fi
[ "${1:-}" = release ] || { echo "gh stand-in: only 'release' and 'pr view'" >&2; exit 2; }
if [ "$2" = list ]; then find "$FAKE_RELEASES" -mindepth 1 -maxdepth 1 -type d -printf '%f\n' | sort; exit 0; fi
verb="$2"; dir="$FAKE_RELEASES/$3"; shift 3   # release, the verb, the tag
# What it's called and what it says.
say() {
  while [ $# -gt 0 ]; do
    case "$1" in --title) echo "$2" > "$dir.title" ;; --notes) echo "$2" > "$dir.notes" ;; --target) echo "$2" > "$dir.target" ;; esac
    shift
  done
}
case "$verb" in
  view)
    [ -d "$dir" ] || exit 1
    query=""
    while [ $# -gt 0 ]; do [ "$1" = -q ] && query="$2"; shift; done
    case "$query" in
      "") ;;
      *createdAt*) [ -f "$dir/publishing.lock" ] && date -u -r "$dir/publishing.lock" +%FT%TZ || true ;;
      *) ls "$dir" ;;
    esac ;;
  create) mkdir "$dir" 2>/dev/null && say "$@" ;;
  upload)
    clobber=; files=()
    while [ $# -gt 0 ]; do
      case "$1" in --clobber) clobber=1 ;; --repo) shift ;; *) files+=("$1") ;; esac
      shift
    done
    for file in "${files[@]}"; do
      name="$(basename "$file")"
      [ -n "$clobber" ] && rm -f "$dir/$name"
      # (A moment between taking the old file down and adding the new, as there is on GitHub.)
      sleep 0.0$((RANDOM % 4))
      if ! ( set -o noclobber; cat "$file" > "$dir/$name" ) 2>/dev/null; then
        echo "HTTP 422: Validation Failed ($name)" >&2
        exit 1
      fi
    done ;;
  delete-asset) rm "$dir/$1" 2>/dev/null ;;
  edit) say "$@" ;;
  delete) rm -r "$dir" ;;
  *) echo "gh stand-in: no '$verb'" >&2; exit 2 ;;
esac
EOF
chmod +x "$root/bin/gh"
export PATH="$root/bin:$PATH"

# A build's files, each holding the build's name ($1), packaged for the release $2 (test-build). The Android app is a zip
# with the name in its stamp.
build() {
  local name="$1" dir="$root/build-$1"
  mkdir -p "$dir/builds/windows/release" "$dir/builds/server/release" "$dir/builds/android/assets"
  printf 'version=%s\ndate=2026-11-30\nchannel=%s\n' "$name" "${2:-test-build}" > "$dir/builds/windows/release/manifest.txt"
  printf '%s\n2026-11-30\n' "$name" > "$dir/builds/android/assets/build.txt"
  (cd "$dir/builds/android" && zip -q Pb.apk assets/build.txt)
  for file in Pb-windows.zip Pb.exe Pb.pck Pb-art-brick.pck Pb-art-concrete.pck Pb-art-timber.pck Pb-art-steel.pck Play.bat; do
    echo "$name" > "$dir/builds/windows/release/$file"
  done
  for file in Pb-server-linux.tar.gz Pb-server-windows.zip; do
    echo "$name" > "$dir/builds/server/release/$file"
  done
}

# The build a published file is of.
of() { case "$1" in *.apk) unzip -p "$1" assets/build.txt | head -n1 ;; *) cat "$1" ;; esac; }

# A release ($1, the finished game's) holds one build, whole: every file says the build its manifest names, and there's no
# lock left. $2 is how many files that is.
whole() {
  local dir="${1:-$finished}" files="${2:-12}" version file
  version="$(grep '^version=' "$dir/manifest.txt" 2>/dev/null | cut -d= -f2)"
  [ -n "$version" ] || { echo "no manifest"; return 1; }
  [ ! -e "$dir/publishing.lock" ] || { echo "the lock is still there"; return 1; }
  [ "$(ls "$dir" | wc -l)" -eq "$files" ] || { echo "$(ls "$dir" | wc -l) files, not $files"; return 1; }
  for file in "$dir"/*; do
    [ "$(basename "$file")" = manifest.txt ] || [ "$(of "$file")" = "$version" ] ||
      { echo "$(basename "$file") is build $(of "$file")'s under build $version's manifest"; return 1; }
  done
}

ok() { echo "ok: $1"; }
bad() { echo "::error::$1"; [ -z "${2:-}" ] || cat "$2"; failed=1; }
fresh() { rm -rf "$FAKE_RELEASES"; mkdir -p "$FAKE_RELEASES"; }

# The way it was published before the lock (the workflow's own lines).
old_publish() {
  gh release view test-build --repo "$GITHUB_REPOSITORY" >/dev/null 2>&1 || gh release create test-build --repo "$GITHUB_REPOSITORY" || true
  find builds/windows/release builds/server/release -maxdepth 1 -type f ! -name manifest.txt -print0 |
    xargs -0 gh release upload test-build --repo "$GITHUB_REPOSITORY" --clobber || return 1
  gh release upload test-build builds/windows/release/manifest.txt --repo "$GITHUB_REPOSITORY" --clobber || return 1
}

for name in a b c; do build "$name"; done

if [ "${1:-}" = --old ]; then
  bad=0
  for trial in $(seq 1 20); do
    fresh
    pids=()
    for name in a b; do ( cd "$root/build-$name" && old_publish ) > /dev/null 2>&1 & pids+=($!); done
    ok=1
    for pid in "${pids[@]}"; do wait "$pid" || ok=0; done
    { [ "$ok" = 1 ] && whole "$finished" 11 > /dev/null; } || bad=$((bad + 1))
  done
  echo "Without the lock: $bad of 20 times two builds published at once, one failed or the release was left mixed"
  exit 0
fi

# 1. Three builds at once, twenty times over.
for trial in $(seq 1 20); do
  fresh
  pids=()
  for name in a b c; do
    ( cd "$root/build-$name" && PUBLISH_WAIT_S=0.05 "$here/publish-test-build.sh" 0123abc ) > "$root/out-$name.txt" 2>&1 &
    pids+=($!)
  done
  for index in 0 1 2; do
    if ! wait "${pids[$index]}"; then
      echo "::error::trial $trial: a build failed to publish alongside the others"; cat "$root"/out-*.txt; failed=1
    fi
  done
  if ! why="$(whole)"; then
    echo "::error::trial $trial: the release was left wrong: $why"; failed=1
  fi
done
[ "$failed" = 0 ] && echo "ok: three builds published at once, 20 times: all three succeeded each time, and the release was one build's, whole"

# 2. A lock left by a run that died (a minute old, where two seconds is stale).
fresh; mkdir "$finished"
touch -d "1 minute ago" "$finished/publishing.lock"
if ( cd "$root/build-a" && PUBLISH_WAIT_S=0.05 PUBLISH_STALE_S=2 "$here/publish-test-build.sh" 0123abc ) > "$root/out.txt" 2>&1 && why="$(whole)"; then
  echo "ok: a dead run's lock was taken down and the build published"
else
  echo "::error::a dead run's lock stopped the build: ${why:-it failed}"; cat "$root/out.txt"; failed=1
fi

# 3. A lock held all the while: the run fails, it doesn't hang, and it leaves the other's lock and files alone.
fresh; mkdir "$finished"
echo held > "$finished/publishing.lock"
if ( cd "$root/build-a" && PUBLISH_WAIT_S=0.05 PUBLISH_TRIES=5 "$here/publish-test-build.sh" 0123abc ) > "$root/out.txt" 2>&1; then
  echo "::error::a build published through another's lock"; failed=1
elif [ "$(ls "$finished")" != publishing.lock ] || [ "$(cat "$finished/publishing.lock")" != held ]; then
  echo "::error::a build that couldn't get the lock changed the release: $(ls "$finished" | tr '\n' ' ')"; failed=1
else
  echo "ok: with the lock held all the while the build gave up, and left the release alone"
fi

# 4. What an older build published and this one doesn't goes; the Android app stays.
fresh; mkdir "$finished"
echo old > "$finished/Pb-art-gone.pck"
echo old > "$finished/Pb-art.pck"
if ( cd "$root/build-a" && "$here/publish-test-build.sh" 0123abc ) > "$root/out.txt" 2>&1 && why="$(whole)" && [ -f "$finished/Pb.apk" ]; then
  ok "an older build's leftovers went, and the Android app stayed"
else
  bad "the release was left wrong: ${why:-it failed}" "$root/out.txt"
fi

# 5. A pull request's build: a preview of its own, called what a player can understand (its title in it as it is, whatever
#    is in it), the finished game untouched; then its next build, over it.
build p1 preview-7
build p2 preview-7
before="$(cat "$finished"/* "$finished.notes" | sha256sum)"
title='Better grass; $(touch '"$root"'/oops) `x` "quoted"'
for name in p1 p2; do
  if ! ( cd "$root/build-$name" && "$here/publish-test-build.sh" 0123abc 7 "$title" ) > "$root/out.txt" 2>&1 || ! why="$(whole "$FAKE_RELEASES/preview-7")"; then
    bad "preview $name wasn't published whole: ${why:-it failed}" "$root/out.txt"
  fi
done
if [ "$(grep '^version=' "$FAKE_RELEASES/preview-7/manifest.txt")" != version=p2 ]; then
  bad "the preview isn't its newest build"
elif [ "$(cat "$finished"/* "$finished.notes" | sha256sum)" != "$before" ]; then
  bad "publishing a preview changed the finished game's release"
elif [ -e "$root/oops" ] || [ "$(cat "$FAKE_RELEASES/preview-7.title")" != "Pb preview 7, not finished: $title" ]; then
  bad "the preview is called $(cat "$FAKE_RELEASES/preview-7.title")"
elif [ -e "$FAKE_RELEASES/preview-7.target" ]; then
  bad "the preview's tag was asked for on its commit (GitHub refuses that when the commit changes a workflow)"
elif ! grep -q "download/preview-7/Pb.apk" "$FAKE_RELEASES/preview-7.notes" || ! grep -q "download/test-build/Pb.apk" "$finished.notes"; then
  bad "the notes don't link the Android app"
else
  ok "a pull request's builds went to its own preview, and the finished game stayed as it was"
fi

# 6. A build packaged for another release, or beside another commit's Android app, or none, isn't published.
refused() {
  local why="$1"; shift
  if "$here/publish-test-build.sh" "$@" > "$root/out.txt" 2>&1; then bad "published $why" "$root/out.txt"; else ok "not published: $why"; fi
}
before="$(cat "$FAKE_RELEASES"/*/* | sha256sum)"
cd "$root/build-p1" && refused "a preview's package as the finished game" 0123abc
cd "$root/build-a" && refused "the finished game's package as a preview" 0123abc 7 "x"
cp "$root/build-b/builds/android/Pb.apk" builds/android/Pb.apk && refused "another commit's Android app" 0123abc
rm builds/android/Pb.apk && refused "a build without its Android app" 0123abc
cd "$root"
[ "$(cat "$FAKE_RELEASES"/*/* | sha256sum)" = "$before" ] || bad "a refused build changed a release"

# 7. Previews go with their pull requests: 7 and 9 are open, 8 was merged.
mkdir -p "$FAKE_RELEASES"/{preview-8,preview-9,v0.5.0}
"$here/remove-previews.sh" > "$root/out.txt" 2>&1 || bad "the sweep of old previews failed" "$root/out.txt"
left="$(ls -d "$FAKE_RELEASES"/*/ | xargs -n1 basename | tr '\n' ' ')"
[ "$left" = "preview-7 preview-9 test-build v0.5.0 " ] && ok "a merged pull request's preview went, the rest stayed" || bad "after the sweep there were: $left" "$root/out.txt"
"$here/remove-previews.sh" 7 > "$root/out.txt" 2>&1 && "$here/remove-previews.sh" 7 >> "$root/out.txt" 2>&1 || bad "closing a pull request failed" "$root/out.txt"
left="$(ls -d "$FAKE_RELEASES"/*/ | xargs -n1 basename | tr '\n' ' ')"
[ "$left" = "preview-9 test-build v0.5.0 " ] && ok "a closed pull request's own preview went (and asking again is no trouble)" || bad "after closing 7 there were: $left" "$root/out.txt"

exit "$failed"
