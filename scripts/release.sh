#!/bin/bash
# Yangi versiyani hamma foydalanuvchiga chiqaradi: VERSION faylini oshiring, commit va push qiling, keyin shuni ishga tushiring.
# MIN=1.2.3 berilsa, undan eski versiyalar uchun yangilanish MAJBURIY bo'ladi (update.json orqali).
# Chiqib bo'lgan relizni keyin majburiy qilish: update.json ni yangi "minimum" bilan `gh release upload vX update.json --clobber`.
set -euo pipefail
cd "$(dirname "$0")/.."
V=$(cat VERSION)
security find-identity -p codesigning | grep -q "PadDeck Local Signing" || { echo "Imzo sertifikati yo'q: boshqa imzo bilan chiqsa, hech kimda yangilanmaydi"; exit 1; }
[ -z "$(git status --porcelain)" ] || { echo "Avval o'zgarishlarni commit qiling"; exit 1; }
git fetch -q origin main && [ "$(git rev-parse HEAD)" = "$(git rev-parse origin/main)" ] || { echo "Avval push qiling"; exit 1; }
if [ -n "${MIN:-}" ]; then
  [[ "$MIN" =~ ^[0-9]+(\.[0-9]+)*$ ]] && [ "$(printf '%s\n%s\n' "$MIN" "$V" | sort -V | tail -1)" = "$V" ] || { echo "MIN noto'g'ri yoki $V dan katta"; exit 1; }
fi
./scripts/build.sh
codesign -d -r- dist/PadDeck.app 2>&1 | grep -q "certificate leaf" || { echo "Imzo noto'g'ri"; exit 1; }
rm -f dist/PadDeck.zip; ditto -c -k --keepParent dist/PadDeck.app dist/PadDeck.zip
echo "{\"version\":\"$V\"${MIN:+,\"minimum\":\"$MIN\"}}" > dist/update.json; plutil -convert json -o /dev/null dist/update.json
gh release create "v$V" dist/PadDeck.zip dist/update.json --repo PadDeck/PadDeck --target "$(git rev-parse HEAD)" --title "PadDeck $V" --notes "${1:-PadDeck $V}"
