<p align="center">
  <img src="src/PdfFusion.App/Assets/AppIcon.png" width="96" alt="PDF Fusion icon">
</p>

<h1 align="center">PDF Fusion</h1>

<p align="center">
  <b>Merge PDFs and images into a single PDF — fast, offline and free.</b><br>
  <b>PDF va rasmlarni bitta PDF faylga birlashtiring — tez, oflayn va bepul.</b>
</p>

<p align="center">
  <a href="https://github.com/qurbonovshuhrat/PdfFusion/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/qurbonovshuhrat/PdfFusion?label=download"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10%20LTS-512BD4">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-green"></a>
</p>

<p align="center">
  <a href="#english">English</a> · <a href="#ozbekcha">O‘zbekcha</a>
</p>

<p align="center">
  <img src="docs/screenshots/result-light.png" width="860" alt="PDF Fusion — main window">
</p>

## ⬇️ Download · Yuklab olish

**[PdfFusion.exe](https://github.com/qurbonovshuhrat/PdfFusion/releases/latest/download/PdfFusion.exe)** —
Windows 10 / 11 (64-bit), ~65 MB. No installation needed · O‘rnatish shart emas.

All versions · Barcha versiyalar: [Releases](https://github.com/qurbonovshuhrat/PdfFusion/releases)

---

## English

### What is PDF Fusion?

PDF Fusion is a free Windows desktop app that combines **PDF, JPG, JPEG, PNG and WEBP** files into one PDF document
in the order you choose. Everything happens on your computer — no uploads, no account, no internet required.

> The app's interface is in **Uzbek (Latin)**. Key buttons are translated below.

### Features

- **Drag & drop** files or whole folders into the window, or use **“Fayl qo‘shish”** (*Add files*). Multi-select is supported.
- The list shows the order number, file name, format, size, page count (PDF) or pixel size (image).
- **Reorder** by dragging rows with the mouse, or with **Alt+↑ / Alt+↓**. The PDF is created exactly in this order.
- **PDF pages are not re-rendered**: text stays selectable, vector graphics and page sizes are preserved.
- **Images are placed on A4** (or A3, A5, Letter): automatic or fixed orientation, aspect ratio preserved, centered,
  never stretched or cropped. Photo rotation (EXIF) is respected, transparent PNG becomes a white background.
- **Image quality**: *Original* (default, no compression — JPEGs are embedded byte-for-byte), *High*, *Medium* or *Strong* compression.
- Real progress with the current file name, **cancel** at any time.
- Clear messages for password-protected, damaged, empty, missing, locked or unsupported files. Bad files are skipped and the rest are merged.
- **Safe saving**: the result is written to a temporary file first, so an existing file is never damaged.
- Light and dark themes, high-DPI support, resizable layout.

### How to use

1. Download **PdfFusion.exe** and run it (no installation).
2. Drag files into the window or click **“Fayl qo‘shish”** (*Add files*).
3. Arrange the order by dragging rows. Remove a file with the 🗑 icon, or everything with **“Barchasini tozalash”** (*Clear all*).
4. Optional: change the settings on the right — **Sahifa formati** (*page size*), **Sahifa orientatsiyasi** (*orientation*),
   **Rasmni joylashtirish** (*image placement*), **Sahifa chekkasi** (*margin*), **Rasm sifati** (*image quality*).
5. Click **“PDFga birlashtirish”** (*Merge to PDF*) and choose where to save it (default name: `Birlashtirilgan_hujjat.pdf`).
6. When it finishes, click **“PDFni ochish”** (*Open PDF*) or **“Papkasini ochish”** (*Open folder*).

**Keyboard:** Ctrl+O — add files · Ctrl+Enter — merge · Esc — cancel · Delete — remove the selected file · Alt+↑/↓ — move it.

### “Windows protected your PC”?

The EXE is not code-signed, so Windows SmartScreen may show this warning the first time.
Click **More info → Run anyway**. The first launch takes a few extra seconds; later launches are fast.

### Requirements

- Windows 10 or Windows 11, 64-bit (x64). Nothing else — .NET is already inside the EXE.

### Privacy

- Works **fully offline**: no network requests, no telemetry, no update checks.
- Your original files are opened read-only and are **never modified or deleted**.
- Settings and logs are stored only on your PC: `%LOCALAPPDATA%\PdfFusion`.

### Limitations

- PDFs that need a password to open are not supported (they are skipped with a message).
- Bookmarks, form fields and links inside the source PDFs are not guaranteed to be kept (page content is fully kept).
- Up to 2 GB per file and 150 megapixels per image. Animated WEBP: the first frame is used.
- When a folder is dropped, only the files directly inside it are added (no subfolders).

### For developers

**Tech stack:** C# · .NET 10 (LTS) · WPF · MVVM · Microsoft.Extensions.DependencyInjection ·
[PDFsharp](https://github.com/empira/PDFsharp) 6.2.4 (MIT) · [SkiaSharp](https://github.com/mono/SkiaSharp) 4.159.0 (MIT) · xUnit.

```powershell
git clone https://github.com/qurbonovshuhrat/PdfFusion.git
cd PdfFusion
dotnet run --project src\PdfFusion.App     # run (requires .NET 10 SDK)
dotnet test tests\PdfFusion.Tests          # 85 tests
.\build.bat                                # → publish\single-file\PdfFusion.exe
.\build.bat -Mode all                      # + framework-dependent and self-contained builds
```

| Build | Size | Needs .NET runtime? |
|---|---|---|
| `single-file` | ~65 MB, one EXE | No |
| `self-contained` | ~147 MB folder | No |
| `framework` | ~15 MB folder | Yes, .NET 10 Desktop Runtime |

**Project structure**

```
src/PdfFusion.Core    UI-independent engine: PDF merge, image layout, safe saving, error types
src/PdfFusion.App     WPF app: MVVM view models, services, themes, drag & drop
tests/PdfFusion.Tests xUnit tests (no UI)
build.ps1, build.bat  publish scripts
```

> ⚠️ **License note:** PDFsharp **6.5.0 and newer** are licensed under **AGPL-3.0**. This project is pinned to the
> MIT-licensed **6.2.4** (`[6.2.4]` in `PdfFusion.Core.csproj`). Do not upgrade PDFsharp unless you accept the AGPL terms.

### License

[MIT](LICENSE). Third-party libraries keep their own licenses (PDFsharp, SkiaSharp, .NET — MIT; xUnit — Apache-2.0).

---

## O‘zbekcha

### PDF Fusion nima?

PDF Fusion — **PDF, JPG, JPEG, PNG va WEBP** fayllarni siz tanlagan tartibda bitta PDF hujjatga birlashtiruvchi
bepul Windows dasturi. Hammasi kompyuteringizning o‘zida bajariladi: fayllar hech qayerga yuklanmaydi,
ro‘yxatdan o‘tish va internet kerak emas.

### Imkoniyatlar

- Fayllarni yoki butun papkani oynaga **sudrab tashlash** yoki **“Fayl qo‘shish”** tugmasi (bir nechta fayl tanlash mumkin).
- Ro‘yxatda: tartib raqami, fayl nomi, format, hajm, sahifalar soni (PDF) yoki piksel o‘lchami (rasm).
- **Tartibni o‘zgartirish**: qatorni sichqoncha bilan suring yoki **Alt+↑ / Alt+↓**. PDF aynan shu tartibda yaratiladi.
- **PDF sahifalari qayta chizilmaydi**: matn belgilanadigan bo‘lib qoladi, vektor grafika va sahifa o‘lchamlari saqlanadi.
- **Rasmlar A4 sahifaga** (yoki A3, A5, Letter) joylanadi: orientatsiya avtomatik yoki tanlangan, proporsiya saqlanadi,
  markazga qo‘yiladi, cho‘zilmaydi va kesilmaydi. Telefon rasmlarining burilishi (EXIF) hisobga olinadi, shaffof PNG oq fonga o‘tadi.
- **Rasm sifati**: *Original* (standart, siqishsiz — JPEG fayllar o‘zgarishsiz qo‘shiladi), *Yuqori sifat*, *O‘rtacha* yoki *Kuchli siqish*.
- Jarayon foizda va joriy fayl nomi bilan ko‘rinadi, istalgan payt **bekor qilish** mumkin.
- Parolli, buzilgan, bo‘sh, topilmagan, band yoki qo‘llab-quvvatlanmaydigan fayllar haqida tushunarli xabar.
  Yaroqsiz fayl o‘tkazib yuboriladi, qolganlari birlashtiriladi.
- **Xavfsiz saqlash**: natija avval vaqtinchalik faylga yoziladi — mavjud fayl hech qachon buzilmaydi.
- Yorug‘ va qorong‘i mavzu, yuqori DPI ekranlarni qo‘llab-quvvatlash, o‘lchami o‘zgaradigan oyna.

### Qanday foydalaniladi

1. **PdfFusion.exe** ni yuklab oling va ishga tushiring (o‘rnatish shart emas).
2. Fayllarni oynaga sudrab tashlang yoki **“Fayl qo‘shish”** tugmasini bosing.
3. Qatorlarni sudrab tartibni belgilang. Faylni 🗑 belgisi bilan, hammasini **“Barchasini tozalash”** bilan olib tashlang.
4. Kerak bo‘lsa, o‘ng tomondagi sozlamalarni o‘zgartiring: sahifa formati, orientatsiya, rasmni joylashtirish, sahifa chekkasi, rasm sifati.
5. **“PDFga birlashtirish”** tugmasini bosing va saqlash joyini tanlang (standart nom: `Birlashtirilgan_hujjat.pdf`).
6. Tugagach, **“PDFni ochish”** yoki **“Papkasini ochish”** tugmasini bosing.

**Klaviatura:** Ctrl+O — fayl qo‘shish · Ctrl+Enter — birlashtirish · Esc — bekor qilish · Delete — tanlangan faylni olib tashlash · Alt+↑/↓ — ko‘chirish.

### “Windows protected your PC” oynasi chiqsa

EXE raqamli imzo bilan imzolanmagan, shuning uchun Windows SmartScreen birinchi marta ogohlantirishi mumkin.
**More info (Подробнее) → Run anyway (Выполнить в любом случае)** ni bosing. Birinchi ishga tushish bir necha soniya
sekinroq bo‘ladi, keyingi safar tez ochiladi.

### Talablar

- Windows 10 yoki Windows 11, 64-bit (x64). Boshqa hech narsa kerak emas — .NET EXE ichida.

### Maxfiylik

- **To‘liq oflayn**: tarmoq so‘rovlari, telemetriya va avtomatik yangilanish yo‘q.
- Asl fayllaringiz faqat o‘qish uchun ochiladi va **hech qachon o‘zgartirilmaydi yoki o‘chirilmaydi**.
- Sozlamalar va loglar faqat kompyuteringizda saqlanadi: `%LOCALAPPDATA%\PdfFusion`.

### Cheklovlar

- Ochish uchun parol talab qiladigan PDF’lar qo‘llab-quvvatlanmaydi (xabar bilan o‘tkazib yuboriladi).
- Manba PDF’lardagi xatcho‘plar, forma maydonlari va havolalar saqlanishi kafolatlanmaydi (sahifa mazmuni to‘liq saqlanadi).
- Bitta fayl 2 GB gacha, rasm 150 megapikselgacha. Animatsiyali WEBP’dan birinchi kadr olinadi.
- Papka tashlanganda faqat uning ichidagi fayllar qo‘shiladi (ichki papkalarsiz).

### Dasturchilar uchun

**Texnologiyalar:** C# · .NET 10 (LTS) · WPF · MVVM · Microsoft.Extensions.DependencyInjection ·
PDFsharp 6.2.4 (MIT) · SkiaSharp 4.159.0 (MIT) · xUnit.

```powershell
git clone https://github.com/qurbonovshuhrat/PdfFusion.git
cd PdfFusion
dotnet run --project src\PdfFusion.App     # ishga tushirish (.NET 10 SDK kerak)
dotnet test tests\PdfFusion.Tests          # 85 ta test
.\build.bat                                # → publish\single-file\PdfFusion.exe
.\build.bat -Mode all                      # + framework-dependent va self-contained variantlar
```

| Variant | Hajmi | .NET runtime kerakmi? |
|---|---|---|
| `single-file` | ~65 MB, bitta EXE | Yo‘q |
| `self-contained` | ~147 MB papka | Yo‘q |
| `framework` | ~15 MB papka | Ha, .NET 10 Desktop Runtime |

**Tuzilma:** `src/PdfFusion.Core` — UI’dan mustaqil yadro (PDF birlashtirish, rasm joylash, xavfsiz saqlash);
`src/PdfFusion.App` — WPF ilova (MVVM, xizmatlar, mavzular, drag & drop); `tests/PdfFusion.Tests` — xUnit testlar.

> ⚠️ **Litsenziya haqida:** PDFsharp **6.5.0 va undan yangi** versiyalari **AGPL-3.0** litsenziyasida. Loyiha MIT litsenziyali
> **6.2.4** versiyasiga qat’iy bog‘langan. AGPL shartlariga rozi bo‘lmasangiz, PDFsharp’ni yangilamang.

### Litsenziya

[MIT](LICENSE). Uchinchi tomon kutubxonalari o‘z litsenziyalarida (PDFsharp, SkiaSharp, .NET — MIT; xUnit — Apache-2.0).

---

## Screenshots · Skrinshotlar

| | |
|---|---|
| ![Empty state](docs/screenshots/empty-light.png) | ![Dark theme](docs/screenshots/list-dark.png) |
| Start screen · Boshlang‘ich oyna | Dark theme · Qorong‘i mavzu |
| ![Progress](docs/screenshots/progress-light.png) | ![Compact layout](docs/screenshots/compact-dark.png) |
| Merging in progress · Birlashtirish jarayoni | Narrow window · Tor oyna |
