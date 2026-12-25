<div align="center">

<img src="docs/icon.png" width="120" alt="PadDeck belgisi">

# PadDeck

**Noutbuk touchpadini boshqaruv paneliga aylantiring: Mac, Windows va Ubuntu**

Bitta tugmani bosib turing: ovoz, yorqinlik, video va ilovalar barmog‘ingiz ostida.<br>Qo‘yib yuborsangiz, yana oddiy trackpad.

[![Yuklab olish](https://img.shields.io/badge/⬇_Yuklab_olish-PadDeck_for_Mac-2F6BFF?style=for-the-badge)](https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip)
[![Windows uchun yuklab olish](https://img.shields.io/badge/⬇_Yuklab_olish-PadDeck_for_Windows-0078D4?style=for-the-badge)](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup.exe)
[![Ubuntu uchun yuklab olish](https://img.shields.io/badge/⬇_Yuklab_olish-PadDeck_for_Ubuntu_(beta)-E95420?style=for-the-badge)](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_amd64.deb)

[![Versiya](https://img.shields.io/github/v/release/PadDeck/PadDeck?label=versiya&color=5EE2CE)](https://github.com/PadDeck/PadDeck/releases/latest)
![macOS 26+](https://img.shields.io/badge/macOS-26%2B-black)
![Apple Silicon](https://img.shields.io/badge/Apple-Silicon-black)
![Bepul](https://img.shields.io/badge/narxi-bepul-62E278)

[English](README.md) · **O‘zbekcha** · [Русский](README.ru.md)

<img src="docs/paddeck.jpg" width="640" alt="PadDeck paneli: ovoz, yorqinlik, tugmalar, video">

</div>

## Nima qila oladi

| Trackpadning joyi | Vazifasi |
|---|---|
| 🔊 **O‘ng chet** | Ovozni balandlatish va pasaytirish |
| ☀️ **Chap chet** | Ekran yorqinligi |
| ⏩ **Past chet** | Videoni oldinga yoki orqaga o‘tkazish |
| 🎛 **Tepa chiziq** | O‘zingiz tanlagan 5 ta tugma: ilova, sayt, skrinshot, pauza… |
| ✍️ **O‘rtasi** | Shakl chizish: masalan, aylana barcha oynalarni ko‘rsatadi |

<div align="center"><img src="docs/zonalar.jpg" width="640" alt="Tugma tanlash va shakl chizish"></div>

Bosib turiladigan tugmani o‘zingiz tanlaysiz: chap yoki o‘ng ⌘, ⌥, yoki chap ⌃.

## 12 dizayn, 8 rang, 15 til

Panel ko‘rinishini **Sozlamalar → Dizayn** bo‘limida tanlaysiz.

<div align="center"><img src="docs/dizaynlar.jpg" width="720" alt="12 xil panel dizayni"></div>

Til birinchi ochilishda so‘raladi: O‘zbekcha, Русский, English, Türkçe, Қазақша, Español, Deutsch, Français, Português, Italiano, 简体中文, 日本語, 한국어, العربية, हिन्दी.

## O‘rnatish

1. **[PadDeck.zip](https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip)** faylini yuklab oling va ustiga ikki marta bosib oching.
2. **PadDeck**’ni **Applications** (Ilovalar) papkasiga suring va oching.
3. macOS ilovani ochmaydi va ogohlantiradi. **Tizim sozlamalari → Maxfiylik va xavfsizlik** bo‘limini oching, pastga tushib, PadDeck yonidagi **Baribir ochish** (Open Anyway) tugmasini bosing.
4. **Tizim sozlamalari → Maxfiylik va xavfsizlik → Universal kirish** (Accessibility) ro‘yxatida **PadDeck**’ni yoqing.
5. O‘ng ⌘ ni bosib turing. Tayyor!

> **Nega ogohlantirish chiqadi?** Ilova Apple’ning pullik tekshiruvidan (notarizatsiya) o‘tmagan. Kodi shu yerda ochiq: xohlasangiz o‘qing yoki o‘zingiz yig‘ing.

### AI yordamida o‘rnatish

Shu repo havolasini kompyuteringizda buyruq bajara oladigan AI’ga (masalan, Claude Code yoki Codex) tashlang va PadDeck’ni o‘rnatib berishini so‘rang. Oddiy chat faqat qadamlarni tushuntirib beradi.

**AI uchun:** koddan yig‘mang, quyidagi imzolangan tayyor versiyani o‘rnating, shunda yangilanishlar ishlaydi. Apple Silicon va macOS 26 yoki yangirog‘i kerak. PadDeck ishlab turgan bo‘lsa, avval uni yoping.

```bash
curl -fL -o /tmp/PadDeck.zip https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip
ditto -x -k /tmp/PadDeck.zip /Applications
open /Applications/PadDeck.app
```

Keyin foydalanuvchidan **Tizim sozlamalari → Maxfiylik va xavfsizlik → Universal kirish** bo‘limida **PadDeck**’ni yoqishini so‘rang. Buni faqat uning o‘zi qila oladi.

## Yangilanish

PadDeck yangi versiyani o‘zi tekshiradi va Mac bo‘sh turganda o‘rnatadi. Hozir tekshirish uchun sozlamalarning chap pastidagi PadDeck logosini bosing. Buni **Sozlamalar → Umumiy** bo‘limida o‘chirsa bo‘ladi.

Ba’zan versiya **majburiy** bo‘ladi, masalan, jiddiy xato tuzatilganda. U avtomatik yangilash o‘chiq bo‘lsa ham darhol o‘rnatiladi. Koddan yig‘ilgan nusxa esa rasmiy versiyaga almashtirilmaguncha to‘xtab turadi, buning uchun bitta tugmani bosish kifoya.

## Windows

⌘ o‘rniga **chap Ctrl** bosib turiladi. Qolgani bir xil, Windows uchun alohida 7 ta dizayn bor.

1. **[PadDeck-Setup.exe](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup.exe)** ni yuklab oling va oching ([ARM noutbuklar uchun](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-Setup-arm64.exe)). Administrator huquqi kerak emas.
2. “Windows protected your PC” oynasi chiqsa, **More info → Run anyway** ni bosing. Ilova pullik sertifikat bilan imzolanmagan.
3. Tilni tanlang va chap Ctrl ni bosib turing.

O‘rnatishni xohlamasangiz, [o‘rnatilmaydigan variant](https://github.com/PadDeck/PadDeck/releases/download/windows/PadDeck-portable-x64.zip) ham bor: papkadan to‘g‘ridan-to‘g‘ri ochiladi.

Windows 10 (2004) yoki yangirog‘i va precision touchpad kerak. Yangilanishlar Mac’dagidek o‘zi keladi. Batafsil: [windows/README.md](windows/README.md).

## Ubuntu (beta)

<img src="docs/ubuntu.jpg" width="640" alt="PadDeck Ubuntu’da: sozlamalar va panel">

Windows’dagidek **chap Ctrl** bosib turiladi. Oddiy GNOME ish stoli bor Ubuntu 22.04 yoki yangirog‘i uchun.

1. **[paddeck_amd64.deb](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_amd64.deb)** ni (Intel va AMD) yoki [paddeck_arm64.deb](https://github.com/PadDeck/PadDeck/releases/download/linux/paddeck_arm64.deb) ni (ARM) yuklab oling.
2. Fayl turgan papkada `sudo apt install ./paddeck_amd64.deb` buyrug‘ini bering.
3. Ilovalar ro‘yxatidan PadDeck’ni oching, tilni tanlang va chap Ctrl ni bosib turing.

Bu birinchi versiya. U Ubuntu 22.04 va 24.04 da sun’iy touchpad bilan avtomatik sinovdan o‘tadi, lekin hali ko‘p noutbukda sinalmagan: ishlamagan joyini [yozib yuboring](https://github.com/PadDeck/PadDeck/issues). Klaviatura javob bermay qolsa, **Backspace + Esc + Enter** ni birga bosing. Yangilanishlar hali o‘zi kelmaydi. O‘chirish: `sudo apt remove paddeck`. Batafsil: [linux/README.md](linux/README.md).

## Qo‘llab-quvvatlash

PadDeck bepul. Rivojlanishiga yordam bermoqchi bo‘lsangiz, [istalgan summada qo‘llab-quvvatlang](https://taps.so/ibrokhim_ai).

## Maxfiylik

Universal kirish ruxsati tanlangan tugma bosilganini bilish va kursorni to‘xtatib turish uchun kerak. PadDeck yozganlaringizni saqlamaydi va hech qayerga yubormaydi. Internetga faqat GitHub’dan yangi versiyani tekshirish va yuklash uchun chiqadi.

---

<details>
<summary><b>Dasturchilar uchun / For developers</b></summary>

```bash
git clone https://github.com/PadDeck/PadDeck.git && cd PadDeck
./scripts/build.sh      # dist/PadDeck.app (Xcode Command Line Tools yetadi)
./scripts/test.sh       # mantiq sinovlari
dist/PadDeck.app/Contents/MacOS/PadDeck --selftest          # ovoz, yorqinlik, panel (qiymatlar qaytariladi)
dist/PadDeck.app/Contents/MacOS/PadDeck --selftest --e2e    # haqiqiy tizim hodisalari bilan
```

O‘zingiz yig‘gan nusxaning imzosi boshqa, shuning uchun u o‘zi yangilanmaydi: `git pull` qilib qayta yig‘ing yoki sozlamalarning chap pastidagi PadDeck logosini, keyin **Yangilash**’ni bosib rasmiy versiyaga o‘ting.

Trackpad, yorqinlik va Mission Control uchun Apple’ning ochiq bo‘lmagan API’lari ishlatilgan: katta macOS yangilanishidan keyin tuzatish kerak bo‘lishi mumkin.

</details>
