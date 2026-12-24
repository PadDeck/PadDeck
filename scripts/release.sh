#!/bin/bash
# Yangi versiyani hamma foydalanuvchiga chiqaradi: VERSION faylini oshiring, commit va push qiling, keyin shuni ishga tushiring.
set -euo pipefail
cd "$(dirname "$0")/.."
V=$(cat VERSION)
security find-identity -p codesigning | grep -q "PadDeck Local Signing" || { echo "Imzo sertifikati yo'q: boshqa imzo bilan chiqsa, hech kimda yangilanmaydi"; exit 1; }
[ -z "$(git status --porcelain)" ] || { echo "Avval o'zgarishlarni commit qiling"; exit 1; }
git fetch -q origin main && [ "$(git rev-parse HEAD)" = "$(git rev-parse origin/main)" ] || { echo "Avval push qiling"; exit 1; }
./scripts/build.sh
codesign -d -r- dist/PadDeck.app 2>&1 | grep -q "certificate leaf" || { echo "Imzo noto'g'ri"; exit 1; }
rm -f dist/PadDeck.zip; ditto -c -k --keepParent dist/PadDeck.app dist/PadDeck.zip
gh release create "v$V" dist/PadDeck.zip --repo ibrohim-musayev/PadDeck --target "$(git rev-parse HEAD)" --title "PadDeck $V" --notes "${1:-PadDeck $V}"
