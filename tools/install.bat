@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "ROOT=%~dp0"
set "RV="
set /p RV=<"%ROOT%revit_version.txt"
if not "%RV%"=="2024" if not "%RV%"=="2025" if not "%RV%"=="2026" if not "%RV%"=="2027" goto fail
set "DEST=%APPDATA%\Autodesk\Revit\Addins\%RV%"
set "PD=%DEST%\WFAS_Calculations"
set "DLL=WFAS.Calculations.Core.dll"
set "MAN=WFAS_Calculations.addin"
if not exist "%ROOT%WFAS_Calculations\%DLL%" goto fail
if not exist "%ROOT%%MAN%" goto fail
if not exist "%ROOT%WFAS_Calculations\WFAS.Calculations.Loader.dll" goto fail
set "TASK=%TEMP%\wfas_tasks_%RANDOM%.txt"
tasklist /fi "imagename eq Revit.exe" /fo csv /nh >"%TASK%" 2>nul
if errorlevel 1 goto fail
find /i "Revit.exe" "%TASK%" >nul
set "TRC=%errorlevel%"
del /q "%TASK%"
if not "%TRC%"=="1" goto fail
set "BACK=%LOCALAPPDATA%\WFAS_Calculations\backups\%RV%\%RANDOM%_%RANDOM%"
mkdir "%BACK%" || goto fail
if exist "%PD%\%DLL%" copy /y "%PD%\%DLL%" "%BACK%\" >nul || goto fail
if exist "%PD%\WFAS.Calculations.Loader.dll" copy /y "%PD%\WFAS.Calculations.Loader.dll" "%BACK%\" >nul || goto fail
if exist "%DEST%\%MAN%" copy /y "%DEST%\%MAN%" "%BACK%\" >nul || goto fail
if not exist "%PD%" mkdir "%PD%" || goto fail
copy /y "%ROOT%WFAS_Calculations\%DLL%" "%PD%\" >nul || goto restore
copy /y "%ROOT%WFAS_Calculations\WFAS.Calculations.Loader.dll" "%PD%\" >nul || goto restore
copy /y "%ROOT%%MAN%" "%DEST%\%MAN%" >nul || goto restore
echo Installed for Revit %RV%. Backup: "%BACK%"
set "RC=0"
goto finish
:restore
if exist "%BACK%\WFAS.Calculations.Loader.dll" (copy /y "%BACK%\WFAS.Calculations.Loader.dll" "%PD%\" >nul) else (del /q "%PD%\WFAS.Calculations.Loader.dll" 2>nul)
if exist "%BACK%\%DLL%" (copy /y "%BACK%\%DLL%" "%PD%\" >nul) else (del /q "%PD%\%DLL%" 2>nul)
if exist "%BACK%\%MAN%" (copy /y "%BACK%\%MAN%" "%DEST%\" >nul) else (del /q "%DEST%\%MAN%" 2>nul)
echo Installation failed. Check backup before starting Revit: "%BACK%"
:fail
echo Installation failed. Close all Revit windows and check permissions and package files.
set "RC=1"
:finish
if /i not "%~1"=="nopause" pause
exit /b %RC%