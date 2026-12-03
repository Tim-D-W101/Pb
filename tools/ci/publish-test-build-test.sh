#!/usr/bin/env bash
# Checks tools/ci/publish-test-build.sh against a stand-in for `gh` (a folder for the release, whose uploads fail the
# way GitHub's do when a file of that name is already there):
#   - several builds published at once all succeed, and the release ends up with one build's files, whole;
#   - a lock left by a run that died is taken down;
#   - a lock that's held all the while fails the run rather than hanging it.
#   tools/ci/publish-test-build-test.sh            the checks (CI runs this)
#   tools/ci/publish-test-build-test.sh --old      the way it was published before the lock, for comparison: how
#                                                  often two builds at once failed or left a mixed release
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(mktemp -d)"
trap 'rm -rf "$root"' EXIT
export FAKE_RELEASE="$root/release"
export GITHUB_REPOSITORY="someone/pb"
failed=0

# The stand-in: `gh release view|create|upload|delete-asset|edit`.
mkdir -p "$root/bin"
cat > "$root/bin/gh" <<'EOF'
#!/usr/bin/env bash
set -uo pipefail
dir="$FAKE_RELEASE"
[ "${1:-}" = release ] || { echo "gh stand-in: only 'release'" >&2; exit 2; }
verb="$2"; shift 3   # release, the verb, the tag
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
  create) mkdir "$dir" 2>/dev/null ;;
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
  edit) ;;
  *) echo "gh stand-in: no '$verb'" >&2; exit 2 ;;
esac
EOF
chmod +x "$root/bin/gh"
export PATH="$root/bin:$PATH"

# A build's files, each holding the build's name.
build() {
  local name="$1" dir="$root/build-$1"
  mkdir -p "$dir/builds/windows/release" "$dir/builds/server/release"
  printf 'version=%s\ndate=2026-11-30\n' "$name" > "$dir/builds/windows/release/manifest.txt"
  for file in Pb-windows.zip Pb.exe Pb.pck Pb-art-brick.pck Pb-art-concrete.pck Pb-art-timber.pck Pb-art-steel.pck Play.bat; do
    echo "$name" > "$dir/builds/windows/release/$file"
  done
  for file in Pb-server-linux.tar.gz Pb-server-windows.zip; do
    echo "$name" > "$dir/builds/server/release/$file"
  done
}

# The release holds one build, whole: every file says the build its manifest names, and there's no lock left.
whole() {
  local version file
  version="$(grep '^version=' "$FAKE_RELEASE/manifest.txt" 2>/dev/null | cut -d= -f2)"
  [ -n "$version" ] || { echo "no manifest"; return 1; }
  [ ! -e "$FAKE_RELEASE/publishing.lock" ] || { echo "the lock is still there"; return 1; }
  [ "$(ls "$FAKE_RELEASE" | wc -l)" -eq 11 ] || { echo "$(ls "$FAKE_RELEASE" | wc -l) files, not 11"; return 1; }
  for file in "$FAKE_RELEASE"/*; do
    [ "$(basename "$file")" = manifest.txt ] || [ "$(cat "$file")" = "$version" ] ||
      { echo "$(basename "$file") is build $(cat "$file")'s under build $version's manifest"; return 1; }
  done
}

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
    rm -rf "$FAKE_RELEASE"
    pids=()
    for name in a b; do ( cd "$root/build-$name" && old_publish ) > /dev/null 2>&1 & pids+=($!); done
    ok=1
    for pid in "${pids[@]}"; do wait "$pid" || ok=0; done
    { [ "$ok" = 1 ] && whole > /dev/null; } || bad=$((bad + 1))
  done
  echo "Without the lock: $bad of 20 times two builds published at once, one failed or the release was left mixed"
  exit 0
fi

# 1. Three builds at once, twenty times over.
for trial in $(seq 1 20); do
  rm -rf "$FAKE_RELEASE"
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
rm -rf "$FAKE_RELEASE"; mkdir "$FAKE_RELEASE"
touch -d "1 minute ago" "$FAKE_RELEASE/publishing.lock"
if ( cd "$root/build-a" && PUBLISH_WAIT_S=0.05 PUBLISH_STALE_S=2 "$here/publish-test-build.sh" 0123abc ) > "$root/out.txt" 2>&1 && why="$(whole)"; then
  echo "ok: a dead run's lock was taken down and the build published"
else
  echo "::error::a dead run's lock stopped the build: ${why:-it failed}"; cat "$root/out.txt"; failed=1
fi

# 3. A lock held all the while: the run fails, it doesn't hang, and it leaves the other's lock and files alone.
rm -rf "$FAKE_RELEASE"; mkdir "$FAKE_RELEASE"
echo held > "$FAKE_RELEASE/publishing.lock"
if ( cd "$root/build-a" && PUBLISH_WAIT_S=0.05 PUBLISH_TRIES=5 "$here/publish-test-build.sh" 0123abc ) > "$root/out.txt" 2>&1; then
  echo "::error::a build published through another's lock"; failed=1
elif [ "$(ls "$FAKE_RELEASE")" != publishing.lock ] || [ "$(cat "$FAKE_RELEASE/publishing.lock")" != held ]; then
  echo "::error::a build that couldn't get the lock changed the release: $(ls "$FAKE_RELEASE" | tr '\n' ' ')"; failed=1
else
  echo "ok: with the lock held all the while the build gave up, and left the release alone"
fi

exit "$failed"
