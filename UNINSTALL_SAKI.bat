@echo off
setlocal EnableExtensions DisableDelayedExpansion
title SAKI - Absolute CINEMA! - Uninstall
cls
echo.
echo             /\_/\
echo            ( o.o )
echo             ^> ^ ^<
echo.
echo    SAKI - Swiss Army Knife of Images
echo          Absolute CINEMA! 1.0
echo    ----------------------------------
echo.
echo Do you want to uninstall SAKI for the current Windows user?
echo.
echo This will remove SAKI from the Windows context menu.
echo All files, photos and libraries will be kept.
echo.
set "SAKI_EXE=%~dp0SAKI-1.0-Absolute_Cinema.exe"
if not exist "%SAKI_EXE%" goto missing
choice /C YN /N /M "[Y] YES    [N] NO: "
if errorlevel 3 goto choiceerror
if errorlevel 2 goto cancelled
if not errorlevel 1 goto cancelled

echo.
echo Running the SAKI uninstaller...
start "" /wait /d "%~dp0." "%SAKI_EXE%" -uninstall
if errorlevel 1 goto failed
exit /b 0

:cancelled
echo.
echo Uninstallation cancelled.
exit /b 0

:missing
echo.
echo ERROR: SAKI-1.0-Absolute_Cinema.exe was not found.
echo Place this BAT file next to the SAKI executable.
pause
exit /b 1

:choiceerror
echo.
echo ERROR: Could not read your choice. No changes were made.
pause
exit /b 1

:failed
echo.
echo ERROR: The SAKI uninstaller returned an error.
pause
exit /b 1
