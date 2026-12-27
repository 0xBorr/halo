@echo off
rem cd with Linux habits: nothing = home, ~, ~/x, -, and forward slashes. No setlocal: it would undo the cd.
set "HALO_WAS=%CD%"
if "%~1"=="" (
  cd /d "%USERPROFILE%"
  goto moved
)
if "%~1"=="/?" (
  cd /?
  exit /b 0
)
if "%~1"=="-" (
  if not defined HALO_OLD (
    echo cd: no previous folder
    goto failed
  )
  cd /d "%HALO_OLD%" && goto moved
  goto failed
)
if /i "%~1"=="/d" (
  cd %*
  if errorlevel 1 goto failed
  goto moved
)
set HALO_T=%*
set "HALO_T=%HALO_T:"=%"
set "HALO_T=%HALO_T:/=\%"
if "%HALO_T%"=="~" set "HALO_T=%USERPROFILE%"
if "%HALO_T:~0,2%"=="~\" set "HALO_T=%USERPROFILE%%HALO_T:~1%"
cd /d "%HALO_T%" && goto moved
:failed
set "HALO_T=" & set "HALO_WAS="
call "%~dp0sync.cmd"
exit /b 1
:moved
set "HALO_OLD=%HALO_WAS%"
set "HALO_T=" & set "HALO_WAS="
call "%~dp0sync.cmd"
exit /b 0
