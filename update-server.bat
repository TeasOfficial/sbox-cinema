@echo off
title Update S&box Dedicated Server
cd /d "%~dp0"
steamcmd\steamcmd.exe +force_install_dir "%~dp0sbox dedicated server" +login anonymous +app_update 1892930 validate +quit
echo.
pause
