#!/usr/bin/env bash
# Takes down pull requests' preview builds (tools/ci/publish-test-build.sh), the release and its tag.
#   tools/ci/remove-previews.sh <number>     that pull request's (CI runs this when one closes)
#   tools/ci/remove-previews.sh              every preview whose pull request isn't open any more, for any that was missed
#                                            (CI runs this as main publishes)
# (GH_TOKEN and GITHUB_REPOSITORY set, as CI has them.) Never touches any other release.
set -euo pipefail
repo="${GITHUB_REPOSITORY:?}"

remove() {
  if gh release view "$1" --repo "$repo" >/dev/null 2>&1; then
    gh release delete "$1" --repo "$repo" --cleanup-tag -y < /dev/null
    echo "Took down $1"
  else
    echo "There's no $1"
  fi
}

if [ -n "${1:-}" ]; then
  [[ "$1" =~ ^[0-9]+$ ]] || { echo "::error::'$1' isn't a pull request's number"; exit 1; }
  remove "preview-$1"
  exit 0
fi

gh release list --repo "$repo" --limit 100 --json tagName -q '.[].tagName' | { grep -E '^preview-[0-9]+$' || true; } | while read -r tag; do
  state="$(gh pr view "${tag#preview-}" --repo "$repo" --json state -q .state < /dev/null)"
  if [ "$state" = OPEN ]; then
    echo "$tag stays: its pull request is open"
  else
    remove "$tag"
  fi
done
