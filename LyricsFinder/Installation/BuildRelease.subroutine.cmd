@echo off
echo.

rem ----------------------------------------
rem Prepare the LyricsFinder release package
rem Subroutine - do not call directly
rem ----------------------------------------

:environment
setlocal
set _my_dir=%~dp0
set _my_name=%~n0
set _exit_code=0
rem The logs lie next to this script, not in Output\, which is packed into the zip files; each run overwrites them
set _log=%_my_dir%BuildRelease.log
set _warnings_log=%_my_dir%BuildRelease.warnings.log
set _cmd=MSBuild.exe ..\..\LyricsFinder.sln -restore -property:Configuration=Release -t:Clean,Build -fl1 "-flp1:LogFile=%_log%;Verbosity=normal;Encoding=UTF-8" -fl2 "-flp2:LogFile=%_warnings_log%;WarningsOnly;ErrorsOnly;Encoding=UTF-8"
set _vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe
set _vs_net_var=
echo.

:find_vs
rem VS 2026 and later install to a version-number folder (e.g. "18"), so ask vswhere instead of guessing paths.
rem Prerelease (Insiders/Preview) installations are skipped, as vswhere does without -prerelease.
if not exist "%_vswhere%" goto :no_vs
for /f "usebackq delims=" %%p in (`"%_vswhere%" -latest -products * -requires Microsoft.Component.MSBuild -property installationPath`) do set _vs_net_var=%%p\Common7\Tools\VsDevCmd.bat
if not exist "%_vs_net_var%" goto :no_vs
echo Using "%_vs_net_var%"

:run
pushd "%_my_dir%"
call "%_vs_net_var%"
call :execute

:end
rem endlocal is not used
echo.
if %_exit_code% equ 0 (
    echo %_my_name% succeeded.
) else (
    echo %_my_name% FAILED!
)
echo The build log is "%_log%",
echo its warnings and errors alone are in "%_warnings_log%".
echo.
popd
pause
exit /b %_exit_code%


rem ***********************
rem ***** Subroutines *****
rem ***********************

rem -----------------------
:execute
rem -----------------------
echo.
echo %_cmd%
%_cmd%
set _exit_code=%ERRORLEVEL%
exit /b %_exit_code%
rem -----------------------


rem -----------------------
:no_vs
rem -----------------------
echo.
echo Microsoft Visual Studio with MSBuild not found on this machine!
set _exit_code=1
goto :end
rem -----------------------
