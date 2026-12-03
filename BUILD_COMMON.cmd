@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
set "DOTNET_CLI_UI_LANGUAGE=en-US"
pushd "%~dp0" || goto early
set "RV=%~1"
set "MAJOR=8"
if "%RV%"=="2027" set "MAJOR=10"
set /p VER=<VERSION.txt
if not exist logs mkdir logs
set "LOG=%CD%\logs\build_%RV%.log"
>"%LOG%" echo Build Revit %RV% version %VER%
set "SDKDIR=%LOCALAPPDATA%\WFAS_Calculations\sdk\%MAJOR%"
set "DOTNET=%LOCALAPPDATA%\ClearHeightChecker\dotnet\dotnet.exe"
call :checksdk
if not errorlevel 1 goto sdk
set "DOTNET=%ProgramW6432%\dotnet\dotnet.exe"
call :checksdk
if not errorlevel 1 goto sdk
set "DOTNET=%SDKDIR%\dotnet.exe"
call :checksdk
if not errorlevel 1 goto sdk
echo Downloading portable .NET SDK %MAJOR% from Microsoft. No admin rights required.
if not exist "%SDKDIR%" mkdir "%SDKDIR%"
set "TMPZIP=%TEMP%\wfas_sdk_%RANDOM%_%RANDOM%.zip"
curl.exe -L --fail --retry 2 -o "%TMPZIP%" "https://aka.ms/dotnet/%MAJOR%.0/dotnet-sdk-win-x64.zip" >>"%LOG%" 2>&1
if errorlevel 1 goto fail
tar.exe -xf "%TMPZIP%" -C "%SDKDIR%" >>"%LOG%" 2>&1
if errorlevel 1 goto fail
del /q "%TMPZIP%"
call :checksdk
if errorlevel 1 goto fail
:sdk
for %%D in ("%DOTNET%") do set "DOTNET_ROOT=%%~dpD"
set DOTNET_MULTILEVEL_LOOKUP=0
set DOTNET_CLI_TELEMETRY_OPTOUT=1
"%DOTNET%" --info >>"%LOG%" 2>&1
if /i "%~2"=="hot" goto hot
set "BIN=src\Core\bin\Release\%RV%"
set "OUT=dist\Revit%RV%_v%VER%"
set "ZIP=dist\WFAS_Calculations_v%VER%_Revit%RV%.zip"
if exist "%ZIP%" del /q "%ZIP%"
if exist "%BIN%\WFAS.Calculations.Core.dll" del /q "%BIN%\WFAS.Calculations.Core.dll"
if exist "%BIN%\WFAS.Calculations.Core.dll" goto fail
echo Building. Log: "%LOG%"
"%DOTNET%" build src\Core\WFAS.Calculations.Core.csproj -c Release -p:RevitVersion=%RV% --no-incremental >>"%LOG%" 2>&1
if errorlevel 1 goto fail
if not exist "%BIN%\WFAS.Calculations.Core.dll" goto fail
"%DOTNET%" build src\Loader\WFAS.Calculations.Loader.csproj -c Release -p:RevitVersion=%RV% --no-incremental >>"%LOG%" 2>&1
if errorlevel 1 goto fail
if exist "%OUT%" rmdir /s /q "%OUT%"
if exist "%OUT%" goto fail
mkdir "%OUT%\WFAS_Calculations" || goto fail
copy /y "%BIN%\WFAS.Calculations.Core.dll" "%OUT%\WFAS_Calculations\" >nul || goto fail
copy /y "src\Loader\bin\Release\%RV%\WFAS.Calculations.Loader.dll" "%OUT%\WFAS_Calculations\" >nul || goto fail
copy /y "WFAS_Calculations.addin" "%OUT%\" >nul || goto fail
copy /y "tools\install.bat" "%OUT%\INSTALL.bat" >nul || goto fail
>"%OUT%\revit_version.txt" echo %RV%
tar.exe -a -cf "%ZIP%" -C "%OUT%" WFAS_Calculations WFAS_Calculations.addin INSTALL.bat revit_version.txt >>"%LOG%" 2>&1
if errorlevel 1 goto fail
echo Package ready: "%ZIP%"
if /i "%~2"=="package" goto success
choice /c YN /m "Install now (close Revit first)"
if errorlevel 2 goto success
if not errorlevel 1 goto fail
call "%OUT%\INSTALL.bat" nopause
if errorlevel 1 goto fail
:success
set "RC=0"
goto finish
:hot
set "ID=b%RANDOM%_%RANDOM%_%RANDOM%"
set "REL=%LOCALAPPDATA%\WFAS_Calculations\releases\%RV%\%ID%"
if exist "%REL%" goto fail
mkdir "%REL%" || goto fail
"%DOTNET%" build src\Core\WFAS.Calculations.Core.csproj -c Release -p:RevitVersion=%RV% -p:BuildId=%ID% -o "%REL%" --no-incremental >>"%LOG%" 2>&1
if errorlevel 1 goto fail
if not exist "%REL%\WFAS.Calculations.Core.%ID%.dll" goto fail
>"%REL%\ready.txt" echo %VER%
echo Hot build ready: "%REL%"
goto success
:fail
echo BUILD OR INSTALL FAILED. See "%LOG%"
if exist "%LOG%" type "%LOG%"
set "RC=1"
:finish
popd
if /i not "%~2"=="package" pause
exit /b %RC%
:early
echo Cannot access source directory.
pause
exit /b 1
:checksdk
if not exist "%DOTNET%" exit /b 1
if "%MAJOR%"=="10" goto check10
"%DOTNET%" --list-sdks 2>nul | findstr /r "^[89]\. ^1[0-9]\." >nul
exit /b %errorlevel%
:check10
"%DOTNET%" --list-sdks 2>nul | findstr /r "^1[0-9]\." >nul
exit /b %errorlevel%