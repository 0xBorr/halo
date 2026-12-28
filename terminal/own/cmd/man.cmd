@echo off
setlocal
if "%~1"=="" (
  echo What manual page do you want? For example: man grep
  exit /b 1
)
if defined HALO_GIT if exist "%HALO_GIT%\%~1.exe" (
  "%HALO_GIT%\%~1.exe" --help 2>&1 | "%HALO_GIT%\less.exe" -FX
  exit /b 0
)
if /i "%~1"=="git" (
  git help
  exit /b 0
)
help %1
exit /b 0
