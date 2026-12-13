@echo off
rem Double-click this file to start the SANAD AI server. Keep the window open while playing.
set "BACKEND=%~dp0\03_AIBackend"
cd /d "%BACKEND%"
powershell -NoProfile -ExecutionPolicy Bypass -File "%BACKEND%\run.ps1"
pause
