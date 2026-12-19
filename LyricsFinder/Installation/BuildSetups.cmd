@echo off

rem ----------------------------------------------------------------------
rem Compile both LyricsFinder setup programs from Setup.iss into Output\:
rem   LyricsFinderPluginSetup.exe and LyricsFinderStandaloneSetup.exe
rem
rem Usage:
rem   BuildSetups.cmd                unsigned (called by the Installation post-build event)
rem   BuildSetups.cmd <thumbprint>   signed with the code signing certificate that has this
rem                                  SHA-1 thumbprint; SimplySign Desktop must be running
rem
rem Everything is also written to BuildSetups.log next to this script; not in Output\, as
rem Installation.exe packs that folder into the zip files. On failure the window waits for a key,
rem but only when it was opened for this script, e.g. by a double-click: a post-build event or a
rem Command Prompt must not wait, and keeps its own output.
rem ----------------------------------------------------------------------

:environment
setlocal
set _my_dir=%~dp0
set _my_name=%~n0
set _iscc=D:\Program Files (x86)\Inno Setup 6\ISCC.exe
set _signtool=C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe
set _timestamp=http://time.certum.pl
set _sign=
set _log=%_my_dir%%_my_name%.log
set _iscc_log=%_my_dir%%_my_name%.iscc.log
pushd "%_my_dir%"

echo %_my_name% %* - %date% %time%> "%_log%"

if not exist "%_iscc%" goto :no_iscc
if "%~1" equ "" goto :compile
if not exist "%_signtool%" goto :no_signtool
rem $q is Inno Setup's placeholder for a quote, $f for the file to sign
set _sign=/DSign "/Scertum=$q%_signtool%$q sign /sha1 %~1 /fd sha256 /tr %_timestamp% /td sha256 $f"

:compile
if exist Output\*.exe del /q Output\*.exe
call :iscc Plugin || goto :failed
call :iscc Standalone || goto :failed
call :say %_my_name% succeeded. Log: %_log%
popd
exit /b 0

:no_iscc
call :say %_my_name%: Inno Setup compiler not found: "%_iscc%"
goto :failed

:no_signtool
call :say %_my_name%: signtool not found: "%_signtool%"
goto :failed

:failed
call :say %_my_name% FAILED! Log: %_log%
popd
echo %cmdcmdline% | find /i "%~nx0" > nul && pause
exit /b 1

rem Compiles the setup of product %1. ISCC has no log option: its output goes to a file of its own,
rem then to the screen and the log
:iscc
"%_iscc%" %_sign% /DProduct=%1 Setup.iss > "%_iscc_log%" 2>&1
set _rc=%errorlevel%
type "%_iscc_log%"
type "%_iscc_log%" >> "%_log%"
del "%_iscc_log%"
exit /b %_rc%

rem Writes a line to the screen and to the log
:say
echo %*
echo %*>> "%_log%"
exit /b 0
