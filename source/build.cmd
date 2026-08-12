@echo off
rem Rebuild everything from source.
rem Run from the "source" folder.
chcp 65001 >nul
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
echo === AutoUnlock.exe ===
"%CSC%" /nologo /platform:x86 /optimize /r:"..\bin\SAM.API.dll" /out:"..\bin\AutoUnlock.exe" /t:exe AutoUnlock.cs
echo === UnlockerGUI.exe ===
"%CSC%" /nologo /platform:x86 /optimize /win32icon:unlocker.ico /resource:unlocker.ico /out:"..\bin\UnlockerGUI.exe" /t:winexe UnlockerGUI.cs
echo === 1-Run.exe ===
"%CSC%" /nologo /platform:x86 /optimize /win32icon:unlocker.ico /r:System.Windows.Forms.dll /out:"..\1-Run.exe" /t:winexe Launcher.cs
echo Done.
pause
