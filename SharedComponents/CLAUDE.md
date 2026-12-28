# SharedComponents - project instructions

Applies to `SharedComponents\`: `McWsProxy`, `Utility`, `MessageInspection` and `MjpCreator`.
The root `CLAUDE.md` still applies, including its SemVer rule for these projects; this file adds
what is true only here.

These projects serve every product, so a change here is a change to LyricsFinder and
MCReporting at once. Say which products a change reaches, and compile-check both
`LyricsFinder.sln` and `MCReporting.sln`.

## Versions

- Each project carries its own version in `Properties\AssemblyInfo.cs`, by the SemVer rule in
  the root `CLAUDE.md`. Raise it once per release, not per commit.
- MCReporting packs its own copy into its `.xll` (Excel-DNA), so it never depends on the copy
  LyricsFinder installs.

## McWsProxy

The single master for all communication with Media Center over MCWS, in every product. No
product makes MCWS calls of its own; anything missing is added here.

- `McRestService` is an internal `static class`. The only public access is
  `McRestServiceClient`, through one of these interfaces:
  - `IMcReadService` - calls that change nothing in Media Center.
  - `IMcControlService` - playback only.
  - `IMcWriteService` - changes to data Media Center keeps, such as `SetInfoAsync`. The
    Playing Now list counts as data, because it survives a restart.
  - `IMcRestService` - all three combined.
- `McRestServiceClient.Init` belongs to no interface, so only the owner of the connection can
  call it. MCReporting is given an `IMcReadService` only.
- Unit tests keep the interfaces in step with `McRestService`, pin the exact contents of all
  three, and pin that `McRestService` is not public. A new method therefore means updating
  those tests too.
- New read methods may be added at any time, also ones LyricsFinder does not use.
- Never use `GetPlaylistFilesAsync` for whole-library reads: it loads a cover image per file
  and runs out of memory. Use `SearchFieldsAsync` / `GetPlaylistFieldsAsync`, which ask for
  named fields only.

## Utility

- The home for testable helpers: it is not strong-name signed, so `Tests\LyricsFinder.Tests`
  reaches it without `InternalsVisibleTo`.
- Paths under Documents go through `Utility.ExpandPath` and the `%MYDOCUMENTS%` token, which
  resolve with `GetFolderPath(MyDocuments)`. Never build them from `%USERPROFILE%\Documents`,
  which ignores a moved Documents folder.

## MjpCreator and MessageInspection

- Both are unused but still in the solution: `MjpCreator` since LyricsFinder 1.3.1, and
  `MessageInspection` (WCF/SOAP logging) since ChartLyrics left. Whether to remove them is
  Bent's open decision (deferred 2026-12-12). Do not change or remove them unasked.
