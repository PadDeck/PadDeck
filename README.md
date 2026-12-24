<div align="center">

<img src="docs/icon.png" width="120" alt="PadDeck belgisi">

# PadDeck

**MacBook trackpadini boshqaruv paneliga aylantiring**

Bitta tugmani bosib turing: ovoz, yorqinlik, video va ilovalar barmog‘ingiz ostida.<br>Qo‘yib yuborsangiz, yana oddiy trackpad.

[![Yuklab olish](https://img.shields.io/badge/⬇_Yuklab_olish-PadDeck_for_Mac-2F6BFF?style=for-the-badge)](https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip)

[![Versiya](https://img.shields.io/github/v/release/PadDeck/PadDeck?label=versiya&color=5EE2CE)](https://github.com/PadDeck/PadDeck/releases/latest)
![macOS 26+](https://img.shields.io/badge/macOS-26%2B-black)
![Apple Silicon](https://img.shields.io/badge/Apple-Silicon-black)
![Bepul](https://img.shields.io/badge/narxi-bepul-62E278)

**O‘zbekcha** · [Русский](#русский) · [English](#english)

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

**Yangilanish:** yangi versiya chiqsa, ilova sozlamalarining chap pastida **Yangilash** tugmasi paydo bo‘ladi.

## Maxfiylik

Universal kirish ruxsati tanlangan tugma bosilganini bilish va kursorni to‘xtatib turish uchun kerak. PadDeck yozganlaringizni saqlamaydi va hech qayerga yubormaydi. Internetga faqat GitHub’dan yangi versiyani tekshirish uchun chiqadi.

---

## Русский

**PadDeck превращает трекпад MacBook в панель управления.** Удерживайте правый ⌘: правый край меняет громкость, левый яркость, нижний перематывает видео, сверху пять ваших кнопок, в центре можно рисовать фигуры. Отпустите, и это снова обычный трекпад. 12 дизайнов, 8 цветовых тем, 15 языков.

**[⬇ Скачать PadDeck.zip](https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip)** (macOS 26+, Apple Silicon)

1. Распакуйте архив, перенесите PadDeck в «Программы» и откройте.
2. macOS покажет предупреждение, так как приложение не нотаризовано Apple. Откройте **Системные настройки → Конфиденциальность и безопасность** и нажмите **Все равно открыть**.
3. Там же, в разделе **Универсальный доступ**, включите PadDeck.
4. Язык выбирается при первом запуске, потом его можно сменить в настройках.

## English

**PadDeck turns your MacBook trackpad into a control panel.** Hold right ⌘: the right edge is volume, the left edge is brightness, the bottom edge skips through video, the top strip holds five buttons of your choice, and you can draw shapes in the middle. Let go and it’s a normal trackpad again. 12 designs, 8 colour themes, 15 languages.

**[⬇ Download PadDeck.zip](https://github.com/PadDeck/PadDeck/releases/latest/download/PadDeck.zip)** (macOS 26+, Apple Silicon)

1. Unzip, move PadDeck to Applications and open it.
2. macOS will warn you because the app isn’t notarized by Apple. Go to **System Settings → Privacy & Security** and click **Open Anyway**.
3. In the same place, under **Accessibility**, turn PadDeck on.
4. Pick your language on first launch; you can change it later in settings.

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

O‘zingiz yig‘gan nusxaning imzosi boshqa, shuning uchun u ilova ichidan yangilanmaydi: `git pull` qilib qayta yig‘ing.

Trackpad, yorqinlik va Mission Control uchun Apple’ning ochiq bo‘lmagan API’lari ishlatilgan: katta macOS yangilanishidan keyin tuzatish kerak bo‘lishi mumkin.

</details>
