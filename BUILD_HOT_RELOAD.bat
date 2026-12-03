@echo off
setlocal
choice /c 4567 /m "Revit year: 4=2024 5=2025 6=2026 7=2027"
if errorlevel 255 exit /b 1
if errorlevel 4 goto y7
if errorlevel 3 goto y6
if errorlevel 2 goto y5
if errorlevel 1 goto y4
exit /b 1
:y7
call "%~dp0BUILD_COMMON.cmd" 2027 hot
exit /b %errorlevel%
:y6
call "%~dp0BUILD_COMMON.cmd" 2026 hot
exit /b %errorlevel%
:y5
call "%~dp0BUILD_COMMON.cmd" 2025 hot
exit /b %errorlevel%
:y4
call "%~dp0BUILD_COMMON.cmd" 2024 hot
exit /b %errorlevel%
