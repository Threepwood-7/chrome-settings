@echo off
setlocal

set "VCVARS64="
if exist "C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS64=C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS64 if exist "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS64=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS64 if exist "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS64=C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat"

if defined VCVARS64 (
    call "%VCVARS64%"
)

set "OUTPUT_DIR=C:\bin\toolz\ChromeSettingsNet"
if not exist "%OUTPUT_DIR%" mkdir "%OUTPUT_DIR%"

dotnet build ".\chrome-settings-net\ChromeSettingsNet\ChromeSettingsNet.csproj" -t:Rebuild -c Release --nologo -o "%OUTPUT_DIR%"
exit /b %errorlevel%
