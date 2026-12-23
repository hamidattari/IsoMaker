@echo off
rem Removes the IsoMaker right-click menu entry for this account.
setlocal
set HERE=%~dp0
"%HERE%IsoMaker.exe" --uninstall
pause