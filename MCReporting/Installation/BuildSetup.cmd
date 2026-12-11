@echo off

rem ----------------------------------------------------------------------
rem Builds MCReporting.sln in Release and compiles Output\MCReportingSetup.exe from MCReporting.iss.
rem The workbook is packaged from a copy in Output\Staging, so the committed one stays unsigned.
rem
rem Usage:
rem   BuildSetup.cmd                unsigned
rem   BuildSetup.cmd <thumbprint>   the workbook's VBA project, the two add-ins, the setup and its
rem                                 uninstaller signed with the code signing certificate that has
rem                                 this SHA-1 thumbprint; SimplySign Desktop must be running, and
rem                                 the Office SIP (msosipx.dll) registered - see ReadMe - Release.txt
rem
rem Everything is also written to Output\BuildSetup.log. On failure the window waits for a key,
rem so the error can be read even when the script was started by a double-click.
rem ----------------------------------------------------------------------

:environment
setlocal
set _my_dir=%~dp0
set _my_name=%~n0
set _iscc=D:\Program Files (x86)\Inno Setup 6\ISCC.exe
set _signtool=C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe
set _timestamp=http://time.certum.pl
set _sign=
set _thumbprint=%~1
set _workbook=%~dp0Output\Staging\MCReporting.xlsm
set _log=%_my_dir%Output\%_my_name%.log
set _iscc_log=%_my_dir%Output\%_my_name%.iscc.log
pushd "%_my_dir%"

if not exist Output mkdir Output
echo %_my_name% %* - %date% %time%> "%_log%"

if not exist "%_iscc%" goto :no_iscc
if "%~1" equ "" goto :build
if not exist "%_signtool%" goto :no_signtool
rem $q is Inno Setup's placeholder for a quote, $f for the file to sign
set _sign=/DSign "/Scertum=$q%_signtool%$q sign /sha1 %~1 /fd sha256 /tr %_timestamp% /td sha256 $f"

:build
rem Excel keeps a loaded add-in open, and the build cannot replace it then. Opening each file for
rem appending, without writing, fails exactly when it is locked.
for %%f in ("..\MCReporting.AddIn\bin\Release\net48\*.xll" "..\MCReporting.AddIn\bin\Release\net48\publish\*.xll") do (
    2>nul (>>"%%~f" call ) || (set _locked=%%~f& goto :locked)
)

rem The console shows the build as it runs; the file logger appends the same to the log
MSBuild.exe ..\..\MCReporting.sln -nologo -v:m -m -restore -t:Build -p:Configuration=Release "-flp:logfile=%_log%;append;verbosity=minimal" || goto :failed

:stage
if not exist Output\Staging mkdir Output\Staging
copy /y ..\MCReporting.xlsm "%_workbook%" > nul || goto :failed
if "%_thumbprint%" equ "" goto :compile
rem Three signatures, each verified: legacy, agile and V3, so every Office version can validate one.
rem Each signtool run on a signed file adds the next; see readme.txt of the Office SIPs.
call :say Signing the VBA project of the workbook
for %%n in (1 2 3) do (
    "%_signtool%" sign /sha1 %_thumbprint% /fd sha256 /tr %_timestamp% /td sha256 "%_workbook%" >> "%_log%" 2>&1 || goto :vba_failed
    "%_signtool%" verify /pa "%_workbook%" >> "%_log%" 2>&1 || goto :vba_failed
)

:compile
if exist Output\*.exe del /q Output\*.exe
rem ISCC has no log option: its output goes to a file of its own, then to the screen and the log
"%_iscc%" %_sign% MCReporting.iss > "%_iscc_log%" 2>&1
set _rc=%errorlevel%
type "%_iscc_log%"
type "%_iscc_log%" >> "%_log%"
del "%_iscc_log%"
if %_rc% neq 0 goto :failed
call :say %_my_name% succeeded. Log: %_log%
popd
exit /b 0

:locked
call :say %_my_name%: "%_locked%" is in use. Close Excel first, then run %_my_name% again.
goto :failed

:vba_failed
call :say %_my_name%: signing the workbook's VBA project failed. Is SimplySign logged in, and the Office SIP (msosipx.dll) registered?
goto :failed

:no_iscc
call :say %_my_name%: Inno Setup compiler not found: "%_iscc%"
goto :failed

:no_signtool
call :say %_my_name%: signtool not found: "%_signtool%"
goto :failed

:failed
call :say %_my_name% FAILED! Log: %_log%
popd
pause
exit /b 1

rem Writes a line to the screen and to the log
:say
echo %*
echo %*>> "%_log%"
exit /b 0
