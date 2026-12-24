#!/bin/bash
# Bir marta (optimallashtirib) yig'adi, keyin mustaqil guruhlarni bir vaqtda 6 tadan yurgizadi.
cd "$(dirname "$0")/.." || exit 1
python3 scripts/check-translations.py || exit 1
S=.build/check; mkdir -p $S
A=(-c release --scratch-path $S -Xswiftc -enable-testing)
swift build "${A[@]}" --product CoreCheck > $S/build.log 2>&1 || { grep "error:" $S/build.log | head -20; exit 1; }
B="$(swift build "${A[@]}" --show-bin-path)/CoreCheck"
G="ZoneTests EngineTests ShapeTests circle triangle square check caret zed left right up down"
rm -f $S/*.log
printf '%s\n' $G | xargs -P 6 -I{} sh -c '"$0" {} > '$S'/{}.log 2>&1' "$B"; rc=$?
for g in $G; do cat $S/$g.log; done
[ $rc = 0 ] && echo "HAMMASI O'TDI" || echo "XATO BOR"
exit $rc
