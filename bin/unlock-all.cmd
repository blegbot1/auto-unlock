@echo off
chcp 65001 >nul
title SAM - Unlock all achievements
cd /d "%~dp0"
echo ==========================================
echo   Unlocking ALL achievements in ALL games
echo ==========================================
echo.
"%~dp0AutoUnlock.exe" unlock %*
echo.
echo Finished. Press any key to close...
pause >nul
