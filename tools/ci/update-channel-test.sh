#!/usr/bin/env bash
# Checks that a copy of the game, and a dedicated server, keep themselves up to date from the release they belong to
# (tools/package/windows/update.ps1; tools/package/server/update-server.sh and .ps1), against releases served from a folder:
#   - a copy from before there were previews (nothing in it says where it's from) gets the finished game's newest build,
#     downloading only the files that changed;
#   - a preview's copy gets the preview's newest build, and once the preview is gone goes back to the finished game;
#   - with nothing to download from, a copy starts as it is.
# The PowerShell ones run where there's PowerShell (pwsh, as on GitHub's machines), with a stand-in for robocopy.
#   tools/ci/update-channel-test.sh
set -uo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
work="$(mktemp -d)"
server=
trap '[ -z "$server" ] || kill "$server" 2>/dev/null; rm -rf "$work"' EXIT
failed=0
ok() { echo "ok: $1"; }
bad() { echo "::error::$1"; [ -z "${2:-}" ] || cat "$2"; failed=1; }

# A release $1 holding the game's build $2 and the servers', as windows-build.sh and server-build.sh lay them out: two of
# the game's own files (one the same in every build), the whole game and the servers' packages.
release() {
  local tag="$1" version="$2" dir="$work/releases/$1" game="$work/make/Pb" f
  rm -rf "$dir" "$work/make"; mkdir -p "$dir" "$game/art" "$work/make/Pb-server"
  echo "$version" > "$game/Pb.pck"; echo same > "$game/art/Pb-art-same.pck"
  cp "$root/tools/package/windows/update.ps1" "$game/"
  printf '#!/bin/sh\necho "started $(cat "$(dirname "$0")/Pb.pck")" > "$(dirname "$0")/started.txt"\n' > "$game/Pb.exe"; chmod +x "$game/Pb.exe"
  {
    printf 'version=%s\ndate=today\n' "$version"
    [ -n "${3:-}" ] || printf 'channel=%s\n' "$tag"
    echo engine=1
    for f in Pb.pck art/Pb-art-same.pck update.ps1; do
      printf 'file=%s %s %s\n' "$(sha256sum "$game/$f" | cut -d' ' -f1)" "$(stat -c %s "$game/$f")" "$f"
    done
  } > "$game/manifest.txt"
  cp "$game/manifest.txt" "$game/Pb.pck" "$game/update.ps1" "$dir/"   # (the art pack isn't offered: nobody should ask for it)
  for f in linux windows; do
    rm -rf "$work/make/Pb-server"; mkdir "$work/make/Pb-server"
    echo "$version" > "$work/make/Pb-server/version.txt"; echo settings > "$work/make/Pb-server/server.jsonc"
    [ -n "${3:-}" ] || echo "$tag" > "$work/make/Pb-server/channel.txt"
    printf '#!/bin/sh\n' > "$work/make/Pb-server/Pb.x86_64"; chmod +x "$work/make/Pb-server/Pb.x86_64"
    cp "$root/tools/package/server"/update-server.* "$work/make/Pb-server/"
    [ $f = linux ] && tar -czf "$dir/Pb-server-linux.tar.gz" -C "$work/make" Pb-server || (cd "$work/make" && zip -qr "$dir/Pb-server-windows.zip" Pb-server)
  done
}

# A player's copy of the game ($1) or a server ($2), of the release $3 as it is now.
copy_game() { rm -rf "$1"; cp -a "$work/make/Pb" "$1"; }
copy_server() { rm -rf "$1"; cp -a "$work/make/Pb-server" "$1"; echo mine > "$1/server.jsonc"; }

# (A web server that's there before anything asks it, and answers 404 for what isn't.)
mkdir -p "$work/releases" "$work/temp"
python3 -I -c '
import functools, http.server, sys
class Quiet(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *a): pass
s = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Quiet, directory=sys.argv[1]))
print(s.server_port, flush=True)
s.serve_forever()' "$work/releases" > "$work/port" &
server=$!
for _ in $(seq 50); do [ -s "$work/port" ] && break; sleep 0.1; done
export PB_RELEASES_URL="http://127.0.0.1:$(cat "$work/port")" TEMP="$work/temp" no_proxy=127.0.0.1 NO_PROXY=127.0.0.1

# Runs an updater and says what it left: the build, its channel, and the server's own settings if it has any.
kind=game
update() {
  if [ $kind = game ]; then
    rm -f "$1/started.txt"
    pwsh -NoProfile -File "$1/update.ps1" > "$work/out.txt" 2>&1
    for _ in $(seq 50); do [ -s "$1/started.txt" ] && break; sleep 0.1; done
    echo "$(cat "$1/started.txt" 2>/dev/null), $(sed -n 's/^channel=//p' "$1/manifest.txt")"
  elif [ $kind = powershell ]; then
    pwsh -NoProfile -File "$1/update-server.ps1" > "$work/out.txt" 2>&1
    echo "$(cat "$1/version.txt"), $(cat "$1/channel.txt" 2>/dev/null), $(cat "$1/server.jsonc")"
  else
    "$1/update-server.sh" > "$work/out.txt" 2>&1
    echo "$(cat "$1/version.txt"), $(cat "$1/channel.txt" 2>/dev/null), $(cat "$1/server.jsonc")"
  fi
}
check() { [ "$2" = "$3" ] && ok "$1" || bad "$1: it's '$2', not '$3'" "$work/out.txt"; }

checks() {
  local what="$1" said="$2" mine="$3" copy="$work/copy-$kind"
  make() { if [ $kind = game ]; then copy_game "$1"; else copy_server "$1"; fi; }
  rm -rf "$work/releases"/*
  release test-build old none; make "$copy"            # from before there were previews: it doesn't say where it's from
  release test-build new
  check "$what from before previews gets the finished game's newest build" "$(update "$copy")" "${said}new, test-build$mine"
  release preview-7 try1; make "$copy"
  release preview-7 try2; release test-build newer
  check "a preview's $what gets the preview's newest build" "$(update "$copy")" "${said}try2, preview-7$mine"
  rm -r "$work/releases/preview-7"
  check "when the preview is over, its $what goes back to the finished game" "$(update "$copy")" "${said}newer, test-build$mine"
  release test-build newest
  check "and stays there" "$(update "$copy")" "${said}newest, test-build$mine"
  rm -r "$work/releases/test-build"
  check "with nothing to download, a $what is left as it is" "$(update "$copy")" "${said}newest, test-build$mine"
}

kind=linux; checks "server (Linux)" "" ", mine"
if command -v pwsh > /dev/null; then
  mkdir "$work/bin"
  # robocopy FROM TO /E [/XF NAME] ...: copies everything (but NAME), and answers 1, "files were copied".
  cat > "$work/bin/robocopy" <<'EOF'
#!/usr/bin/env bash
keep=; [ "${4:-}" = /XF ] && keep="$(cat "$2/$5")"
cp -a "$1/." "$2/"
[ -z "$keep" ] || printf '%s\n' "$keep" > "$2/$5"
exit 1
EOF
  chmod +x "$work/bin/robocopy"; export PATH="$work/bin:$PATH"
  kind=game; checks "copy of the game" "started " ""
  # A new engine: the whole game comes down, from the copy's own release.
  release preview-7 try1; copy_game "$work/copy-game"; release preview-7 try2; release test-build new
  rm "$work/releases/preview-7/Pb.pck"; release_dir="$work/releases/preview-7"
  sed -i 's/^engine=1/engine=2/' "$release_dir/manifest.txt" "$work/make/Pb/manifest.txt"
  rm -rf "$work/make/Pb"; mkdir "$work/make/Pb"; cp "$release_dir/manifest.txt" "$root/tools/package/windows/update.ps1" "$work/copy-game/Pb.exe" "$work/make/Pb/"
  echo try2 > "$work/make/Pb/Pb.pck"; (cd "$work/make" && zip -qr "$release_dir/Pb-windows.zip" Pb)
  check "a new engine brings the whole preview" "$(update "$work/copy-game")" "started try2, preview-7"
  kind=powershell; checks "server (Windows)" "" ", mine"
else
  echo "(No PowerShell here: update.ps1 and update-server.ps1 weren't run.)"
fi

exit "$failed"
