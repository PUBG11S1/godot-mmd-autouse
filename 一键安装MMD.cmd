@echo off
setlocal DisableDelayedExpansion
echo Godot MMD - Windows drag installer
echo Close the target project's Godot editor before installing.
echo Drop ONE project folder or project.godot onto this file.
echo.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\install-mmd.ps1" %*
set "MMD_INSTALL_EXIT=%ERRORLEVEL%"
echo.
if "%MMD_INSTALL_EXIT%"=="0" (echo Installation complete. Reopen the project with Godot .NET.) else (echo Installation failed. Read the message and install.log above.)
pause
exit /b %MMD_INSTALL_EXIT%
