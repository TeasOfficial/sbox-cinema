@echo off
title Start S&box Cinema Local Test Host
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start-cinema-host.ps1"
if errorlevel 1 (
  echo.
  echo Host startup failed. Read the message above.
)
echo.
pause
