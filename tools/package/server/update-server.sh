#!/usr/bin/env bash
# Brings this Pb dedicated server up to date (run-server.sh runs it before each start) with the release it belongs to
# (channel.txt): "test-build", the newest finished build, or "preview-<number>", a try-out of something not finished
# yet, which goes back to the finished game once the preview is over (its release is gone). When the release's version
# differs from this one's (version.txt), it downloads Pb-server-linux.tar.gz and puts its files in place of these,
# keeping your server.jsonc. Players' copies update with Play.bat, and a server only lets in copies of its own version,
# so restart the server after a new build (docs/hosting.md).
set -euo pipefail
# (PB_RELEASES_URL points it at a stand-in, for tools/ci/update-channel-test.sh.)
releases="${PB_RELEASES_URL:-https://github.com/Tim-D-W101/Pb/releases/download}"
finished=test-build
here="$(cd "$(dirname "$0")" && pwd)"
have="$(head -n1 "$here/version.txt" 2>/dev/null || echo none)"
channel="$(head -n1 "$here/channel.txt" 2>/dev/null | tr -d '\r' || true)"
[[ "$channel" =~ ^preview-[0-9]+$ ]] || channel=$finished
manifest="$(mktemp)"
trap 'rm -f "$manifest"' EXIT

# A release's manifest into $manifest. Fails with 44 if there's no such release any more (GitHub answers 404), and with 1
# at any other trouble. A release being replaced is without its manifest for a second or two, so it's looked for twice.
fetch() {
  local code
  for again in 1 0; do
    code="$(curl -sSL --max-time 20 -o "$manifest" -w '%{http_code}' "$releases/$1/manifest.txt")" || return 1
    [ "$code" = 200 ] && return 0
    [ "$code" = 404 ] || return 1
    [ "$again" = 0 ] || sleep 5
  done
  return 44
}

if fetch "$channel"; then :; elif [ $? = 44 ] && [ "$channel" != "$finished" ]; then
  echo "This preview is over: going back to the finished game."
  channel=$finished
  fetch "$channel" || { echo "The newest build couldn't be looked up." >&2; exit 1; }
  echo "$finished" > "$here/channel.txt"
else
  echo "The newest build couldn't be looked up." >&2
  exit 1
fi

base="$releases/$channel"
newest="$(sed -n 's/^version=//p' "$manifest" | tr -d '\r')"
if [ -z "$newest" ]; then
  echo "The release names no version." >&2
  exit 1
fi

if [ "$newest" = "$have" ]; then
  echo "This Pb server ($have) is the newest."
  exit 0
fi

echo "Updating the Pb server from $have to $newest..."
staging="$(mktemp -d "$here/.update.XXXXXX")"
trap 'rm -rf "$staging" "$manifest"' EXIT
curl -fsSL --max-time 900 "$base/Pb-server-linux.tar.gz" | tar -xz -C "$staging" --strip-components=1
[ -x "$staging/Pb.x86_64" ] || { echo "The download has no server in it." >&2; exit 1; }
# Each file and folder moves in whole (a rename on the same disk), so nothing is ever half written, this script included.
for item in "$staging"/*; do
  name="$(basename "$item")"
  if [ "$name" = server.jsonc ] && [ -e "$here/server.jsonc" ]; then
    continue
  fi
  rm -rf "$here/.old-$name"
  if [ -e "$here/$name" ]; then
    mv "$here/$name" "$here/.old-$name"
  fi
  mv "$item" "$here/$name"
  rm -rf "$here/.old-$name"
done
echo "Updated to $(head -n1 "$here/version.txt")."
