@echo off
cd /d "%~dp0"
echo ===================================================
echo   Building LEDOVCOMP PC Doctor v3.0 (Portable EXE)
echo ===================================================
echo.
echo Running dotnet publish (win-x64 self-contained single file)...
dotnet publish src\LedovCompDoctor.App\LedovCompDoctor.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
echo [SUCCESS] Build process completed.
