# MCReporting - design decisions

Status: brainstorm, not a project plan. Decisions agreed in the first design session
(2026-12-07). Phase 2 is sketched only.

## Purpose

Read media data from JRiver Media Center (MC) through MCWS and present it in an Excel
workbook for filtering, sorting and printing. Lives in `MCReporting\` in this repository,
which is public: anyone must be able to download and use it.

## Hard rules

- **No MC data in git, ever.** The workbook must be committable and pushable at any time
  without carrying collection data, owner details or credentials.
- **Read-only towards MC.** Nothing is ever written back to MC. MC is the single source.

## Architecture

- **Front:** `MCReporting.xlsm`, with VBA kept as a thin layer.
- **Logic:** a C# (.NET 4.8) library delivered as an **Excel-DNA** add-in (`.xll`, 32- and
  64-bit). It needs no COM registration and no admin rights. VBA calls it through
  `Application.Run`.
- **MCWS access:** references LyricsFinder's `McWsProxy.dll` (`McRestService`), wrapped in a
  read-only facade inside MCReporting, because `McWsProxy` also has write and playback
  calls. `Files/Search` may be added to `McWsProxy` if `Playlist/Files` cannot deliver the
  needed fields. That change waits until LyricsFinder 1.4.0 has shipped.
- **Storage:** a **LiteDB** database. It holds MC data, settings, owner name, credentials,
  and (phase 2) prices and exchange rates.
  - Location: `Documents\MCReporting\`, resolved with `GetFolderPath(MyDocuments)`, so a
    moved Documents folder is followed.
  - Created by the library on first refresh. The schema lives in code. The database is never
    in the repository, not even empty. `*.db` is listed in `.gitignore`.
  - Tokens and passwords are encrypted with Windows DPAPI (`ProtectedData`, CurrentUser)
    before they are stored.
- **Two-stage data flow:**
  - `Refresh Data` button: MC → database (slow, uses the network).
  - Opening the workbook: database → sheets (local and fast). If there is no database, the
    sheets show "Click Refresh Data".

## Keeping data out of the workbook

- `Workbook_Open` fills the tables from the database.
- `Workbook_BeforeSave` empties the data tables, so the file is written to disk without data.
- `Workbook_AfterSave` refills them from the database and sets `ThisWorkbook.Saved = True`.
  Closing without changes therefore asks no question, and every save goes through the same
  empty-then-refill cycle.
- No PivotTable caches or Data Model are used, because both store data in the file.
- **Safety net:** a `pre-commit` hook in a versioned `.githooks\` folder, enabled once with
  `git config core.hooksPath .githooks`.
  - It unzips the staged `.xlsm` and rejects the commit if any data table has rows. The
    message names the sheet that holds data.
  - It also rejects anything staged from `Private\`.
  - It only checks MCReporting files.

## Private settings file

- An INI file. It is looked for first in `Documents\MCReporting\Private\`, then in
  `MCReporting\Private\` next to the workbook.
- If the file exists, it is read at every start and overrides the database. If it does not
  exist, a settings dialog in the add-in is used instead.
- Tokens in the file are plain text, which is accepted. This must be stated in the README.
- `MCReporting.sample.ini` (with no values) is committed as a template.
- Sections: `[Owner]` Name, `[McWs]` Url / Username / Password, `[Discogs]` Token, and
  `[Playlists]` with the Source group path and the Borrowed playlist path. Other users'
  libraries are organised differently, so these paths are configurable. The defaults are
  `Organization\Source` and `Organization\Situation\Borrowed`.
- The add-in contains a small INI parser of its own, so no package is needed for it.

## Phase 1 - sheet `Albums`

- Heading 1: `JRiver MediaCenter Music and Video Collection`. Heading 2: the owner's name.
- Columns: `Artist`, `Album`, `Year`, `Media`, `Borrowed`, `Issues`.
- **Album key:** `[Album Artist]` + `[Album]` + Media. A CD and a vinyl copy of the same album
  are separate rows.
- **Media** comes from playlist membership under `Organization\Source\`: CD, Vinyl, MC (Music
  Cassette), Tape (reel-to-reel), 78, Internet.
  - Media is determined per file and then grouped.
  - Files in no Source playlist get `(none)`, so gaps in the tagging become visible.
  - When this was checked, no file was in two Source playlists.
- **Borrowed** comes from membership of `Organization\Situation\Borrowed`. The column shows
  `✓` or an empty cell. Excel 2024 has no in-cell checkboxes.
- **Consistency checks:** every track of an album must agree on Borrowed and on Year. If they
  do not, the row is marked red, and `Issues` says what is wrong. More checks will be added
  as they turn up.
- Video is out of scope for now. The library holds only music, and all of it is ripped.
- Filtering and sorting come from an Excel Table.
- **Printing:**
  - The headings repeat on every page via Print Titles.
  - The footer shows `&[Date]` and `&[Page] / &[Pages]`.
  - Only the rows the filter shows are printed.
  - The last page holds a summary: the number of albums per media type and the total. It
    counts visible rows only (`SUBTOTAL` / `AGGREGATE`).
  - Open: whether the summary goes on a separate sheet printed in the same job (page
    numbering across sheets has not been tested) or is inserted by a macro just before
    printing.

## Phase 2 - prices (sketch)

- **Sheet `Prices`:**
  - `Artist`, `Album`, `Year` and `Media` come from `Albums`.
  - Each source's price is shown in the source's currency and converted to DKK.
  - A button fetches prices and exchange rates. Rates go to the sheet `Currencies`.
  - It can be printed like `Albums`.
- **`Albums` gets a `Prices` column** showing `<lowest DKK> - <highest DKK>` (`MINIFS` /
  `MAXIFS`).
  - Clicking a cell jumps to the album's row on `Prices`.
  - Selection is synchronised between the two sheets via `Worksheet_SelectionChange`.
- A rough price range across all pressings is enough. No Discogs release ID is stored, and
  nothing is written to MC.
- **Candidate sources** (terms and rate limits must be checked before building):
  - Discogs API: lowest listed price, number for sale, and price suggestions with a token.
    The rate limit is about 60 requests per minute. "Sales history" appears to be web-only.
  - eBay Marketplace Insights API: sold items, but it requires approval.
  - Popsike: auction history, but it requires a subscription.
- **Exchange rates:** Danmarks Nationalbank publishes daily rates with DKK as the base.
- Price fetching must be incremental and cached in the database because of the rate limits.

## Distribution

- Built through **GitHub Releases**, as LyricsFinder is: one zip containing the `.xlsm`, both
  `.xll` files and the README. The built `.xll` files are not committed.
- Office blocks macros and `.xll` add-ins in files downloaded from the internet (Mark of the
  Web). The README tells the user to unblock the zip *before* extracting it, so the
  extracted files inherit no block.
- `MCReporting\README.md` sits next to the workbook. It covers download and unblocking, the
  INI file and its plain-text tokens, the Data folder, and `core.hooksPath` for contributors.

## Open

- Whether `Playlist/Files` delivers `Album Artist`, `Album` and `Date`, or whether
  `Files/Search` is needed in `McWsProxy`.
- Where the summary on the last printed page goes (see Printing).
- Excel-DNA package: license and alternatives to be written up before it is added
  (project rule for new NuGet packages).
