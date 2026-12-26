@echo off
echo.

:environment
setlocal
set _my_dir=%~dp0
set _my_name=%~n0
set _exit_code=0
set _out_file=BuildRelease.txt
pushd "%_my_dir%"

:build
set _cmd=call BuildRelease.cmd
echo.
echo %_cmd%...
%_cmd%
rem set _exit_code=%errorlevel%

:prompt
echo.
echo Waiting for the build completion before installation...

:wait
sleep 1
if exist %_out_file% goto :wait

echo.
:install_question
rem choice answers on the first key press, without Enter; its errorlevel is the position of the key in /c
choice /c PSBQ /n /m "Install LyricsFinder: (P)lug-in, (S)tandalone, (B)oth or (Q)uit without installation? "
if errorlevel 4 goto :end
if errorlevel 3 (set _yesno=b& goto :install_plugin)
if errorlevel 2 (set _yesno=s& goto :install_standalone)
if errorlevel 1 (set _yesno=p& goto :install_plugin)
goto :install_question

:install_plugin
set _cmd=Output\LyricsFinderPluginSetup.exe
echo.
echo %_cmd%...
%_cmd%
if errorlevel 1 goto :error
if /i "%_yesno:~0,1%" neq "b" goto :installed

:install_standalone
set _cmd=Output\LyricsFinderStandaloneSetup.exe
echo.
echo %_cmd%...
%_cmd%
if errorlevel 1 goto :error

:installed
echo.
echo LyricsFinder installation succeeded, closing...
goto :end

:error
echo.
echo LyricsFinder installation FAILED!
echo.
pause
goto :end

:end
rem endlocal is not used
echo.
rem if %_exit_code% equ 0 (
rem     echo %_my_name% succeeded.
rem ) else (
rem     echo %_my_name% FAILED!
rem )
rem echo.
popd
rem pause
rem exit /b %_exit_code%
