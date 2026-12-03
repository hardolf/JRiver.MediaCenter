@echo off

rem ----------------------------------------------------------------------
rem Compile both LyricsFinder setup programs from Setup.iss into Output\:
rem   LyricsFinderPluginSetup.exe and LyricsFinderStandaloneSetup.exe
rem
rem Usage:
rem   BuildSetups.cmd                unsigned (called by the Installation post-build event)
rem   BuildSetups.cmd <thumbprint>   signed with the code signing certificate that has this
rem                                  SHA-1 thumbprint; SimplySign Desktop must be running
rem ----------------------------------------------------------------------

:environment
setlocal
set _my_dir=%~dp0
set _my_name=%~n0
set _iscc=D:\Program Files (x86)\Inno Setup 6\ISCC.exe
set _signtool=C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe
set _timestamp=http://time.certum.pl
set _sign=
pushd "%_my_dir%"

if not exist "%_iscc%" goto :no_iscc
if "%~1" equ "" goto :compile
if not exist "%_signtool%" goto :no_signtool
rem $q is Inno Setup's placeholder for a quote, $f for the file to sign
set _sign=/DSign "/Scertum=$q%_signtool%$q sign /sha1 %~1 /fd sha256 /tr %_timestamp% /td sha256 $f"

:compile
if exist Output\*.exe del /q Output\*.exe
"%_iscc%" %_sign% /DProduct=Plugin Setup.iss || goto :failed
"%_iscc%" %_sign% /DProduct=Standalone Setup.iss || goto :failed
echo %_my_name% succeeded.
popd
exit /b 0

:no_iscc
echo %_my_name%: Inno Setup compiler not found: "%_iscc%"
goto :failed

:no_signtool
echo %_my_name%: signtool not found: "%_signtool%"
goto :failed

:failed
echo %_my_name% FAILED!
popd
exit /b 1
