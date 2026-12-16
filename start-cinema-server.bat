@echo off
title Start S&box Cinema Test Server
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start-cinema-server.ps1"
echo.
pause
