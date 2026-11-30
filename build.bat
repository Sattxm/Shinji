@echo off
rem SPDX-License-Identifier: GPL-2.0-or-later
rem Shinji: builds the Windows installer (releases\Shinji-Setup.exe) on this PC. Double-click this file.
rem Needs Windows 10 (2004 or newer) or 11, 64-bit, an internet connection and about 15 GB free.
rem Everything it needs is downloaded into .build-tools\ (see tools\build-windows.ps1).
rem Options: build.bat -Tools ^<folder^>   use FFmpeg/RIFE/Real-ESRGAN from a folder of your own
rem          build.bat -CI               no questions, no pause (build machines)
setlocal
cd /d "%~dp0"
set "NOPAUSE="
echo.%* | findstr /i /c:"-CI" >nul && set "NOPAUSE=1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\build-windows.ps1" %*
set "CODE=%ERRORLEVEL%"
echo.
if not "%CODE%"=="0" echo The build stopped. The reason is in the red text above.
if not defined NOPAUSE pause
exit /b %CODE%
