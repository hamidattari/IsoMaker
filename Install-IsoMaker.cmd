@echo off
rem Adds "Make ISO with IsoMaker" to the Explorer right-click menu for this Windows account.
rem Nothing is installed system-wide and no administrator rights are needed.
rem This script never closes your Explorer windows.
setlocal
set HERE=%~dp0
set EXE=%HERE%IsoMaker.exe

if not exist "%EXE%" (
  echo IsoMaker.exe was not found next to this script.
  echo Keep Install-IsoMaker.cmd and IsoMaker.exe in the same folder.
  pause
  exit /b 1
)

echo Registering the right-click menu...
"%EXE%" --install
if errorlevel 1 (
  echo.
  echo Registration failed. Try right-clicking this file and choosing "Run as administrator".
  pause
  exit /b 1
)

echo.
echo Asking Explorer to reload its menus (no windows are closed)...
"%EXE%" --refresh-shell

echo.
echo Registered for:
"%EXE%" --menu-check
echo.
echo Select several files, right-click them and choose "Make ISO with IsoMaker".
echo They should arrive in ONE window. If the entry is missing from the menu,
echo sign out and back in once, or restart the computer.
echo.
echo To remove it later, run Uninstall-IsoMaker.cmd
pause