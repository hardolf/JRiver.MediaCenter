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
- **MCWS access:** `McWsProxy.dll` is the single master for all
  communication with MC, in MCReporting and in future projects. MCReporting makes no MCWS
  calls of its own; anything missing is added to `McWsProxy`.
  - `McRestService` is an internal `static class`; nothing outside `McWsProxy` can call it.
    The only public access is `McRestServiceClient`, through one of these interfaces:
    - `IMcReadService`: calls that change nothing in MC.
    - `IMcControlService`: playback only.
    - `IMcWriteService`: changes to data MC keeps, such as `SetInfoAsync`. The Playing Now
      list counts as data, because it survives an MC restart.
    - `IMcRestService`: all three combined.
  - `McRestServiceClient.Init` sets up the connection and belongs to no interface, so only the
    owner of the connection can call it. MCReporting is given an `IMcReadService` only, which
    takes the place of a facade of its own, and the compiler keeps it from writing to MC.
  - Unit tests keep the interfaces in step with `McRestService`, pin the exact contents of all
    three, and pin that `McRestService` is not public.
  - `McWsProxy` lives in `SharedComponents\McWsProxy\`, next to the other shared projects.
    It was moved out of LyricsFinder on 2026-12-07 because it serves several projects.
  - New read methods (for example `Files/Search`) may be added to `McWsProxy` at any time,
    including before LyricsFinder 1.4.0 ships. Methods that LyricsFinder does not use are
    allowed there.
  - MCReporting reads through `SearchFieldsAsync` (all audio files) and `GetPlaylistFieldsAsync`
    (playlist membership). Both ask MCWS for named fields only and fetch no cover images.
    `GetPlaylistFilesAsync` cannot be used for this: it loads a cover image per file and runs
    out of memory on a whole library.
  - Excel-DNA packs referenced assemblies into the `.xll`, so MCReporting carries its own copy
    of `McWsProxy` and never depends on the one LyricsFinder installs.
- **Storage:** a **LiteDB** database. It holds MC data and (phase 2) prices and exchange
  rates. Settings, owner name and credentials live only in the INI file (see Settings file).
  - Location: `Documents\MCReporting\`, resolved with `GetFolderPath(MyDocuments)`, so a
    moved Documents folder is followed.
  - Created by the library on first refresh. The schema lives in code. The database is never
    in the repository, not even empty. `*.db` is listed in `.gitignore`.
- **Two-stage data flow:**
  - `Refresh Data` button: MC → database (slow, uses the network).
  - Opening the workbook: database → sheets (local and fast). If there is no database, the
    sheets show "Click Refresh Data".

## Keeping data out of the workbook

- Every cell outside the data tables that holds data from the database or the INI file (the
  owner's name in Heading 2, for example) is a named range with the prefix `data_`, such as
  `data_OwnerName`. One rule then covers the tables and those cells, including cells added
  later.
- The owner's name goes in the top rows, repeated by Print Titles, never in the page header:
  header text set through Page Setup is saved in the file. The footer holds only the fields
  `&[Date]` and `&[Page] / &[Pages]`.
- The file's author properties (`Author`, `Last modified by`) are left as they are. The
  repository owner is the author anyway.
- `Workbook_Open` fills the tables and the `data_*` cells from the database and the INI file.
- `Workbook_BeforeSave` empties the data tables and every `data_*` cell, so the file is
  written to disk without data.
- `Workbook_AfterSave` refills them from the database and sets `ThisWorkbook.Saved = True`.
  Closing without changes therefore asks no question, and every save goes through the same
  empty-then-refill cycle.
- No PivotTable caches or Data Model are used, because both store data in the file.
- **Safety net:** a `pre-commit` hook in a versioned `.githooks\` folder, enabled once with
  `git config core.hooksPath .githooks`.
  - It unzips the staged `.xlsm` and rejects the commit if any data table has rows, any
    `data_*` cell has a value, or any chart has cached values. The message names the sheet, the
    name or the chart that holds data.
  - It only checks MCReporting files.

## Settings file

- `MCReporting.ini` in `Documents\MCReporting\`, and only there. It is the single source of
  settings: no settings table in the database, no settings dialog, no encrypted copy.
- The template is embedded in the `.xll` as a resource, so it cannot go missing or drift out
  of step with the code. Its source, `MCReporting.sample.ini` (no values), is in the
  repository.
- **First start:** if the file does not exist, the template is copied there and opened in
  Notepad. A message asks the user to fill it in, and the workbook closes (Excel itself and
  other workbooks stay open).
- **Later starts:** only the required keys (`[McWs]`) are checked. If any is missing, the
  same happens, and the message names the missing keys. The owner's name and the Discogs
  token are optional in phase 1; without a name, Heading 2 is empty.
- Tokens in the file are plain text, which is accepted. This must be stated in the README.
- Sections: `[Owner]` Name, `[McWs]` AccessKey / Url / Username / Password, `[Discogs]` Token,
  `[Playlists]` SourcePlaylistGroup / BorrowedPlaylist, and `[Fields]` SourceField / BorrowedField.
- **Media and Borrowed are optional** (agreed 2026-12-10, before 1.0.0). They are the owner's
  own organisation of the library, which other users do not have, so there are no defaults: a
  key that is empty, missing or commented out means "not used", and the column is hidden.
  - Each column takes its values from a playlist or from a field, which may be the user's own
    (`Tools > Options > Library & Folders > Manage Library Fields`). A playlist for one column
    and a field for the other is fine; both for the same column stops Refresh Data with an error.
  - A playlist group without children, a playlist or a field that does not exist also stops
    Refresh Data, so a typing error never silently empties a column. Field names are checked
    against MCWS `Library/Fields`, by name or display name, in any case.
  - A borrowed field means borrowed unless it is empty or `0`. A media field's list values are
    joined like playlist names, such as `CD + Vinyl`.
- The add-in contains a small INI parser of its own, so no package is needed for it.
- `AccessKey` is required (agreed 2026-12-08). After `Alive`, the access key MC reports must
  match it, as LyricsFinder checks: it proves the report is reading the intended MC server.

## Phase 1 - sheet `Start`

Agreed 2026-12-08.

- The first sheet, and the one shown whenever the workbook opens. It holds the `Refresh Data`,
  `Print Complete` and `Print Pretty` buttons in one row, with a pie chart below them.
- `Albums` has its own `Refresh Data` button in `G1`, beside the frozen heading rows (agreed
  2026-12-10). A refresh stays on the sheet whose button was clicked; the status line on every
  sheet shows the result.
- All three sheets share the same three heading rows: the title, the owner's name, and a status
  line with the time of the last refresh. Rows 2 and 3 are `data_*` names. Only `Albums` adds a
  second status line explaining that a double-click on a heading sorts.
- The pie has one slice per media from `Summary`, labelled with media, percentage and count.
  The legend sits under the pie. Phase 2 adds each media's total price range, which also goes on
  `Summary`.
- The same media always has the same colour: fixed colours for CD, Vinyl, MC, Tape, 78, Internet
  and `(none)`, and a colour derived from the name for any other media.
- A chart keeps a cached copy of its values inside the file. The chart points at the `Summary`
  rows, which are emptied before every save, and the pre-commit hook also rejects a chart with
  cached values.

## Phase 1 - sheet `Albums`

- Heading 1: `JRiver MediaCenter Music and Video Collection`. Heading 2: the owner's name.
- Columns: `Artist`, `Album`, `Year`, `Media`, `Borrowed`, `Issues`. `Media` and `Borrowed` are
  hidden when the last refresh had no source for them; the database records which were used, so
  the sheets follow the data, not the INI file. A changed INI file shows in the status line until
  the next refresh.
- **Album key:** `[Album Artist (auto)]` + `[Album]` + Media. A CD and a vinyl copy of the same
  album are separate rows. Without Media the album's folder (`Filename (path)`) takes its place,
  with a disc folder such as `CD1` or `Disc 2` counted as its parent, so two copies still count
  as two (agreed 2026-12-10). MC fills `Album Artist (auto)` from `Album Artist`, or from `Artist`
  when `Album Artist` is empty; MCWS only delivers it when it is named in `Fields=`.
- **Year** is MC's `Date (year)`. `Date` itself is a day number; MC has no field named `Year`.
  - When the tracks have different years, the column shows the range, such as `1965-1978`
    (agreed 2026-12-10). Compilations and tapes legitimately carry each track's own year.
  - The column is text, so a range and a single year sort together; four-digit years sort
    correctly as text.
- **Media** is the name of the source playlist a file is in, a direct child of the
  `[Playlists] SourcePlaylistGroup` playlist group, or the value of `[Fields] SourceField`.
  - The media names come from the playlists, not from a list in the code. A source playlist
    without audio files never appears, so the `Media` filter and the summary only show media
    that have albums (agreed 2026-12-08).
  - Media is determined per file and then grouped.
  - Files without media get `(none)`, and the row is flagged `No media` in `Issues`, so gaps
    in the tagging become visible.
  - A file in several source playlists gets their names joined, such as `CD + Vinyl`, and the
    row is flagged `More than one media` in `Issues`. Such files exist.
- **Borrowed** comes from membership of `[Playlists] BorrowedPlaylist`, or from
  `[Fields] BorrowedField`. The column shows
  `✓` or an empty cell. Excel 2024 has no in-cell checkboxes.
- **Consistency checks:** the workbook is also a quality check of the MC data. The row is
  marked red, and `Issues` says what is wrong, when:
  - the artist or the album is missing, or the files have no media (agreed 2026-12-10);
  - the tracks of an album disagree on Borrowed;
  - the year is missing on some tracks but not all, or a track has year `0`;
  - exactly one track has another year than the rest, among at least three dated tracks. A
    real spread of years is not an issue (agreed 2026-12-10).

  More checks will be added as they turn up.
- Video is out of scope for now. The library holds only music, and all of it is ripped.
- Filtering and sorting come from an Excel Table.
  - Excel deletes and writes only the visible rows of a filtered table. Emptying and filling
    therefore lift the filter, keep its criteria, and put them back afterwards, so a filter
    survives Refresh Data and a save (found 2026-12-10, when a filter made rows go missing).
- **The data cells are locked:** the user can select and click, nothing else. Sheet protection
  with `UserInterfaceOnly:=True` lets VBA write while the user cannot. Selection must stay
  allowed, because the sheet synchronisation in phase 2 depends on it.
  - Excel cannot sort locked cells on a protected sheet, not even with `AllowSorting`
    (confirmed 2026-12-08). Sorting is therefore done by double-clicking a table heading;
    a second double-click reverses the order. The sort menu of the filter buttons does not work.
- **Printing:**
  - The headings repeat on every page via Print Titles.
  - The footer shows `&[Date]` and `&[Page] / &[Pages]`.
  - Only the rows the filter shows are printed.
  - The summary is on its own sheet, `Summary`: the number of albums per media and the
    total, always for the whole collection, whatever the filter on `Albums` shows (agreed
    2026-12-08). Printed after `Albums` in the same job; the page numbers run on across both
    sheets (checked in Print Preview 2026-12-08).
  - Two buttons on `Start` print all three sheets in their tab order, as one job, through
    Excel's classic Print Preview (agreed 2026-12-10). The `File > Print` page cannot be used:
    VBA does not wait for it, so a pretty print would be undone before it was printed.
    - `Print Complete`: everything.
    - `Print Pretty`: without the `Issues` column and the red marking, which come back
      afterwards, also on cancel.
- **Layout from code:** `EnsureLayout` in the VBA creates the sheets, the table `tblAlbums`, the
  `data_*` names, the buttons and the page setup when they are missing. The
  workbook in git therefore holds formatting only.

## Phase 2 - prices (sketch)

- **Sheet `Prices`:**
  - `Artist`, `Album`, `Year` and `Media` come from `Albums`.
  - Each source's price is shown in the source's currency and converted to DKK: first one
    column per site in its own currency, with the currency code in the heading (for example
    `Discogs (EUR)`), then the same sites in DKK.
  - A button fetches prices and exchange rates. Rates go to the sheet `Currencies`.
  - It can be printed like `Albums`.
- **`Albums` gets a `Prices` column** showing `<lowest DKK> - <highest DKK>` (`MINIFS` /
  `MAXIFS`), taken from the DKK columns.
  - Clicking a cell jumps to the album's row on `Prices`, and clicking a row on `Prices`
    jumps back to the same album on `Albums`.
  - Selection is synchronised both ways between the two sheets via `Worksheet_SelectionChange`.
- A rough price range across all pressings is enough. No Discogs release ID is stored, and
  nothing is written to MC.
- **Candidate sources** (terms and rate limits must be checked before building):
  - Discogs API: lowest listed price, number for sale, and price suggestions with a token.
    The rate limit is about 60 requests per minute. "Sales history" appears to be web-only.
  - eBay Marketplace Insights API: sold items, but it requires approval.
  - Popsike: auction history, but it requires a subscription.
  - European and Nordic candidates, from memory and unchecked:
    - Discogs is itself Dutch, and many of its sellers are in the EU.
    - Tradera (Swedish, owned by eBay) is believed to have a public API that needs
      registration.
    - eBay.de and eBay.co.uk are covered by the same eBay APIs, with the same limit on sold
      items.
    - CDandLP (France) and Recordsale (Germany) are record marketplaces; no API is known.
    - DBA.dk, Blocket and Finn.no have no public API, and automated lookups would probably
      break their terms.
  - When phase 2 starts, the sources are researched properly (APIs, terms, prices) before
    any choice is made.
- **Exchange rates:** Danmarks Nationalbank publishes daily rates with DKK as the base.
- Price fetching must be incremental and cached in the database because of the rate limits.

## Distribution

Agreed 2026-12-09.

- **One release repository per product.** The source of every product stays in
  `JRiver.MediaCenter`, with the folders and solutions as they are. Each product is released
  from a thin repository of its own, holding a README with a link back to the source, the
  Releases and optionally Issues: `hardolf/JRiver.MediaCenter-MCReporting`, later
  `hardolf/JRiver.MediaCenter-Visualizations`. Each gets its own front page, release list,
  "Latest" and download count, which one shared repository cannot give: GitHub has a single
  "Latest" per repository. Tags need no product prefix there: `v1.0.0`.
  - Released with `gh release create --repo hardolf/JRiver.MediaCenter-MCReporting …`.
  - Never release anything but LyricsFinder's bridge (below) in `JRiver.MediaCenter`: LyricsFinder
    1.3.x clients ask its `releases/latest` for updates and would take any release there for a
    new LyricsFinder.
- **LyricsFinder moves too, from 1.4.0**, to `hardolf/JRiver.MediaCenter-LyricsFinder`. Its update
  check and the MJP download URL point there. One bridge release, `LyricsFinder v1.4.0`, is made
  in `JRiver.MediaCenter`, marked "Latest" and linking to the new repository, so 1.3.x clients
  are told of the update. After that the old repository's releases are frozen.
- **A signed Inno Setup installer**, as LyricsFinder uses, not a zip. Office blocks macros and
  `.xll` add-ins in downloaded files (Mark of the Web) with no Enable button; files written by
  an installer carry no such mark, so the unblock step disappears. A signed zip would not
  help on first use, as the publisher is not trusted yet, and the VBA signature would have to
  be redone after every VBA change.
  - **Per user** (`PrivilegesRequired=lowest`), no admin rights, into `{userdocs}\MCReporting\`,
    beside the INI file and the database. The workbook is saved, so it needs a writable folder.
    `{userdocs}` follows a moved Documents folder as `GetFolderPath(MyDocuments)` does; a
    hard-coded `%USERPROFILE%\Documents` would split the files over two folders.
  - **An update never overwrites the user's workbook**: the old one is renamed
    `MCReporting.<date>.xlsm` before the new one is installed, so the user's own changes survive.
    Added 2026-12-11 for 1.1.0: security software such as Norton's Ransomware Protection forbids an
    unknown program, signed or not, to rename, overwrite or delete an existing `.xlsm` in Documents,
    though it may create a new one (`.xll` files are not protected). The installer then leaves the
    old workbook alone, writes the new one beside it as `MCReporting <version>.xlsm` and tells the
    user on its last page to rename them. Excel holding the file is told apart by its Windows error
    (sharing violation) and still asks the user to close Excel.
  - **The workbook's VBA project is signed too** (decided 2026-12-11, from 1.1.0), on a staged copy
    in `Installation\Output\Staging`, so the committed workbook stays unsigned. It does not remove
    the Enable Content bar, but lets a user trust the publisher once for all later versions, and
    satisfies a "signed macros only" policy. `signtool` signs it through Microsoft's Office SIP
    (`msosipx.dll`), three times for the legacy, agile and V3 signatures.
- Releases wait for the Certum code-signing certificate, which signs the installer and the `.xll`
  files. Until then the Inno script can be built and tested unsigned.
- `MCReporting\README.md` sits next to the workbook. It covers installing, the INI file and its
  plain-text tokens, the `Documents\MCReporting\` folder, and `core.hooksPath` for contributors.
- Built by `MCReporting\Installation\BuildSetup.cmd` (Release build, then `MCReporting.iss`;
  signed with a thumbprint argument), released by `MCReporting\Installation\ReadMe - Release.txt`.
  The version has one source, `<Version>` in `MCReporting.AddIn.csproj`; the installer reads it
  from the built DLL. Uninstalling removes the workbook and its kept copies too, as they
  are useless without the add-ins; the INI file and the database stay.

## Packages

Approved 2026-12-08 after the need, license and alternatives were written up:

- **ExcelDna.AddIn** (zlib license): builds the `.xll` add-ins. Alternatives were a VSTO add-in
  (installer and registration), a COM DLL (admin rights) and plain VBA over MSXML (breaks the
  McWsProxy rule).
- **LiteDB** (MIT): the database, one managed DLL packed into the `.xll`. A plain XML or JSON
  file would do for phase 1, but phase 2's incremental price cache needs a database; SQLite
  ships native DLLs that complicate packing.
