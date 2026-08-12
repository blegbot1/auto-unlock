@echo off
chcp 65001 >nul
title SAM - Show games (no changes)
cd /d "%~dp0"
echo ==========================================
echo   Game list (dry run, nothing is changed)
echo ==========================================
echo.
"%~dp0AutoUnlock.exe" list %*
echo.
echo Finished. Press any key to close...
pause >nul
