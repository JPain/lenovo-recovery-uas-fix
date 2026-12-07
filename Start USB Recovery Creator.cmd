@echo off
rem Starts Lenovo's USB Recovery Creator with LenovoUasFix loaded, so USB sticks that
rem Windows reports as SCSI (UAS) appear in its list. Lenovo's exe is not modified.
rem https://github.com/JPain/lenovo-recovery-uas-fix
setlocal
set "HERE=%~dp0"
set "EXE=%HERE%USBRecoveryCreator.exe"
if exist "%EXE%" goto found
set "EXE=%USERPROFILE%\Downloads\USBRecoveryCreator.exe"
if exist "%EXE%" goto found
echo Could not find USBRecoveryCreator.exe.
echo Download it from Lenovo and put it in this folder:
echo   %HERE%
pause
exit /b 1

:found
if not exist "%HERE%LenovoUasFix.dll" (echo LenovoUasFix.dll is missing from this folder. & pause & exit /b 1)

rem The tool writes to the USB disk directly, so run it as administrator.
net session >nul 2>&1
if not errorlevel 1 goto run
set "SCRIPT=%~f0"
powershell -NoProfile -Command "Start-Process -Verb RunAs -FilePath $env:ComSpec -ArgumentList '/c', ('\"' + $env:SCRIPT + '\"')"
exit /b

:run
rem Applies to this window and the tool only; nothing is saved system-wide.
set "DOTNET_STARTUP_HOOKS=%HERE%LenovoUasFix.dll"
start "" "%EXE%"
