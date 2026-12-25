# PadDeck for Linux (beta)

**Install** on Ubuntu 22.04 or newer: download [paddeck_amd64.deb](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_amd64.deb) (Intel and AMD) or [paddeck_arm64.deb](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_arm64.deb) (ARM), then

```bash
sudo apt install ./paddeck_amd64.deb
```

To update, install the newer file the same way. To remove it: `sudo apt remove paddeck`.

<img src="../docs/ubuntu.jpg" width="640" alt="PadDeck on Ubuntu: settings and panel">

Hold **left Ctrl** and the touchpad becomes a control panel. The finger engine and the seven designs are the same as on Windows.

- `helper/paddeckd.c`: a small system service, the only part that runs as root. It reads the keyboards and the touchpad and tells the app two things: that the key is held, and where the fingers are. What you type never leaves it.
- `src/`: the app (C#, Avalonia). It draws the panel, changes the volume and shows the settings.
- `package/`: the .deb. It is made for Ubuntu 22.04 or newer with the standard GNOME desktop.

Keyboards made by other programs (keyd, input-remapper) are left alone, so PadDeck works together with them.

**Tested so far** by [GitHub on every change](../.github/workflows/linux.yml), on real Ubuntu 22.04 and 24.04 but with a simulated keyboard and touchpad. If something is wrong on your laptop, open an issue with the text of **Settings → General → Copy details**.

If the keyboard ever stops responding, press **Backspace + Esc + Enter** together: the service lets go of it.

## For developers

```bash
dotnet publish src -c Release -r linux-x64 -o out/app
package/build.sh amd64 out/app out
sudo python3 tests/service.py helper/paddeckd     # needs python3-evdev and /dev/uinput
```
