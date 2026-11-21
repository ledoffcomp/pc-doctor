@echo off
cd /d "%~dp0"
echo ===================================================
echo   Building LEDOVCOMP PC Doctor v3.0 (Portable EXE)
echo ===================================================
echo.

where dotnet >nul 2>nul
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] .NET 8 SDK not found!
    echo Please install .NET 8.0 SDK (x64) and run build.bat again.
    pause
    exit /b 1
)

echo Running dotnet publish (win-x64 self-contained single file)...
dotnet publish src\LedovCompDoctor.App\LedovCompDoctor.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish

if %ERRORLEVEL% EQU 0 (
    echo.
    echo [SUCCESS] Build complete: publish\LedovCompDoctor.App.exe
    explorer publish
) else (
    echo.
    echo [ERROR] Build failed. See messages above.
)
pause
