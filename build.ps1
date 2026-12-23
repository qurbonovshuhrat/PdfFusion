<#
.SYNOPSIS
    PDF Fusion uchun EXE yaratish skripti (Windows x64).

.DESCRIPTION
    Testlarni bajaradi va tanlangan rejimda "dotnet publish" qiladi. Natija: publish\<rejim> papkasi.
      framework       - kichik hajm, kompyuterda .NET 10 Desktop Runtime o'rnatilgan bo'lishi kerak.
      self-contained  - .NET o'rnatish shart emas, papka ko'rinishida (ko'p fayl).
      single-file     - .NET o'rnatish shart emas, bitta PdfFusion.exe (native DLL'lar ichida).
      all             - uchala variant.

.EXAMPLE
    .\build.ps1
    .\build.ps1 -Mode all
    .\build.ps1 -Mode framework -SkipTests
#>
param(
    [ValidateSet('framework', 'self-contained', 'single-file', 'all')]
    [string]$Mode = 'single-file',

    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',

    [string]$Configuration = 'Release',

    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

$project = Join-Path $PSScriptRoot 'src\PdfFusion.App\PdfFusion.App.csproj'
$tests = Join-Path $PSScriptRoot 'tests\PdfFusion.Tests\PdfFusion.Tests.csproj'
$publishRoot = Join-Path $PSScriptRoot 'publish'

function Invoke-Step {
    param([string]$Title, [scriptblock]$Action)
    Write-Host ""
    Write-Host "==> $Title" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "$Title muvaffaqiyatsiz yakunlandi (kod: $LASTEXITCODE)."
    }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK topilmadi. https://dotnet.microsoft.com/download sahifasidan .NET 10 SDK (yoki yangiroq) o'rnating."
}

Write-Host "PDF Fusion - EXE yaratish ($Mode, $Runtime, $Configuration)" -ForegroundColor Green
dotnet --version

if (-not $SkipTests) {
    Invoke-Step 'Testlar bajarilmoqda' { dotnet test $tests -c $Configuration }
}

$variants = if ($Mode -eq 'all') { @('framework', 'self-contained', 'single-file') } else { @($Mode) }

foreach ($variant in $variants) {
    $output = Join-Path $publishRoot $variant

    # Faqat skriptning o'z natija papkasi tozalanadi (publish\<rejim>).
    if (Test-Path -LiteralPath $output) {
        Remove-Item -LiteralPath $output -Recurse -Force
    }

    $publishArgs = @('publish', $project, '-c', $Configuration, '-r', $Runtime, '-o', $output)
    switch ($variant) {
        'framework' {
            $publishArgs += @('--self-contained', 'false')
        }
        'self-contained' {
            $publishArgs += @('--self-contained', 'true')
        }
        'single-file' {
            $publishArgs += @(
                '--self-contained', 'true',
                '-p:PublishSingleFile=true',
                '-p:IncludeNativeLibrariesForSelfExtract=true',
                '-p:EnableCompressionInSingleFile=true')
        }
    }

    Invoke-Step "Publish: $variant" { dotnet @publishArgs }

    $files = Get-ChildItem -LiteralPath $output -Recurse -File
    $sizeMb = [math]::Round((($files | Measure-Object -Property Length -Sum).Sum / 1MB), 1)
    Write-Host ("    {0}: {1} ta fayl, {2} MB -> {3}" -f $variant, $files.Count, $sizeMb, (Join-Path $output 'PdfFusion.exe')) -ForegroundColor Green
}

Write-Host ""
Write-Host "Tayyor. EXE fayllar: $publishRoot" -ForegroundColor Green
