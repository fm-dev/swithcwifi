@echo off
setlocal EnableExtensions DisableDelayedExpansion
for %%I in ("%~dp0..") do set "ProjectRoot=%%~fI"
pushd "%ProjectRoot%"
if errorlevel 1 exit /b 1
set "DOTNET_CLI_HOME=%ProjectRoot%\.dotnet"
set "NUGET_PACKAGES=%ProjectRoot%\.packages"
set "WIFI_SWITCHER_NATIVE_SMOKE=0"
set "TestSettings="
set "RuntimeVersion=8.0.34"
set "ProjectFile=%ProjectRoot%\src\WiFiSwitcher\WiFiSwitcher.csproj"
set "NsisCompiler=%~1"
if not defined NsisCompiler set "NsisCompiler=%ProjectRoot%\artifacts\tools\nsis-3.13\makensis.exe"
if not exist "%NsisCompiler%" (
  echo NSIS compiler not found. See packaging\README.md. 1>&2
  goto fail
)
for /f "delims=" %%V in ('dotnet msbuild "%ProjectFile%" -getProperty:Version') do set "Version=%%V"
echo %Version%| findstr /r /x "[0-9][0-9]*\.[0-9][0-9]*\.[0-9][0-9]*" >nul
if errorlevel 1 goto fail
set "PublishDirectory=%ProjectRoot%\artifacts\release-publish\%Version%"
set "ReleaseDirectory=%ProjectRoot%\artifacts\releases\%Version%"
set "StageParent=%ProjectRoot%\artifacts\release-staging\%Version%"
set "PackageName=WiFiSwitcher-%Version%-win-x64"
set "StageDirectory=%StageParent%\%PackageName%"
set "VerifyDirectory=%ProjectRoot%\artifacts\release-verify\%Version%"

dotnet restore WiFiSwitcher.sln -r win-x64 --ignore-failed-sources -p:NuGetAudit=false -p:RuntimeFrameworkVersion=%RuntimeVersion%
if errorlevel 1 goto fail
dotnet build WiFiSwitcher.sln -c Release --no-restore -warnaserror -p:RuntimeFrameworkVersion=%RuntimeVersion%
if errorlevel 1 goto fail
if exist "%ProjectRoot%\artifacts\runtime\dotnet.exe" if exist "%ProjectRoot%\artifacts\test.runsettings" (
  set "VSTEST_DOTNET_ROOT_PATH=%ProjectRoot%\artifacts\runtime"
  set "VSTEST_DOTNET_ROOT_ARCHITECTURE=X64"
  set "DOTNET_ROOT_X64=%ProjectRoot%\artifacts\runtime"
  set "TestSettings=--settings artifacts\test.runsettings"
)
dotnet test WiFiSwitcher.sln -c Release --no-build --no-restore %TestSettings% --logger "trx;LogFileName=release-unit-ui.trx" --results-directory artifacts\test-results
if errorlevel 1 goto fail
dotnet publish "%ProjectFile%" -c Release -r win-x64 --self-contained true --no-restore -p:RuntimeFrameworkVersion=%RuntimeVersion% -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "%PublishDirectory%"
if errorlevel 1 goto fail

if not exist "%StageDirectory%" mkdir "%StageDirectory%"
if not exist "%ReleaseDirectory%" mkdir "%ReleaseDirectory%"
if not exist "%VerifyDirectory%" mkdir "%VerifyDirectory%"
copy /y "%PublishDirectory%\WiFiSwitcher.exe" "%StageDirectory%\WiFiSwitcher.exe" >nul
if errorlevel 1 goto fail
copy /y "%~dp0README-PORTABLE.txt" "%StageDirectory%\README.txt" >nul
if errorlevel 1 goto fail
copy /y "%~dp0RELEASE-NOTES.md" "%StageDirectory%\RELEASE-NOTES.md" >nul
if errorlevel 1 goto fail
copy /y "%NUGET_PACKAGES%\microsoft.netcore.app.runtime.win-x64\%RuntimeVersion%\LICENSE.TXT" "%StageDirectory%\DOTNET-LICENSE.txt" >nul
if errorlevel 1 goto fail
copy /y "%NUGET_PACKAGES%\microsoft.netcore.app.runtime.win-x64\%RuntimeVersion%\THIRD-PARTY-NOTICES.TXT" "%StageDirectory%\DOTNET-THIRD-PARTY-NOTICES.txt" >nul
if errorlevel 1 goto fail
copy /y "%NUGET_PACKAGES%\microsoft.windowsdesktop.app.runtime.win-x64\%RuntimeVersion%\LICENSE" "%StageDirectory%\WINDOWSDESKTOP-LICENSE.txt" >nul
if errorlevel 1 goto fail
for /d %%D in ("%StageDirectory%\*") do goto fail
for /f %%C in ('dir /b /a-d "%StageDirectory%" ^| find /c /v ""') do if not "%%C"=="6" goto fail
findstr /C:"runtimepack.Microsoft.NETCore.App.Runtime.win-x64/%RuntimeVersion%" "src\WiFiSwitcher\bin\Release\net8.0-windows\win-x64\WiFiSwitcher.deps.json" >nul
if errorlevel 1 goto fail
findstr /C:"runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64/%RuntimeVersion%" "src\WiFiSwitcher\bin\Release\net8.0-windows\win-x64\WiFiSwitcher.deps.json" >nul
if errorlevel 1 goto fail
for %%F in ("%StageDirectory%\WiFiSwitcher.exe") do set /a EstimatedSize=%%~zF/1024+256 >nul
"%NsisCompiler%" /V2 "/DAppVersion=%Version%" "/DSourceDir=%StageDirectory%" "/DOutputDir=%ReleaseDirectory%" "/DIconPath=%ProjectRoot%\src\WiFiSwitcher\Assets\app.ico" "/DEstimatedSize=%EstimatedSize%" "%~dp0WiFiSwitcher.nsi"
if errorlevel 1 goto fail

set "SetupPath=%ReleaseDirectory%\WiFiSwitcher-%Version%-Setup-x64.exe"
set "PortableZip=%ReleaseDirectory%\WiFiSwitcher-%Version%-win-x64-portable.zip"
tar -a -cf "%PortableZip%" -C "%StageParent%" "%PackageName%"
if errorlevel 1 goto fail
tar -xf "%PortableZip%" -C "%VerifyDirectory%"
if errorlevel 1 goto fail
fc /b "%StageDirectory%\WiFiSwitcher.exe" "%VerifyDirectory%\%PackageName%\WiFiSwitcher.exe" >nul
if errorlevel 1 goto fail
type nul > "%ReleaseDirectory%\SHA256SUMS.txt"
for %%A in ("%SetupPath%" "%PortableZip%") do (
  for /f "delims=" %%H in ('certutil -hashfile "%%~fA" SHA256 ^| findstr /r /x "[0-9a-fA-F][0-9a-fA-F]*"') do echo %%H  %%~nxA>> "%ReleaseDirectory%\SHA256SUMS.txt"
)
for /f %%C in ('type "%ReleaseDirectory%\SHA256SUMS.txt" ^| find /c /v ""') do if not "%%C"=="2" goto fail
copy /y "%~dp0RELEASE-NOTES.md" "%ReleaseDirectory%\RELEASE-NOTES.md" >nul
if errorlevel 1 goto fail
echo Release %Version% ready in "%ReleaseDirectory%".
popd
exit /b 0

:fail
echo Release build failed. 1>&2
popd
exit /b 1
