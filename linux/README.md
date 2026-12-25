# PadDeck for Linux (test version)

Hold **left Ctrl** and the touchpad becomes a control panel. The finger engine and the seven designs are the same as on Windows.

- `helper/paddeckd.c`: a small system service, the only part that runs as root. It reads the keyboards and the touchpad and tells the app two things: that the key is held, and where the fingers are. What you type never leaves it.
- `src/`: the app (C#, Avalonia). It draws the panel, changes the volume and shows the settings.
- `package/`: the .deb. It is made for Ubuntu 22.04 or newer with the standard GNOME desktop.

If the keyboard ever stops responding, press **Backspace + Esc + Enter** together: the service lets go of it.

```bash
dotnet publish src -c Release -r linux-x64 -o out/app
package/build.sh amd64 out/app out
sudo python3 tests/service.py helper/paddeckd     # needs python3-evdev and /dev/uinput
```
