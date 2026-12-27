@echo off
rem Halo's command prompt, for this one window. Started by Halo with /k; nothing is added to cmd itself.
set "HALO_DIR=%~dp0"
set "HALO_USER=%USERNAME%"
set "HALO_ARROW=>"
set "HALO_GIT="
if exist "%ProgramFiles%\Git\usr\bin\ls.exe" set "HALO_GIT=%ProgramFiles%\Git\usr\bin"
if not defined HALO_GIT if exist "%LOCALAPPDATA%\Programs\Git\usr\bin\ls.exe" set "HALO_GIT=%LOCALAPPDATA%\Programs\Git\usr\bin"
where /q halo.cmd || if exist "%LOCALAPPDATA%\Programs\Halo\bin\halo.cmd" set "PATH=%PATH%;%LOCALAPPDATA%\Programs\Halo\bin"
if defined HALO_GIT ("%SystemRoot%\System32\doskey.exe" /macrofile="%HALO_DIR%macros-git.txt") else ("%SystemRoot%\System32\doskey.exe" /macrofile="%HALO_DIR%macros-basic.txt")
title Halo
cls
type "%HALO_DIR%banner-cmd.txt" 2>nul
call "%HALO_DIR%sync.cmd"
