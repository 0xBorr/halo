@echo off
rem halo-fetch = the banner; halo-fetch help = list the commands.
if /i "%~1"=="help" "%SystemRoot%\System32\doskey.exe" /macros & exit /b 0
type "%~dp0banner-cmd.txt"
