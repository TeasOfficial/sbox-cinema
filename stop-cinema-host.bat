@echo off
title Stop S&box Cinema Local Test Host
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\stop-cinema-host.ps1"
echo.
pause
