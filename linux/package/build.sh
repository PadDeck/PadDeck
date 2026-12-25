#!/bin/bash
# Builds the .deb on Debian or Ubuntu.  build.sh <amd64|arm64> <published app folder> <output folder>
# Needs gcc for that architecture and libsystemd-dev.
set -euo pipefail
arch=$1; app=$(realpath "$2"); mkdir -p "$3"; out=$(realpath "$3"); here=$(cd "$(dirname "$0")/.." && pwd)
v=$(tr -d '[:space:]' < "$here/VERSION"); d=$(mktemp -d); trap 'rm -rf "$d"' EXIT
case $arch in amd64) t=x86_64-linux-gnu;; arm64) t=aarch64-linux-gnu;; *) echo "unknown architecture $arch"; exit 1;; esac
cc=$t-gcc; command -v "$cc" >/dev/null || cc=gcc
chmod 755 "$d"; install -d "$d"/{DEBIAN,opt/paddeck,usr/bin,usr/lib/paddeck,usr/lib/systemd/system,usr/lib/modules-load.d,usr/share/{applications,libinput,doc/paddeck,icons/hicolor/256x256/apps}}
cp -r "$app"/. "$d/opt/paddeck/"; find "$d/opt/paddeck" -type d -exec chmod 755 {} +; find "$d/opt/paddeck" -type f -exec chmod 644 {} +; chmod 755 "$d/opt/paddeck/paddeck"
"$cc" -std=gnu17 -O2 -s -Wall -Wextra -Werror -fPIE -pie -fstack-protector-strong -D_FORTIFY_SOURCE=2 -pthread -Wl,-z,relro,-z,now -o "$d/usr/lib/paddeck/paddeckd" "$here/helper/paddeckd.c" ${LINK:-} -lsystemd
file "$d/usr/lib/paddeck/paddeckd" "$d/opt/paddeck/paddeck" | grep -c "$([ "$arch" = amd64 ] && echo x86-64 || echo aarch64)" | grep -qx 2 || { echo "the programs are not for $arch"; exit 1; }
ln -s /opt/paddeck/paddeck "$d/usr/bin/paddeck"; echo uinput > "$d/usr/lib/modules-load.d/paddeck.conf"
install -m 644 "$here/package/paddeck.service" "$d/usr/lib/systemd/system/"; install -m 644 "$here/package/paddeck.desktop" "$d/usr/share/applications/"
install -m 644 "$here/package/60-paddeck.quirks" "$d/usr/share/libinput/"; install -m 644 "$here/package/icon.png" "$d/usr/share/icons/hicolor/256x256/apps/paddeck.png"
printf 'PadDeck\nhttps://github.com/PadDeck/PadDeck\n' > "$d/usr/share/doc/paddeck/copyright"
for s in postinst prerm postrm; do install -m 755 "$here/package/$s" "$d/DEBIAN/"; done
cat > "$d/DEBIAN/control" <<C
Package: paddeck
Version: $v
Architecture: $arch
Maintainer: PadDeck <noreply@github.com>
Installed-Size: $(du -sk "$d" | cut -f1)
Depends: libc6 (>= 2.35), libsystemd0, libx11-6, libxext6, libxrandr2, libice6, libsm6, libxi6, libxcursor1, libstdc++6, libgcc-s1, libfontconfig1, pulseaudio-utils, libglib2.0-bin, xdg-utils, util-linux, procps
Section: utils
Priority: optional
Homepage: https://github.com/PadDeck/PadDeck
Description: Touchpad control panel
 Hold a key and the touchpad becomes a control panel: volume, brightness, video,
 buttons and shapes. Let go and it is a normal touchpad again.
C
dpkg-deb --root-owner-group -Zxz --build "$d" "$out/paddeck_${v}_$arch.deb"
