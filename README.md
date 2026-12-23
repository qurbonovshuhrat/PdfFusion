# PDF Fusion

PDF va rasm fayllarini (PDF, JPG, JPEG, PNG, WEBP) bitta PDF hujjatga birlashtiruvchi Windows 10/11 desktop dasturi.
To‘liq lokal ishlaydi: fayllar internetga yuborilmaydi, telemetriya yo‘q.

## Imkoniyatlar

- Fayllarni **Drag & Drop** (fayl yoki butun papka) yoki **“Fayl qo‘shish”** tugmasi orqali qo‘shish (bir nechta fayl tanlash mumkin).
- Ro‘yxatda: tartib raqami, fayl nomi, format, hajm, PDF sahifalari soni (rasm uchun piksel o‘lchami), tur ikonkasi, o‘chirish tugmasi.
- Tartibni sichqoncha bilan sudrab o‘zgartirish (Explorer’dan fayl tashlash bilan to‘qnashmaydi), Alt+↑/↓, kontekst menyu.
- Takroriy fayl qo‘shilganda ogohlantirish; qo‘llab-quvvatlanmaydigan fayllar haqida xabar.
- Nomi o‘zgartirilgan fayllar mazmuni bo‘yicha aniqlanadi (masalan, `.pdf` nomli JPEG).
- PDF sahifalari **rasterlashtirilmaydi**: matn, vektor grafika, sahifa o‘lchami va orientatsiyasi saqlanadi.
- Rasmlar A4 (yoki A3, A5, Letter) sahifaga: orientatsiya Avtomatik/Vertikal/Gorizontal, proporsiya saqlanadi, markazga joylanadi,
  cho‘zilmaydi va kesilmaydi; EXIF orientatsiya hisobga olinadi; PNG shaffofligi oq fonga aylantiriladi; WEBP qo‘llab-quvvatlanadi.
- Rasm sifati: **Original** (standart, siqishsiz — JPEG baytlari o‘zgarishsiz joylanadi), Yuqori sifat, O‘rtacha siqish, Kuchli siqish.
- Fon oqimida ishlash: real foiz, joriy fayl nomi, bekor qilish; xatoli fayl o‘tkazib yuborilib, qolganlari birlashtiriladi.
- Natija avval vaqtinchalik faylga yoziladi, keyin xavfsiz almashtiriladi — eski fayl hech qachon buzilmaydi.
- Yorug‘/qorong‘i mavzu, DPI moslashuvi (Per-Monitor V2), tor oynada moslashuvchan joylashuv, barcha matnlar o‘zbek (lotin) tilida.

## Texnologiyalar va litsenziyalar

| Komponent | Versiya | Litsenziya | Vazifasi |
|---|---|---|---|
| .NET (LTS) + WPF | 10.0 | MIT | Platforma va UI |
| PDFsharp | **6.2.4** (qat’iy `[6.2.4]`) | MIT | PDF o‘qish/birlashtirish/yozish |
| SkiaSharp | 4.159.0 | MIT | JPEG/PNG/WEBP dekodlash, EXIF, siqish |
| System.Security.Cryptography.Pkcs | 10.0.16 | MIT | PDFsharp’ning zaif 8.0.1 bog‘liqligini yangilash |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT | DI konteyner |
| xunit / xunit.runner.visualstudio | 2.9.3 / 3.1.5 | Apache-2.0 | Testlar |
| Microsoft.NET.Test.Sdk, coverlet.collector | 17.14.1 / 6.0.4 | MIT | Testlar |

> ⚠️ **Litsenziya ogohlantirishi.** PDFsharp **6.5.0 va undan yangi** versiyalari **AGPL-3.0-only** litsenziyasiga o‘tgan
> (tijoriy foydalanish uchun pullik litsenziya talab qilinadi; litsenziyasiz ishga tushirilganda `PdfSharpLicenseException` beradi).
> Shu sababli loyiha MIT litsenziyali **6.2.4** versiyasiga qat’iy bog‘langan. PDFsharp’ni yangilamang
> (Dependabot/“Update all” ham), aks holda loyiha AGPL shartlariga tushadi.

## Talablar

- Windows 10 yoki Windows 11, x64 (qorong‘i sarlavha paneli Windows 10 1809+ da, yumaloq oyna burchaklari Windows 11 da).
- Ishlab chiqish uchun: **.NET 10 SDK** (yoki yangiroq — `global.json` `latestMajor` bilan ruxsat beradi).
- Framework-dependent EXE uchun foydalanuvchi kompyuterida **.NET 10 Desktop Runtime**; self-contained/single-file uchun hech narsa kerak emas.

## Ishga tushirish

**Terminal:**

```powershell
dotnet restore
dotnet build PdfFusion.sln -c Debug
dotnet run --project src\PdfFusion.App
```

**Visual Studio 2026** (yoki .NET 10 ni qo‘llab-quvvatlaydigan boshqa versiya): `PdfFusion.sln` ni oching → `PdfFusion.App` ni Startup Project qiling → F5.

**Cursor / VS Code:** loyiha papkasini oching va ichki terminalda `dotnet run --project src\PdfFusion.App` ni bajaring.
Debug (breakpoint) uchun C# kengaytmasini o‘rnating (VS Code’da “C# Dev Kit”, Cursor’da uning kengaytmalar do‘konidagi C# kengaytmasi).

Fayllarni buyruq satridan ham berish mumkin: `PdfFusion.exe a.pdf b.jpg` (yoki fayllarni EXE ustiga tashlang).

**Klaviatura:** Ctrl+O — fayl qo‘shish, Ctrl+Enter — birlashtirish, Esc — bekor qilish, Delete — tanlangan faylni ro‘yxatdan olib tashlash,
Alt+↑/↓ — tanlangan faylni ko‘chirish.

## Testlar

```powershell
dotnet test tests\PdfFusion.Tests
```

Kutilgan natija: `Пройден/Passed! — Failed: 0, Passed: 85`. Testlar: bitta/bir nechta PDF, JPG+PNG, WEBP, aralash fayllar, tartib saqlanishi,
sahifalar soni, buzilgan/parolli PDF, bo‘sh ro‘yxat, bekor qilish, vaqtinchalik fayllar tozalanishi, mavjud faylni xavfsiz almashtirish,
EXIF orientatsiya, shaffoflik, siqish, qulflangan fayllar, asl fayllar o‘zgarmasligi (SHA-256).

## EXE yaratish

```powershell
.\build.bat                    # bitta faylli EXE (tavsiya): publish\single-file\PdfFusion.exe
.\build.bat -Mode all          # uchala variant
.\build.ps1 -Mode framework -SkipTests
```

Qo‘lda:

```powershell
# 1) Framework-dependent (~15 MB, .NET 10 Desktop Runtime kerak)
dotnet publish src\PdfFusion.App -c Release -r win-x64 --self-contained false -o publish\framework

# 2) Self-contained papka (~147 MB, .NET kerak emas)
dotnet publish src\PdfFusion.App -c Release -r win-x64 --self-contained true -o publish\self-contained

# 3) Single-file (~65 MB, bitta EXE, .NET kerak emas)
dotnet publish src\PdfFusion.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o publish\single-file
```

Single-file bo‘yicha eslatma: WPF va SkiaSharp native DLL’lari (`libSkiaSharp.dll`, `wpfgfx_cor3.dll` va boshq.)
`IncludeNativeLibrariesForSelfExtract=true` tufayli EXE ichiga joylanadi va birinchi ishga tushishda
`%TEMP%\.net\PdfFusion\...` ga ochiladi. Shu bois birinchi ishga tushish biroz sekinroq. Trimming (`PublishTrimmed`) WPF’da qo‘llab-quvvatlanmaydi.

Ikonka: `src\PdfFusion.App\Assets\AppIcon.ico` (`ApplicationIcon`). EXE ma’lumotlari (nom, tavsif, versiya, copyright):
`Directory.Build.props` va `PdfFusion.App.csproj`. Versiyani o‘zgartirish: `Directory.Build.props` → `Version`, `FileVersion`.

## Loyiha tuzilmasi

```
PdfFusion.sln
├─ src/PdfFusion.Core          — UI’dan mustaqil yadro (net10.0): PDF/rasm bilan ishlash
│  ├─ Models/                  — MergeOptions, MergeInput/Result/Progress, ErrorKind, PdfFusionException, geometriya
│  ├─ Interfaces/              — IPdfMergeService, IFileInspector, ITempFileManager, IAppLogger
│  └─ Services/                — PdfMergeService, FileInspector, ImageRenderer/ImagePageWriter, PageLayoutCalculator,
│                                OrientationTransform, FileFormatDetector, TempFileManager, SafeFileCommitter, FileLogger
├─ src/PdfFusion.App           — WPF ilova (MVVM, DI)
│  ├─ App.xaml(.cs)            — DI konteyner, global xato ishlovchilar, mavzu
│  ├─ MainWindow.xaml(.cs)     — asosiy oyna
│  ├─ ViewModels/              — MainViewModel, FileItemViewModel
│  ├─ Views/                   — MessageDialog
│  ├─ Services/                — Dialog, Theme, Settings, Shell xizmatlari, ErrorMessages (o‘zbekcha xabarlar)
│  ├─ Helpers/                 — drag & drop xatti-harakati, DWM mavzu, formatlash, tabiiy tartiblash
│  ├─ Commands/, Converters/, Controls/ (VectorIcon), Models/
│  ├─ Themes/                  — Colors.Light/Dark, Icons (vektor), Controls (uslublar)
│  └─ Assets/                  — AppIcon.ico
├─ tests/PdfFusion.Tests       — xUnit testlar (UI’siz)
├─ build.ps1, build.bat        — EXE yaratish
└─ global.json, Directory.Build.props
```

## Arxitektura qisqacha

- **Core** PDF kutubxonasini to‘liq yashiradi: UI faqat `IPdfMergeService`/`IFileInspector` interfeyslarini ko‘radi.
  PDFsharp/SkiaSharp’ni almashtirish uchun faqat Core xizmatlari o‘zgaradi.
- **MVVM**: View’da biznes mantiq yo‘q; dialoglar `IDialogService` orqali (testlanadigan).
- **Xatolar**: Core `PdfFusionException(ErrorKind, FilePath, IsOutput)` qaytaradi; App uni o‘zbekcha matnga aylantiradi.
  Texnik tafsilotlar faqat logga yoziladi.
- **Xavfsiz saqlash**: `~PdfFusion_<guid>.tmp` (manzil papkasida, `FileMode.CreateNew`) → `Flush(true)` → `File.Move(overwrite)`.
  Xato yoki bekor qilishda vaqtinchalik fayl o‘chiriladi; dastur kutilmaganda yopilsa, keyingi ishga tushishda jurnal orqali tozalanadi.
- **Xotira**: PDF’lar `Import` rejimida birma-bir ochilib yopiladi, katta rasmlar kerakli o‘lchamda dekodlanadi; Original rejimda
  JPEG baytlari qayta kodlanmaydi.

## Ma’lumotlar joylashuvi

| Nima | Qayerda |
|---|---|
| Sozlamalar | `%LOCALAPPDATA%\PdfFusion\settings.json` (rasm sifati saqlanmaydi — har doim Original) |
| Loglar | `%LOCALAPPDATA%\PdfFusion\Logs\pdffusion-YYYYMMDD.log` (14 kundan eski loglar o‘chiriladi) |
| Vaqtinchalik fayllar jurnali | `%LOCALAPPDATA%\PdfFusion\TempJournal\` |

## Xavfsizlik va maxfiylik

- Tarmoq so‘rovlari, telemetriya, avtomatik yangilanish yo‘q; barcha resurslar (ikonkalar, uslublar) EXE ichida.
- Asl fayllar faqat o‘qish uchun ochiladi (`FileShare.ReadWrite|Delete`) va hech qachon o‘zgartirilmaydi.
- Faqat dastur o‘zi yaratgan, nomi `~PdfFusion_<32 hex>.tmp` shabloniga mos fayllar o‘chiriladi.
- Natija fayli birlashtirilayotgan fayllardan biri bilan bir xil bo‘lishi taqiqlangan.
- Dastur administrator huquqisiz ishlaydi (`asInvoker`). Eslatma: dasturni administrator sifatida ishga tushirsangiz,
  Windows (UIPI) oddiy Explorer’dan Drag & Drop’ni bloklaydi.

## Ma’lum cheklovlar

- Parol bilan himoyalangan (ochish paroli bor) PDF’lar qo‘llab-quvvatlanmaydi — aniq xabar bilan o‘tkazib yuboriladi.
  Faqat “egasi paroli” (cheklovlar) bo‘lgan PDF’lar ochiladi va natijada bu cheklovlar saqlanmaydi.
- Manba PDF’lardagi xatcho‘plar (outlines), interaktiv formalar (AcroForm) va ichki havolalar natijada to‘liq saqlanishi kafolatlanmaydi;
  sahifa mazmuni (matn, vektor, rasmlar) to‘liq saqlanadi. Ixtiyoriy “Xatcho‘plar qo‘shish” har bir fayl boshiga yangi xatcho‘p qo‘yadi.
- Bitta fayl hajmi 2 GB gacha, rasm 150 megapikselgacha. Animatsiyali WEBP’dan birinchi kadr olinadi.
- Papka tashlanganda faqat uning o‘zidagi fayllar olinadi (ichki papkalarsiz).
