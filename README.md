<div align="center">

<img src="docs/icon.png" width="120" alt="PadDeck icon">

# PadDeck

**Turn your laptop’s touchpad into a control panel, on Mac, Windows and Ubuntu**

Hold one key: volume, brightness, video and your apps are under your finger.<br>Let go, and it’s a normal trackpad again.

[![Download](https://img.shields.io/badge/⬇_Download-PadDeck_for_Mac-2F6BFF?style=for-the-badge)](https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip)
[![Download for Windows](https://img.shields.io/badge/⬇_Download-PadDeck_for_Windows-0078D4?style=for-the-badge)](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup.exe)
[![Download for Ubuntu](https://img.shields.io/badge/⬇_Download-PadDeck_for_Ubuntu_(beta)-E95420?style=for-the-badge)](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_amd64.deb)

[![Version](https://img.shields.io/github/v/release/PadDeck/PadDeck?label=version&color=5EE2CE)](https://github.com/PadDeck/PadDeck/releases/latest)
![macOS 26+](https://img.shields.io/badge/macOS-26%2B-black)
![Apple Silicon](https://img.shields.io/badge/Apple-Silicon-black)
![Free](https://img.shields.io/badge/price-free-62E278)

**English** · [O‘zbekcha](README.uz.md) · [Русский](README.ru.md)

<img src="docs/paddeck.jpg" width="640" alt="The PadDeck panel: volume, brightness, buttons and video">

</div>

## What it does

| Part of the trackpad | What it controls |
|---|---|
| 🔊 **Right edge** | Volume up and down |
| ☀️ **Left edge** | Screen brightness |
| ⏩ **Bottom edge** | Skip video forward or back |
| 🎛 **Top strip** | Five buttons of your choice: an app, a website, screenshot, play/pause… |
| ✍️ **Middle** | Draw a shape to run an action: a circle, for example, opens Mission Control |

<div align="center"><img src="docs/zonalar.jpg" width="640" alt="Choosing a button and drawing a shape"></div>

You choose which key to hold: left or right ⌘, left or right ⌥, or left ⌃. The table describes the default design; some designs place the controls differently.

## 12 designs, 8 colour themes, 15 languages

Pick the look of the panel in **Settings → Design**.

<div align="center"><img src="docs/dizaynlar.jpg" width="720" alt="The 12 panel designs"></div>

PadDeck asks for your language on first launch: English, O‘zbekcha, Русский, Türkçe, Қазақша, Español, Deutsch, Français, Português, Italiano, 简体中文, 日本語, 한국어, العربية, हिन्दी.

## Install

1. Download **[PadDeck.zip](https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip)** and double-click it to unzip.
2. Move **PadDeck** to your **Applications** folder and open it.
3. macOS will block it and show a warning. Open **System Settings → Privacy & Security**, scroll down and click **Open Anyway** next to PadDeck.
4. In **System Settings → Privacy & Security → Accessibility**, turn **PadDeck** on.
5. Hold right ⌘. You’re ready!

> **Why the warning?** The app hasn’t gone through Apple’s paid notarization. The source code is right here: read it, or build the app yourself.

### Install with an AI agent

Give this repository’s link to an agent that can run commands on your Mac, such as Claude Code or Codex, and ask it to install PadDeck. A regular chat can only explain the steps.

**For the agent:** install the signed release below rather than building from source, so that updates keep working. PadDeck needs an Apple Silicon Mac with macOS 26 or later. If PadDeck is already running, quit it first.

```bash
curl -fL -o /tmp/PadDeck.zip https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip
ditto -x -k /tmp/PadDeck.zip /Applications
open /Applications/PadDeck.app
```

Then ask the user to turn **PadDeck** on in **System Settings → Privacy & Security → Accessibility**. Only they can do that.

## Updates

PadDeck checks for a new version by itself and installs it while your Mac is idle. To check now, click the PadDeck logo at the bottom left of the settings. You can turn this off in **Settings → General**.

Occasionally a version is **required**, for example to fix a serious bug. It installs right away, even with automatic updates off. A copy built from source stops until you replace it with the official version, which takes one click.

## Windows

Hold **left Ctrl** instead of ⌘. It works the same way, with seven designs made for Windows.

1. Download **[PadDeck-Setup.exe](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup.exe)** and open it ([ARM laptops](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup-arm64.exe)). No administrator rights needed.
2. If Windows says “Windows protected your PC”, choose **More info → Run anyway**. The app isn’t signed with a paid certificate.
3. Choose your language and hold left Ctrl.

Prefer not to install? [The portable version](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-portable-x64.zip) runs straight from its folder.

You need Windows 10 (2004) or later and a precision touchpad. Updates arrive by themselves, as on the Mac. More in [windows/README.md](windows/README.md).

## Ubuntu (beta)

<img src="docs/ubuntu.jpg" width="640" alt="PadDeck on Ubuntu: settings and panel">

Hold **left Ctrl**, as on Windows. For Ubuntu 22.04 or newer with the standard GNOME desktop.

1. Download **[paddeck_amd64.deb](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_amd64.deb)** (Intel and AMD) or [paddeck_arm64.deb](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_arm64.deb) (ARM).
2. In the folder with the file, run `sudo apt install ./paddeck_amd64.deb`
3. Open PadDeck from the apps, choose your language and hold left Ctrl.

This is a first version. It passes automatic tests on Ubuntu 22.04 and 24.04 with a simulated touchpad, but hasn’t been tried on many laptops yet: please [report](https://github.com/PadDeck/PadDeck/issues) what doesn’t work. If the keyboard ever stops responding, press **Backspace + Esc + Enter** together. There are no automatic updates yet. To remove it: `sudo apt remove paddeck`. More in [linux/README.md](linux/README.md).

## Support

PadDeck is free. If you’d like to help it grow, [support it](https://taps.so/ibrokhim_ai) with any amount.

## Privacy

PadDeck needs Accessibility access to notice when you press the chosen key and to hold the pointer still. It doesn’t save what you type or send it anywhere. It connects to the internet only to check GitHub for a new version and download it.

---

<details>
<summary><b>For developers</b></summary>

```bash
git clone https://github.com/PadDeck/PadDeck.git && cd PadDeck
./scripts/build.sh      # builds dist/PadDeck.app (Xcode Command Line Tools are enough)
./scripts/test.sh       # logic tests
dist/PadDeck.app/Contents/MacOS/PadDeck --selftest          # volume, brightness, panel (values are restored)
dist/PadDeck.app/Contents/MacOS/PadDeck --selftest --e2e    # with real system events; keep your hands off the trackpad
```

A copy you build yourself has a different signature, so it doesn’t update by itself: run `git pull` and build again, or click PadDeck’s logo at the bottom left of the settings, then **Update**, to switch to the official version.

PadDeck uses private Apple APIs for the trackpad, brightness and Mission Control, so a major macOS update may require a fix.

</details>
