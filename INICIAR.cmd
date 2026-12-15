@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0Supla_Papito_SP.ps1"
if errorlevel 1 pause
endlocal
