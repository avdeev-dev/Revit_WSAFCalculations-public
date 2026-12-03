@echo off
call "%~dp0BUILD_COMMON.cmd" 2024 %~1
exit /b %errorlevel%