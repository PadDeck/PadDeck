#!/bin/bash
# Publishes the Windows version from a finished CI run of this repo's main branch. Run on the maintainer's Mac: the signing key never leaves it.
#   windows/publish.sh "what is new"            ordinary update
#   MIN=1.2.0 windows/publish.sh "what is new"  anything older than 1.2.0 must update
#   MIN=1.2.0 LIST_ONLY=1 windows/publish.sh    make the version that is already out required
set -euo pipefail
cd "$(dirname "$0")"
REPO=PadDeck/PadDeck; TAG=windows; KEY="${PADDECK_WINDOWS_KEY:-$HOME/.paddeck/windows-update.pem}"
V=$(cat VERSION); MIN="${MIN:-}"
[ -f "$KEY" ] || { echo "No signing key: without it no installed copy accepts the update"; exit 1; }
if [ -n "$MIN" ]; then [[ "$MIN" =~ ^[0-9]+(\.[0-9]+)*$ ]] && [ "$(printf '%s\n%s\n' "$MIN" "$V" | sort -V | tail -1)" = "$V" ] || { echo "MIN is wrong or higher than $V"; exit 1; }; fi
PUB=$(openssl ec -in "$KEY" -pubout -outform DER 2>/dev/null | base64 | tr -d '\n')
grep -qF "$PUB" src/PadCore/Release.cs || { echo "This key is not the one built into the app"; exit 1; }
W=$(mktemp -d); trap 'rm -rf "$W"' EXIT

if [ -z "${LIST_ONLY:-}" ]; then
  git fetch -q origin main
  [ -z "$(git status --porcelain .)" ] && [ "$(git rev-parse HEAD)" = "$(git rev-parse origin/main)" ] || { echo "Commit and push first"; exit 1; }
  RUN=$(gh run list --repo $REPO --workflow windows.yml --branch main --status success --limit 20 --json databaseId,headSha -q ".[]|[.databaseId,.headSha]|@tsv" | while read -r id sha; do git merge-base --is-ancestor "$sha" HEAD && git diff --quiet "$sha" HEAD -- . ':!publish.sh' ':!README.md' && { echo "$id"; break; }; done || true)
  [ -n "$RUN" ] || { echo "No successful CI run for this code"; exit 1; }
  # GitHub moves the big files into the release itself: they are hundreds of megabytes.
  last() { gh run list --repo $REPO --workflow windows-release.yml --limit 1 --json databaseId -q '.[0].databaseId // 0'; }
  OLD=$(last); gh workflow run windows-release.yml --repo $REPO --ref main -f run="$RUN" >/dev/null; JOB=$OLD
  for _ in $(seq 30); do sleep 3; JOB=$(last || echo "$OLD"); [ "$JOB" = "$OLD" ] || break; done
  [ "$JOB" != "$OLD" ] || { echo "The release job did not start"; exit 1; }
  for _ in $(seq 120); do R=$(gh run view "$JOB" --repo $REPO --json status,conclusion -q '.status+" "+.conclusion' || true); [[ "$R" == completed* ]] && break; sleep 8; done
  [ "$R" = "completed success" ] || { echo "The release job failed: gh run view $JOB --repo $REPO --log-failed"; exit 1; }
fi
# The checksums GitHub keeps for the files that are really in the release.
sha() { gh release view $TAG --repo $REPO --json assets -q ".assets[]|select(.name==\"PadDeck-$V-$1.exe\").digest" | sed 's/^sha256://'; }
X=$(sha x64); A=$(sha arm64)
[[ "$X" =~ ^[0-9a-f]{64}$ && "$A" =~ ^[0-9a-f]{64}$ ]] || { echo "PadDeck-$V is not in the release"; exit 1; }
printf '{"version":"%s"%s,"files":{"x64":{"name":"PadDeck-%s-x64.exe","sha256":"%s"},"arm64":{"name":"PadDeck-%s-arm64.exe","sha256":"%s"}}}' "$V" "${MIN:+,\"minimum\":\"$MIN\"}" "$V" "$X" "$V" "$A" > "$W/list"
openssl dgst -sha256 -sign "$KEY" -out "$W/sig" "$W/list"
printf '{"data":"%s","sig":"%s"}\n' "$(base64 < "$W/list" | tr -d '\n')" "$(base64 < "$W/sig" | tr -d '\n')" > "$W/update.json"
# The files are already there, so the list never names a missing one. A new release stays a draft until the list is in it.
gh release upload $TAG --repo $REPO --clobber "$W/update.json"
if [ -z "${LIST_ONLY:-}" ]; then gh release edit $TAG --repo $REPO --draft=false --latest=false --title "PadDeck for Windows $V" --notes "${1:-PadDeck $V for Windows}"; fi
echo "Published $V${MIN:+, required for anything older than $MIN}"
