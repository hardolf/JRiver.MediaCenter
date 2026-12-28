# MCReporting - project instructions

Applies to `MCReporting\`, `Tests\MCReporting.Tests\` and `MCReporting.sln`. The root
`CLAUDE.md` still applies; this file adds what is true only here.

All design decisions live in `docs\MCReporting-design.md`. Read it before working on
MCReporting rather than re-deriving them from transcripts.

## Hard rules

- **No Media Center data in git, ever** - no collection data, owner details, credentials, and
  not even collection counts in docs. The repository is public.
- **Read-only towards Media Center.** MCReporting is given an `IMcReadService` only; anything
  missing from MCWS access is added to `SharedComponents\McWsProxy`, never called directly.

## Layout

- `MCReporting.AddIn\` - SDK-style Excel-DNA add-in (`net48`, LiteDB). `<Version>` in its
  csproj is the one source of the version; the installer reads it from the built DLL.
- `VBA\` - the workbook's VBA as text. Changes reach the workbook only when Bent removes and
  re-imports `modMCReporting`; `ThisWorkbook` is pasted by hand.
- `MCReporting.xlsm` - the workbook, committed empty of data.
- `Installation\` - `MCReporting.iss`, `BuildSetup.cmd [thumbprint]`, `ReadMe - Release.txt`
  (the release procedure).
- `ReleaseNotes.html` - one line per user-visible change.

## Build and test

- Compile-check: the pre-approved command in the root `CLAUDE.md`, with `MCReporting.sln`.
- `BuildSetup.cmd`, signing and tests are run by Bent, never by Claude.

## Commits

- `MCReporting.xlsm` goes into a commit only when its structure changed (layout, VBA, sheets,
  buttons). Bent has it open in Excel while we work, so it often shows as modified by a save
  alone; leave that out and say so.
- The pre-commit hook (`.githooks\`, enabled with `git config core.hooksPath .githooks`)
  rejects a workbook holding data and VBA that Visual Studio reformatted as VB.NET.

## Bent's files

- **Never edit Bent's `Documents\MCReporting\MCReporting.ini`**, not even to add a new option.
  When an option lands in `MCReporting.sample.ini`, say what it does; Bent merges it with
  WinMerge. Reading it is fine, with tokens masked.
- **The database** `<MyDocuments>\MCReporting\MCReporting.db` may be read and written without
  asking (standing ok 2026-12-20). Print counts and times only, never titles or owner data.
  Windows PowerShell 5.1 can open it: load `LiteDB.dll` from a build output, map any
  `System.Buffers` version to the DLL beside it with an `AssemblyResolve` handler, and do not
  name a variable `$db` beside a `$Db` parameter (PowerShell names ignore case).
