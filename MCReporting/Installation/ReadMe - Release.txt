MCReporting release procedure
=============================

All paths are relative to the repository root unless stated otherwise.
Steps marked (manual) cannot be automated, because code signing needs the Certum SimplySign
Desktop app, logged in with a one-time code from the SimplySign phone app.

MCReporting is released in its own repository, hardolf/JRiver.MediaCenter-MCReporting; the source
stays in hardolf/JRiver.MediaCenter. Never publish an MCReporting release in JRiver.MediaCenter:
LyricsFinder 1.3.x asks its releases/latest for updates. Decisions: docs\MCReporting-design.md,
section Distribution.


1. Before the release
---------------------
1a. All changes for the version are committed and pushed.
1b. The version is <Version> in MCReporting\MCReporting.AddIn\MCReporting.AddIn.csproj, and only there.
    The SDK derives the assembly and file versions from it; MCReporting.iss reads it from the built DLL.
1c. MCReporting\ReleaseNotes.html, in the block of the new version:
    - Replace "Not released yet" with the release month and year.
    - Check the intro text and the change list.
1d. The VBA in MCReporting.xlsm matches MCReporting\VBA\ (the workbook is what gets installed),
    and the committed workbook holds no data (the pre-commit hook checks this).
    No Excel work is needed for a release unless the VBA changed: BuildSetup.cmd builds the add-ins
    afresh and packages the committed workbook. If the VBA did change, import it, compile, save and
    commit first; the release build always comes last.


2. Build and sign (manual)
--------------------------
Once per PC: signing the workbook's VBA project needs Microsoft's Office Subject Interface Packages
(https://www.microsoft.com/download/details.aspx?id=56617, the x64 package to match the x64
signtool). Extract it to D:\App\OfficeSIP\ and register the OOXML SIP in an elevated prompt:
    regsvr32 "D:\App\OfficeSIP\msosipx.dll"
vbe7.dll must stay next to it. It needs the VC++ 2010 and 2015+ x64 runtimes.

2a. Start SimplySign Desktop if it is not running, right-click its tray icon and log in with the
    account e-mail address and a one-time code from "Generate code" in the SimplySign phone app.
    Signing itself asks for nothing more. The certificate then appears in the Windows certificate store.
2b. Find the certificate thumbprint (PowerShell):
        Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert
2c. In a Command Prompt, in MCReporting\Installation:

        BuildSetup.cmd <thumbprint>

    It builds MCReporting.sln in Release, copies the workbook to Output\Staging and signs its VBA
    project there three times (legacy, agile and V3 signature), then compiles
    Output\MCReportingSetup.exe, signing both add-ins, the uninstaller and the setup program; all
    with an RFC 3161 timestamp. The committed workbook stays unsigned. Without a thumbprint it builds
    an unsigned setup, for testing.
    Norton's Behavioral Protection may quarantine BuildSetup.cmd (IDP.Generic) for running signtool
    on the workbook several times; the script then stops silently halfway. Restore it from Norton's
    quarantine with an exclusion for its path.
2d. Verify the signatures:
        signtool verify /pa /v Output\MCReportingSetup.exe
        signtool verify /pa Output\Staging\MCReporting.xlsm
    The workbook holds xl\vbaProjectSignature.bin, vbaProjectSignatureAgile.bin and
    vbaProjectSignatureV3.bin; signtool verify checks the newest of them only.


3. Smoke test
-------------
3a. Install from the signed setup: no UAC prompt, files in Documents\MCReporting, a Start menu entry.
3b. Open the workbook from the Start menu: macros run without an "Unblock" step, the add-in loads,
    and Refresh Data reads Media Center. In the VBA editor, Tools > Digital Signature... shows the
    certificate.
3c. Install again over it: the old workbook is kept as MCReporting.<date>.xlsm. With Excel open,
    the setup must ask you to close it.
3d. Uninstall in Settings > Apps > Installed apps: the workbook, the kept MCReporting.<date>.xlsm
    copies and the add-ins are gone; MCReporting.ini and MCReporting.db are left. With Excel open,
    the uninstaller must ask you to close it.


4. VirusTotal
-------------
4a. Upload the SIGNED MCReportingSetup.exe to https://www.virustotal.com before publishing.


5. Tag and GitHub release
-------------------------
5a. First release only: create the release repository on GitHub (SHA-1, public, Issues and Wiki off;
    see docs\MCReporting-design.md) with a README linking back to the source.
5b. Tag the source in JRiver.MediaCenter as "mcreporting-v<version>", so it does not collide with
    LyricsFinder's v<version> tags. Make it an annotated tag, which records who tagged it and when:
        git tag -a mcreporting-v<version> <commit> -m "MCReporting <version>"
        git push origin mcreporting-v<version>
5c. Create the release "MCReporting v<version>" in the release repository, tag "v<version>" on its
    main branch. Write the release text to a Markdown file first: the "Changes" lines from
    ReleaseNotes.html, the download line, the setup's SHA-256 and the source tag from 5b.
        gh release create v<version> --repo hardolf/JRiver.MediaCenter-MCReporting --target main ^
            --title "MCReporting v<version>" --notes-file "<release text>.md" ^
            "MCReporting\Installation\Output\MCReportingSetup.exe" ^
            "MCReporting\ReleaseNotes.html"
    The tag and the release are public at once.


6. After the release
--------------------
6a. Update the product table in the root README.md (Downloads column) on the first release.
6b. Start the next version: raise <Version> in MCReporting.AddIn.csproj and add a "Not released yet"
    block at the top of the version history in MCReporting\ReleaseNotes.html.
