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

if [ -n "${LIST_ONLY:-}" ]; then
  gh release download $TAG --repo $REPO --dir "$W" --pattern "PadDeck-$V-*.exe"
else
  git fetch -q origin main
  [ -z "$(git status --porcelain .)" ] && [ "$(git rev-parse HEAD)" = "$(git rev-parse origin/main)" ] || { echo "Commit and push first"; exit 1; }
  RUN=$(gh run list --repo $REPO --workflow windows.yml --branch main --status success --limit 20 --json databaseId,headSha -q ".[]|[.databaseId,.headSha]|@tsv" | while read -r id sha; do git merge-base --is-ancestor "$sha" HEAD && git diff --quiet "$sha" HEAD -- . ':!publish.sh' ':!README.md' && { echo "$id"; break; }; done || true)
  [ -n "$RUN" ] || { echo "No successful CI run for this code"; exit 1; }
  gh run download "$RUN" --repo $REPO --name PadDeck --dir "$W"
fi
sha() { shasum -a 256 "$W/PadDeck-$V-$1.exe" | cut -d' ' -f1; }
printf '{"version":"%s"%s,"files":{"x64":{"name":"PadDeck-%s-x64.exe","sha256":"%s"},"arm64":{"name":"PadDeck-%s-arm64.exe","sha256":"%s"}}}' "$V" "${MIN:+,\"minimum\":\"$MIN\"}" "$V" "$(sha x64)" "$V" "$(sha arm64)" > "$W/list"
openssl dgst -sha256 -sign "$KEY" -out "$W/sig" "$W/list"
printf '{"data":"%s","sig":"%s"}\n' "$(base64 < "$W/list" | tr -d '\n')" "$(base64 < "$W/sig" | tr -d '\n')" > "$W/update.json"
if [ -z "${LIST_ONLY:-}" ]; then
  NOTES="${1:-PadDeck $V for Windows}"
  gh release view $TAG --repo $REPO >/dev/null 2>&1 || gh release create $TAG --repo $REPO --latest=false --target "$(git rev-parse HEAD)" --title "PadDeck for Windows $V" --notes "$NOTES"
  gh release upload $TAG --repo $REPO --clobber "$W"/PadDeck-"$V"-x64.exe "$W"/PadDeck-"$V"-arm64.exe "$W"/PadDeck-Setup.exe "$W"/PadDeck-Setup-arm64.exe "$W"/PadDeck-portable-x64.zip
  gh release edit $TAG --repo $REPO --latest=false --title "PadDeck for Windows $V" --notes "$NOTES"
fi
# Last, so the list never names a file that is not there yet.
gh release upload $TAG --repo $REPO --clobber "$W/update.json"
echo "Published $V${MIN:+, required for anything older than $MIN}"
