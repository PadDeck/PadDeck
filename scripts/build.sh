#!/bin/bash
# dist/PadDeck.app ni yig'adi va imzolaydi.
set -euo pipefail
cd "$(dirname "$0")/.."
swift build -c release --product PadDeck
BIN="$(swift build -c release --show-bin-path)/PadDeck"
A=dist/PadDeck.app
rm -rf "$A"; mkdir -p "$A/Contents/MacOS" "$A/Contents/Resources"
cp "$BIN" "$A/Contents/MacOS/PadDeck"
if [ ! -f .build/AppIcon.icns ] || [ scripts/icon.swift -nt .build/AppIcon.icns ]; then
  mkdir -p .build/AppIcon.iconset; swift scripts/icon.swift .build/AppIcon.iconset
  iconutil -c icns .build/AppIcon.iconset -o .build/AppIcon.icns
fi
cp .build/AppIcon.icns "$A/Contents/Resources/"
cat > "$A/Contents/Info.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>uz.paddeck.app</string>
<key>CFBundleName</key><string>PadDeck</string>
<key>CFBundleDisplayName</key><string>PadDeck</string>
<key>CFBundleExecutable</key><string>PadDeck</string>
<key>CFBundleIconFile</key><string>AppIcon</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>0</string>
<key>CFBundleVersion</key><string>1</string>
<key>CFBundleDevelopmentRegion</key><string>uz</string>
<key>LSMinimumSystemVersion</key><string>26.0</string>
<key>LSUIElement</key><true/>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
P
V="${VERSION:-$(cat VERSION)}"
plutil -replace CFBundleShortVersionString -string "$V" "$A/Contents/Info.plist"
plutil -replace CFBundleVersion -string "$V" "$A/Contents/Info.plist"
# Donat sahifasi. DONATE_URL= (bo'sh) berilsa, ilovada donat ko'rinmaydi.
DONATE_URL="${DONATE_URL-https://taps.so/ibrokhim_ai}"
[ -z "$DONATE_URL" ] || plutil -insert PadDeckDonateURL -string "$DONATE_URL" "$A/Contents/Info.plist"
plutil -lint -s "$A/Contents/Info.plist"
# Mahalliy sertifikat bo'lsa u bilan imzolanadi: shunda yangilanganda Universal kirish ruxsati saqlanadi.
ID="PadDeck Local Signing"
security find-identity -p codesigning | grep -q "$ID" || ID="-"
codesign --force --options runtime -s "$ID" "$A"
codesign --verify --strict "$A" && echo "Tayyor: $PWD/$A"
