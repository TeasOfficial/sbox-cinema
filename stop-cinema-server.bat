@echo off
title Stop S&box Cinema Test Server
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\stop-cinema-server.ps1"
echo.
pause
