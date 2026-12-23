@echo off
rem PDF Fusion - EXE yaratish. Misollar:
rem   build.bat                     (bitta faylli EXE: publish\single-file\PdfFusion.exe)
rem   build.bat -Mode all           (uchala variant)
rem   build.bat -Mode framework -SkipTests
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
if errorlevel 1 (
    echo.
    echo [XATO] EXE yaratish muvaffaqiyatsiz yakunlandi.
    endlocal
    exit /b 1
)
endlocal
exit /b 0
