@echo off
title Join S&box Cinema Local Test Host
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\join-cinema-host.ps1" %*
if errorlevel 1 (
  echo.
  echo Could not join. Read the message above.
  pause
  exit /b 1
)
timeout /t 3 /nobreak >nul
