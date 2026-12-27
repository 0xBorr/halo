@set "HALO_E=%errorlevel%" & setlocal EnableExtensions EnableDelayedExpansion
@rem Rebuilds the prompt for the current folder, home shown as ~, and keeps errorlevel as it was.
@set "h=!USERPROFILE:\=/!" & set "p=|!CD:\=/!/"
@set "p=!p:|%h%/=|~/!"
@set "p=!p:~1,-1!"
@set "p=!p:$=$$!"
@for /f "delims=" %%Q in (""!p!"") do @endlocal & set "PROMPT=$E]9;9;$P$E\$E]0;%%~Q$E\$E[38;2;168;196;255m%HALO_USER%@halo$E[0m $E[1;38;2;242;244;248m%%~Q$E[0m $E[38;2;255;178;140m%HALO_ARROW%$E[0m "
@exit /b %HALO_E%
