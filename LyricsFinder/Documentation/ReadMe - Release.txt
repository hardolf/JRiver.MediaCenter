How to build, sign and publish a LyricsFinder release on GitHub.
This file is for the maintainer; it is not installed with LyricsFinder.

All paths are relative to the repository root unless stated otherwise.
Steps marked (manual) cannot be automated, because code signing needs the Certum SimplySign
Desktop app, logged in with a one-time code from the SimplySign phone app.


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
1c. LyricsFinder\ReleaseNotes.html, in the block of the new version:
    - Replace "Not released yet" with the release month and year.
    - Check the intro text and the "Known issues" list.
    - Keep the Norton line from 5f under "Known issues" unless it is known to be no longer needed.
      The release notes are packed into the zip files, so a change after step 2 means building and
      signing again.
1d. Commit and push these changes: the tag in 7a must point to the commit that was built.


2. Release build
----------------
2a. Run LyricsFinder\Installation\BuildRelease.cmd (it elevates itself).
    It runs MSBuild Clean,Build on LyricsFinder.sln in the Release configuration. The post-build event
    of the Installation project then runs BuildSetups.cmd (ISCC once per product) and Installation.exe.
    The MSBuild output also goes to LyricsFinder\Installation\BuildRelease.log, and its warnings and errors
    alone to BuildRelease.warnings.log; both are overwritten at each run. Read the warnings log after each run.
2b. Result, all UNSIGNED at this point:
    - LyricsFinder\Installation\Build\...                                    the files to be installed
    - LyricsFinder\Installation\Output\LyricsFinderPluginSetup.exe           the plug-in setup
    - LyricsFinder\Installation\Output\LyricsFinderStandaloneSetup.exe       the standalone setup
    - LyricsFinder\Installation\Release\Setup.<version>.zip
    - LyricsFinder\Installation\Release\LyricsFinderFiles.<version>.zip
    Installation.exe deletes every zip file in Release first, also those of earlier versions, which
    are kept in ReleaseArchive (see 8a).


3. Code signing (manual)
------------------------
3a. Start SimplySign Desktop if it is not running, right-click its tray icon and log in with the
    account e-mail address and a one-time code from "Generate code" in the SimplySign phone app.
    Signing itself asks for nothing more. The certificate then appears in the Windows certificate store.
3b. Find the certificate thumbprint (PowerShell):
        Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert
3c. In a Command Prompt, in LyricsFinder\Installation, compile both setups again with signing on:

        BuildSetups.cmd <thumbprint>

    BuildSetups.cmd holds the paths of ISCC and signtool and the timestamp server. It signs, with an
    RFC 3161 timestamp so the signatures outlive the certificate:
    - our own binaries IN PLACE in LyricsFinder\Installation\Build (LyricsFinder*.dll, LyricsFinderExe.exe,
      McWsProxy.dll, Utility.dll, MessageInspection.dll, *Service.dll); files shared by both setups are
      signed in the first compilation and skipped in the second;
    - both uninstallers and both setup programs in Output.
    Third-party DLLs (log4net, Newtonsoft.Json, HtmlAgilityPack, resource DLLs) are NOT signed.
    The output also goes to LyricsFinder\Installation\BuildSetups.log, which is overwritten at each run.
    Started by a double-click, the window waits for a key when it fails.
3d. Verify the signatures:
        signtool verify /pa /v Output\LyricsFinderPluginSetup.exe
        signtool verify /pa /v Output\LyricsFinderStandaloneSetup.exe
        signtool verify /pa /v Build\Plugin\LyricsFinderCore.dll
        signtool verify /pa /v Build\Standalone\LyricsFinderExe.exe
    or in Explorer: right-click > Properties > Digital Signatures.


4. Repackage the zip files
--------------------------
4a. Run Installation.exe from LyricsFinder\Installation\bin\Release (it uses relative paths, so it must
    be started from that folder).
4b. Only now do Release\Setup.<version>.zip and Release\LyricsFinderFiles.<version>.zip contain the
    signed files. Skipping this step publishes the unsigned zip files from step 2.
    A file found in several Build folders is taken from Build\Plugin or Build\Standalone, where 3c signed
    it, not from Build\LyricServices. Check e.g. Utility.dll in LyricsFinderFiles.<version>.zip.


5. Smoke test
-------------
5a. Install from the signed setup programs:
    - Upgrade: with an installation of the previous version present, the settings in Documents\LyricsFinder
      must be kept. An installation of 1.4.0 or later has the same AppId, so the setup installs over it
      without asking; only a 1.3.x installation is offered to be removed first.
      Check that the previous version is really installed first: a development build of the new version
      in its place does not test the upgrade.
    - The plug-in into the 64-bit Media Center, and the standalone program into a folder of your choice.
      Both must appear as separate apps in Settings > Apps > Installed apps.
    - Uninstall each of them on its own; the other one must keep working. After uninstalling the plug-in,
      it is gone from Media Center and MessageInspection.dll is gone from the Media Center folder.
5b. Restart Media Center after installing - it only reads its plug-ins at start-up.
5c. The plug-in is found in Media Center under
        Tools > Options > Services > Interface Plug-ins > Manage interface plug-ins...
    "Show" is greyed out when the plug-in is already shown.
5d. Check that "Installed apps" shows the new version for both, and that a lyric search works in both the
    plug-in and the stand-alone program.
5e. 32-bit Media Center installation is not tested (the release notes say so).
5f. Run the smoke test with the security software switched on. If Setup shows "You must be logged in
    as an administrator" before the UAC prompt (seen with Norton 360 on unknown, newly built files),
    this line must be under "Known issues" in LyricsFinder\ReleaseNotes.html (see 1c):
        With some security products, such as Norton 360, Setup may show "You must be logged in as an
        administrator" before the UAC prompt. Wait until Norton has finished checking Setup: Norton then
        closes this first run itself and starts Setup again, this time normally. Clicking OK also lets the
        installation continue, but Setup then runs in Norton's analysis environment and is closed and
        started again when Norton has approved it.
    Background: Norton CyberCapture runs unknown, newly created programs in its analysis environment
    the first time (a "Norton CyberCapture" label is shown on their windows). There Setup is started without
    administrator rights, and LyricsFinder may fail to write its data folder at the first start (error
    "...mount point which resolves to a volume to which the specified device object is not attached").
    Both are gone from the second start on.
    Waiting avoids the analysis run (Bent, 2026-12-28): when CyberCapture has approved Setup, Norton ends
    the analysis run itself and starts Setup again, now normally with administrator rights.


6. VirusTotal
-------------
6a. Upload both SIGNED setup programs to https://www.virustotal.com before publishing the release.
6b. Compare with the previous release. Baseline (unsigned 1.3.6): clean in Microsoft, Symantec and
    Malwarebytes; only Arctic Wolf ("Unsafe", ML) and VBA32 ("TScope.Trojan.MSIL") flagged it.
6c. Submit to Norton only if it actually blocks or flags a file. After the smoke test in 5f, open
    Norton > Security > History: if it shows only "Info" or "Allowed" entries for our files, e.g.
    CyberCapture's "Clean sample" for the setups and their is-*.tmp loader, there is nothing to submit,
    also when the administrator message from 5f was shown. Otherwise, submit the flagged files as a
    "False positive":
        https://submissions.norton.com/submitsample
    Norton has no separate allowlisting page for publishers; the false positive form is the way to
    get a clean file known to Norton. For 1.4.0 Norton logged only "Clean sample", so nothing was submitted.


7. Tag and GitHub release
-------------------------
From v1.4.0, LyricsFinder is released in its own repository, hardolf/JRiver.MediaCenter-LyricsFinder;
the source stays in hardolf/JRiver.MediaCenter. Never publish any other release in JRiver.MediaCenter:
LyricsFinder 1.3.x asks its releases/latest for updates.
7a. The tag must be "v<version>", e.g. v1.4.0. Installation\Program.cs builds download URLs from it,
    and the update check reads the version from it. Tag the source in JRiver.MediaCenter on the
    commit from 1d. Make it an annotated tag, which records who tagged it and when:
        git tag -a v<version> <commit> -m "LyricsFinder <version>"
        git push origin v<version>
7b. Create the release "LyricsFinder v<version>" in the release repository, tag "v<version>" on its
    main branch, with these three assets:
        LyricsFinder\Installation\Release\Setup.<version>.zip
        LyricsFinder\Installation\Release\LyricsFinderFiles.<version>.zip
        LyricsFinder\ReleaseNotes.html
    Write the release text to a Markdown file first: the "Changes" lines from ReleaseNotes.html, the
    SHA-256 of both zip files and the source tag from 7a. e.g.:
        gh release create v<version> --repo hardolf/JRiver.MediaCenter-LyricsFinder --target main ^
            --title "LyricsFinder v<version>" --notes-file "<release text>.md" ^
            "LyricsFinder\Installation\Release\Setup.<version>.zip" ^
            "LyricsFinder\Installation\Release\LyricsFinderFiles.<version>.zip" ^
            "LyricsFinder\ReleaseNotes.html"
    The name must start with "LyricsFinder v": the update check ignores other releases.
    The tag and the release are public at once.
7c. v1.4.0 only: the bridge release in JRiver.MediaCenter, so 1.3.x clients learn of the update.
    It uses the source tag from 7a, has no assets and stays "Latest" for good:
        gh release create v1.4.0 --repo hardolf/JRiver.MediaCenter --verify-tag --latest ^
            --title "LyricsFinder v1.4.0" ^
            --notes "LyricsFinder has moved. Download v1.4.0 and later from https://github.com/hardolf/JRiver.MediaCenter-LyricsFinder/releases"


8. After the release
--------------------
8a. Copy the release files to LyricsFinder\Installation\ReleaseArchive\v<version>, as for earlier versions.
8b. Update the LyricsFinder wiki if it mentions a version:
    https://github.com/hardolf/JRiver.MediaCenter/wiki/LyricsFinder
8c. Start the next version: raise the version in SharedAssemblyInfo.cs and add a "Not released yet"
    block at the top of the version history in LyricsFinder\ReleaseNotes.html.
