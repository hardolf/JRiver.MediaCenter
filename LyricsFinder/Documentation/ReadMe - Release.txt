How to build, sign and publish a LyricsFinder release on GitHub.
This file is for the maintainer; it is not installed with LyricsFinder.

All paths are relative to the repository root unless stated otherwise.
Steps marked (manual) cannot be automated, because code signing needs the Certum SimplySign
Desktop app and a login confirmed on the phone.


Prerequisites
-------------
- Microsoft Visual Studio 2026 or newer (found by BuildRelease.subroutine.cmd via vswhere).
- Inno Setup Compiler 6.7 or newer, installed in "D:\Program Files (x86)\Inno Setup 6"
  (the path is hard-coded in the post-build event of LyricsFinder\Installation\Installation.csproj).
- Windows SDK signtool.exe, e.g. "C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe".
- Certum "Open Source Code Signing in the Cloud" certificate and the SimplySign Desktop app.
  The private key stays in Certum's cloud; nothing about the certificate is stored in the repository.
- GitHub CLI (gh), logged in, for creating the release.


1. Before the release
---------------------
1a. All changes for the version are committed and pushed.
1b. The version number is set in LyricsFinder\Installation\Properties\SharedAssemblyInfo.cs
    (AssemblyVersion and AssemblyFileVersion). Setup.iss reads version and copyright from the built
    LyricsFinderCore.dll, so nothing else has to be changed.
1c. ReleaseNotes.html (repository root), in the block of the new version:
    - Replace "Not released yet" with the release month and year.
    - Check the intro text and the "Known issues" list.


2. Release build
----------------
2a. Run LyricsFinder\Installation\BuildRelease.cmd (it elevates itself).
    It runs MSBuild Clean,Build on LyricsFinder.sln in the Release configuration. The post-build event
    of the Installation project then runs ISCC and Installation.exe.
2b. Result, all UNSIGNED at this point:
    - LyricsFinder\Installation\Build\...                      the files to be installed
    - LyricsFinder\Installation\Output\Setup.exe               the setup program
    - LyricsFinder\Installation\Release\Setup.<version>.zip
    - LyricsFinder\Installation\Release\LyricsFinderFiles.<version>.zip


3. Code signing (manual)
------------------------
3a. Start SimplySign Desktop and log in, confirming on the phone. The certificate then appears in the
    Windows certificate store.
3b. Find the certificate thumbprint (PowerShell):
        Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert
3c. In a Command Prompt, in LyricsFinder\Installation, compile Setup.iss again with signing on
    ($q is Inno Setup's placeholder for a quote, $f for the file to sign):

        "D:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DSign "/Scertum=$qC:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe$q sign /sha1 <thumbprint> /fd sha256 /tr http://time.certum.pl /td sha256 $f" Setup.iss

    This signs, with an RFC 3161 timestamp so the signatures outlive the certificate:
    - our own binaries IN PLACE in LyricsFinder\Installation\Build (LyricsFinder*.dll, LyricsFinderExe.exe,
      McWsProxy.dll, Utility.dll, MessageInspection.dll, *Service.dll);
    - the uninstaller and Output\Setup.exe.
    Third-party DLLs (log4net, Newtonsoft.Json, HtmlAgilityPack, resource DLLs) are NOT signed.
3d. Verify the signatures:
        signtool verify /pa /v Output\Setup.exe
        signtool verify /pa /v Build\Plugin\LyricsFinderCore.dll
        signtool verify /pa /v Build\Standalone\LyricsFinderExe.exe
    or in Explorer: right-click > Properties > Digital Signatures.


4. Repackage the zip files
--------------------------
4a. Run Installation.exe from LyricsFinder\Installation\bin\Release (it uses relative paths, so it must
    be started from that folder).
4b. Only now do Release\Setup.<version>.zip and Release\LyricsFinderFiles.<version>.zip contain the
    signed files. Skipping this step publishes the unsigned zip files from step 2.


5. Smoke test
-------------
5a. Install from the signed Setup.exe:
    - Full installation (plug-in and stand-alone) into the 64-bit Media Center.
    - Stand-alone only; no MessageInspection.dll must appear in the root of the drive.
5b. Restart Media Center after installing - it only reads its plug-ins at start-up.
5c. The plug-in is found in Media Center under
        Tools > Options > Services > Interface Plug-ins > Manage interface plug-ins...
    "Show" is greyed out when the plug-in is already shown.
5d. Check that "Apps & features" shows the new version, and that a lyric search works in both the
    plug-in and the stand-alone program.
5e. 32-bit Media Center installation is not tested (the release notes say so).


6. VirusTotal
-------------
6a. Upload the SIGNED Setup.exe to https://www.virustotal.com before publishing the release.
6b. Compare with the previous release. Baseline (unsigned 1.3.6): clean in Microsoft, Symantec and
    Malwarebytes; only Arctic Wolf ("Unsafe", ML) and VBA32 ("TScope.Trojan.MSIL") flagged it.


7. Tag and GitHub release
-------------------------
7a. The tag must be "v<version>", e.g. v1.4.0. Installation\Program.cs builds download URLs from it.
7b. Create the release "LyricsFinder v<version>" with these three assets:
        LyricsFinder\Installation\Release\Setup.<version>.zip
        LyricsFinder\Installation\Release\LyricsFinderFiles.<version>.zip
        ReleaseNotes.html
    e.g.:
        gh release create v<version> --title "LyricsFinder v<version>" --notes "<summary>" ^
            "LyricsFinder\Installation\Release\Setup.<version>.zip" ^
            "LyricsFinder\Installation\Release\LyricsFinderFiles.<version>.zip" ^
            "ReleaseNotes.html"
    The tag and the release are public at once.


8. After the release
--------------------
8a. Copy the release files to LyricsFinder\Installation\ReleaseArchive\v<version>, as for earlier versions.
8b. Update the LyricsFinder wiki if it mentions a version:
    https://github.com/hardolf/JRiver.MediaCenter/wiki/LyricsFinder
8c. Start the next version: raise the version in SharedAssemblyInfo.cs and add a "Not released yet"
    block at the top of the version history in ReleaseNotes.html.
