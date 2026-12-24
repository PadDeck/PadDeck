# PadDeck

O‘ng ⌘ ni bosib turing — MacBook trackpadi boshqaruv paneliga aylanadi. Qo‘yib yuborsangiz, yana oddiy trackpad.

*Hold right ⌘ and your MacBook trackpad becomes a control panel. Let go and it’s a normal trackpad again.*

| Joy | Vazifa | Zone |
|---|---|---|
| O‘ng chet | Ovoz | Volume |
| Chap chet | Yorqinlik | Brightness |
| Past chet | Videoni o‘tkazish | Skip through a video |
| Tepa chiziq | O‘zingiz tanlagan 5 ta tugma | Five buttons of your choice |
| O‘rta | Shakl chizish: aylana → Mission Control va h.k. | Draw shapes |

Interfeys: o‘zbekcha, русский, English. Dizayn — macOS 26 Liquid Glass.

## O‘rnatish

Talab: macOS 26+, Apple Silicon, Xcode Command Line Tools.

```bash
git clone https://github.com/ibrohim-musayev/PadDeck.git && cd PadDeck
./scripts/build.sh
cp -R dist/PadDeck.app /Applications/ && open /Applications/PadDeck.app
```

Birinchi ochilishda Tizim sozlamalari → Maxfiylik va xavfsizlik → **Universal kirish** ro‘yxatida PadDeck’ni yoqing. Bu tugma bosilganini bilish va kursorni to‘xtatib turish uchun kerak. Ilova bosilgan matnni saqlamaydi va hech qayerga yubormaydi.

## Yangilanish

Ilova kuniga bir marta GitHub Releases’ni tekshiradi. Yangi versiya chiqsa, sozlamalar oynasining chap pastida **Yangilash** tugmasi paydo bo‘ladi. Faqat o‘rnatilgan ilova bilan bir xil imzodagi versiya o‘rnatiladi. O‘zingiz yig‘gan nusxa imzosi boshqa, uni `git pull` va qayta yig‘ish bilan yangilang.

## Sinovlar

- `scripts/test.sh` — zonalar, harakatlar va shakl tanish mantig‘i
- `dist/PadDeck.app/Contents/MacOS/PadDeck --selftest` — ovoz, yorqinlik, panel (qiymatlar joyiga qaytariladi)
- `… --selftest <papka> --shots` — oynalar rasmlari
- `… --selftest --e2e` — haqiqiy tizim hodisalari bilan (Universal kirish ruxsati kerak)

## Eslatma

Trackpad, yorqinlik va Mission Control uchun Apple’ning ochiq bo‘lmagan API’lari ishlatilgan: katta macOS yangilanishidan keyin tuzatish kerak bo‘lishi mumkin.
