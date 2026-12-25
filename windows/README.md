<p align="center"><img src="src/PadDeck/Assets/logo.png" width="112" alt=""></p>
<h1 align="center">PadDeck for Windows</h1>
<p align="center">Hold one key and the touchpad becomes a control panel. Let go and it is a normal touchpad again.</p>

![Seven designs](docs/designs.png)

## What it does

Hold **right Ctrl** (or another key you choose) and:

| Where | What |
|---|---|
| Right edge | Volume |
| Left edge | Screen brightness |
| Top strip | Five buttons: apps, websites, screenshot, desktop, play/pause, mute… |
| Bottom edge | Skip within a video, or between tracks |
| Middle | Draw a shape to run an action: circle, square, triangle, V, Z… |

Seven designs, eight colour themes, 15 languages. The touch areas move with the design.

## Install

1. Run [PadDeck-Setup.exe](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup.exe) ([PadDeck-Setup-arm64.exe](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup-arm64.exe) for ARM laptops). No administrator rights needed.
2. The app is not signed, so Windows SmartScreen may show “Windows protected your PC”: choose **More info → Run anyway**.
3. Choose your language and hold right Ctrl.

Needs Windows 10 (2004) or later and a **Windows precision touchpad**: *Settings → Bluetooth & devices → Touchpad* says “Your PC has a precision touchpad”.

## Good to know

- It does not work on top of programs run as administrator; Windows does not allow it.
- Windows' own three- and four-finger gestures stay active while the panel is open. PadDeck needs one finger.
- Screen brightness works on the built-in display, and on external monitors that support DDC/CI.
- It connects to the internet only to check GitHub for a new version and download it. Nothing you type is saved or sent.

## Updates

PadDeck checks for a new version by itself and installs it while your PC is idle. You can turn this off in **Settings → General**; to check now, click the logo at the top of the settings. Occasionally a version is **required**, for example to fix a serious bug: it installs right away, even with automatic updates off. A copy built from source stops until you replace it with the official version, which takes one click.

Every update is signed. The app checks the signature and refuses anything else.

## Support

PadDeck is free. If you’d like to help it grow, you can [support it](https://taps.so/ibrokhim_ai) with any amount. The app asks at most once every 30 days.

## Build

.NET 10 SDK; the core and the designs also build and run on macOS and Linux.

```
dotnet run --project src/Check -c Release                 # tests
dotnet run --project src/Check -c Release -- --shots out  # pictures of the designs
dotnet publish src/PadDeck -c Release -r win-x64 -o out/x64
out\x64\PadDeck.exe --selftest out\selftest               # Windows: hooks, keys, panel, windows
```
