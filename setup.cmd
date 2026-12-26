@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -Command "& '.\components.ps1'"
pause
