@echo off
rem Double-cliquer pour lancer la demonstration locale.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0demarrer-demo.ps1" %*
pause
