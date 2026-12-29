# MCReporting - design decisions

Status: brainstorm, not a project plan. Decisions agreed in the first design session
(2026-12-07). Phase 2 agreed 2026-12-13.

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
  It also rejects a VBA file reformatted as VB.NET (2026-12-15): Visual Studio takes `.bas` for Visual Basic
  and rewrites it on an edit or a reload, unless `Pretty listing (reformatting) of code` is off.
  - It unzips the staged `.xlsm` and rejects the commit if any data table has rows, any
    `data_*` cell has a value, or any chart has cached values. The message names the sheet, the
    name or the chart that holds data.
  - It only checks MCReporting files.
- **The window's position is kept in the registry, not in the file** (decided 2026-12-20).
  Excel cannot restore a workbook's own window with more than one workbook open: a new process
  (`EXCEL.EXE /x`) opens where the last Excel window closed (`HKCU\...\Excel\Options\Pos`), and a
  process shared with a window on a monitor of another scaling restores the file's `bookViews` size
  scaled 1.5x. `modWindowPosition.bas` - the same file as in `GitHubDownloads\VBA` - saves Windows'
  window placement in `Workbook_BeforeClose` with `SaveSetting`, under
  `HKCU\Software\VB and VBA Program Settings\MCReporting\Window`, and puts it back first in
  `Workbook_Open`, unless it is on no monitor. A released workbook carries no screen layout, and
  moving the window does not mark the workbook changed. Tested 2026-12-20 with both workbooks in
  one Excel process, on monitors of 100 % and 150 %.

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
  Phase 2 adds keys to `[Discogs]` and a `[Prices]` section (see Phase 2 - Settings).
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
  `Print Complete` and `Print Pretty` buttons in one row, with a pie chart below them. (Phase 2
  replaced `Print Pretty` by a checkbox and renamed `Print Complete` to `Print Report`, see
  *Sheets* there.)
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

## Phase 2 - prices

Agreed 2026-12-13 (session "MCReporting Project Phase 2 Start", round 1). Released as 1.1.0.
Its scope was widened on 2026-12-14, see *1.1.0 scope, revised* below.
Nothing is written to MC; prices live in the database and on the sheets only.

### Sources

Researched 2026-12-13, in this order:

| # | Source | Area | Cost | Verdict |
|---|---|---|---|---|
| 1 | Discogs | NL, global, many EU sellers | free, personal token | **first**: official API with price suggestions per condition |
| 2 | Tradera | SE (eBay-owned) | free Developer Program | second: official REST API v4 (SOAP v3 retired 28-02-2027), sold items, SEK |
| 3 | eBay Browse API | ebay.de / .co.uk | free developer account, production access unclear | not in 1.1.0, maybe later: asking prices only; sold items (Marketplace Insights) are practically closed |
| - | Popsike, CDandLP, Recordsale, DBA/Blocket/Finn | | | rejected: no usable API (CDandLP's covers seller orders only), or scraping against terms |

### Discogs

Checked against the official API documentation and API Terms of Use on 2026-12-13.

- **Every request needs authentication** and a User-Agent of its own, even `/masters/{id}`. The
  user's personal token comes from `discogs.com/settings/developers` and goes in
  `[Discogs] Token`.
- **Rate limit:** 60 requests per minute with a token (25 without), as a moving 60-second
  window. The `X-Discogs-Ratelimit`, `-Used` and `-Remaining` headers report it; circumventing it
  can ban the account.
- **Master and release:** a master is the work (for example `10362`, *The Dark Side Of The Moon*),
  grouping every version; a release is one edition (`1873013`, the UK 1973 first pressing on
  Harvest). Prices exist per release only.
- **Price:** `GET /marketplace/price_suggestions/{release_id}` returns a price per condition. It
  requires the user's **seller settings to be filled in**, and the prices are in the user's selling
  currency, which should be EUR: Discogs offers no DKK (USD GBP EUR CAD AUD JPY CHF MXN BRL NZD SEK
  ZAR).
- **Condition:** VG+ for both media and sleeve. Discogs' "Very Good" is a worn record with audible
  noise, lower than the owner's albums.
- **Matching:** the album is looked up once (database search on artist, title and format) and its
  master ID is stored. Discogs ranks by relevance, so a promo EP can come before the album; the
  best hit is the one whose artist and title match, then one of the album's kind (an LP, not a
  7"), then one that is no promo, test pressing or unofficial release, then the most owned.
- **Releases priced:** the common pressings the owner most likely has, not collectors' first
  pressings, which on *The Dark Side Of The Moon* cost 440-790 EUR against 27 EUR. From the
  master's versions in the album's format, one call per country, up to `MaxReleases` are priced:
  per country those of the album's kind and years, the most owned (`stats.community.in_collection`)
  first; one from each country in turn, then filling up from the same countries. Special releases
  are left out unless there is nothing else: collectors' items, wanted by more Discogs users than
  own them (`in_wantlist` > `in_collection`, point 27a), and special editions such as Mobile
  Fidelity's `Limited Edition` at 544 EUR (point 29). Both are INI settings, see Settings. Agreed
  2026-12-13 (session "MCReporting Project Phase 2 Start", round 1, points 22-26).
  - Countries and years are per Discogs format, since the owner bought the LPs on Thule Air Base
    (US pressings from the BX) 1975-1980 and in Denmark before, and the CDs in Denmark (mostly
    pressed in Germany and the Netherlands, `Europe` on Discogs): see Settings.
  - If no country has a release of the kind in the years, the years are let go, then the kind,
    and the match notes it, such as `no release from 1965-1982, used others`; the note goes to
    `Issues`. An album with no release from the countries at all gets no price and an issue.
- Master and release IDs are CC0 data and are kept permanently in the database. Each match also
  keeps the countries, years and `MaxReleases` its releases were picked by; when they change, the
  releases are picked again without a new search. A change of format searches again.
- **Prices are "Restricted Data"** under the API terms: non-commercial use only, which MCReporting
  is. The terms also forbid displaying content more than six hours older than Discogs, and
  storing it longer than necessary. Agreed: every price carries its fetch time, and nothing is
  cleared by default; `[Prices] PriceMaxAgeHours` (empty by default) lets a user who wants the
  letter of the terms set `6`. The README mentions both.
- The required notice that the application uses Discogs' API but is not affiliated with Discogs
  goes on `Master Data` and in the README.

### Fetching

- **`Get Prices` button** on `Start` (after `Refresh Data`, before `Print Report`) and on
  `Prices` (`G1`), not on `Albums`. It fetches exchange rates and prices. Every button in the
  workbook has the same width, that of the longest caption (round 1, point 15a, 2026-12-13).
  `Get Prices` is a shape drawn to look like the form buttons, since a form button cannot fill.
  Starting a run shows the `Prices` sheet (2026-12-21, session "MCReporting Project Phase 2 Finishing 2 eBay",
  round 1, point 2); the pause/stop dialog, or a run that cannot start, leaves the sheet as it is.
  While it runs, the status on `Albums`, `Summary` and `Prices` has a line saying that the prices are updated when
  it ends (point 3); the prices keep their colour, as they are last run's, not wrong.
- **A background job** in the add-in, so Excel stays usable. Sheet updates go through Excel-DNA's
  `QueueAsMacro` and wait while a cell is being edited.
  - Clicking the button while it runs asks `Pause` / `Stop` / `Cancel`; while paused,
    `Resume` / `Stop` / `Cancel`. The dialog is C#, as VBA's `MsgBox` cannot name its buttons.
  - Closing the workbook stops the job. What was fetched stays in the database, and the next
    `Get Prices` continues with the albums still missing.
  - `Refresh Data` is unavailable while the job runs, as album keys may change, and `Get Prices`
    while `Refresh Data` runs. Neither button is greyed out: clicking it tells why (round 1,
    point 15e, 2026-12-13). The other buttons stay Form buttons; only `Get Prices` is a shape.
  - The buttons have no tooltips (point 4a, tested 2026-12-21): a Form button cannot have one, and on a shape
    only a hyperlink's ScreenTip gives one, but the hyperlink then takes the click and the macro never runs.
    What each button does is told in the wiki. `Get Prices` is shown pressed for a moment when clicked, which
    Excel does by itself only for Form buttons.
- **Order and continuation:** albums never looked up go first, then those checked longest ago,
  and each result is saved at once. So a stopped run is simply continued by the next, and a
  complete run refreshes the oldest prices first. Pause and stop take effect between two albums;
  a stop also cancels the calls in progress and leaves that album as it was. An error such as
  Discogs refusing the token stops the job (`Failed`); a bad price setting keeps it from starting.
- **Duration:** a first run costs up to 7 calls per album (search, versions per country, prices),
  about 2 hours for 850 albums at 50 calls per minute; later runs about 3 calls per album.
- **Contract with the workbook (12d):** `MCR_GetPrices(callbackMacro)` starts the job, or shows
  the dialog while one runs; `MCR_StopPrices` (workbook closing); `MCR_GetPriceJobState`
  (`Running`, `Paused` or empty). `MCR_RefreshData` refuses while a job runs. The callback macro
  is run on Excel's thread after each album and on every change of state, with the state
  (`Running`, `Paused`, `Finished`, `Stopped`, `Failed`), the progress text, the share done and,
  at the end, a summary such as `Discogs: 812 of 850 albums priced, 25 not found, 13 without a
  price.`
- **Progress** is shown on the button itself, filling green from the left with text such as
  `Running (37 %)` or `Paused (37 %)` over `312 / 850`, on both sheets. The site's name is left out: the button
  is too narrow, and the dialog shows it. It counts albums processed, matched or not, so it
  reaches 100 %.
- **Load per site:** `[Discogs] CallsPerMinute` (default 50), never above the site's own limit.
  The job also slows down as `X-Discogs-Ratelimit-Remaining` nears 0 and on HTTP 429.
- **Exchange rates:** the European Central Bank's daily reference rates, EUR as base, stored as
  units per euro with the rates' own date (the last TARGET day), the fetch time and the source. One
  call to `https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml`, no key, at the start of
  each `Get Prices`; the new rates replace the stored ones. If the call fails, the stored rates are
  used and `Master Data` shows their date; with none stored, the home currency columns stay empty.
  Prices are converted to the home currency through the euro, rounded to two decimals. Danmarks
  Nationalbank's rates (DKK base) until 1c3b, 2026-12-19; see *1.1.0 scope, revised*.

### Sheets

- **`Albums` gets `Price Span [DKK]`**, just before `Issues`: one price as is, several as
  `<lowest> - <highest>`, taken from the DKK columns on `Prices`.
  - Double-clicking a data cell jumps to the album's row on `Prices`, and double-clicking `Artist`
    or `Album` on `Prices` jumps back to the same album on `Albums` (agreed 2026-12-15, session
    "MCReporting Project Phase 2 Testing and Finishing Continued 2", round 2, point 7a). Not on
    a single click, as `Worksheet_SelectionChange` in the sketch would have it: every
    click and arrow key would then change sheet. A double-click on a heading still sorts; a single
    click on a price cell still opens its link. It works only when
    neither sheet has an active filter or both have the same one, compared by heading and criteria;
    otherwise a message says so, whichever sheet has the filter (2026-12-15, session "MCReporting
    Project Phase 2 Testing and Finishing Continued 3", round 1, point 1h).
  - The look of the headings on `Prices` is set only when a heading is new; later formatting is the
    user's (same round, point 4a). Every start selects `A1` on every sheet and shows `Start` (4b).
- **Sheet `Prices`**, after the existing sheets: `Artist`, `Album`, `Year` and `Media`, then one
  pair of columns per site, then `Issues` at the far right.
  - Heading row 1 is the site name (`Discogs`), centred and merged over its pair, with a bottom
    border. Row 2 is the currency in brackets: `[EUR]` and `[DKK]`. On the sheet these are rows 5
    and 6, below the collection value; the data is a plain range `data_Prices`, not a table, since
    each site repeats the headings `[EUR]` and `[DKK]`. Its rows, hyperlinks included, are deleted
    before every save, as are those of `data_MasterData`.
  - An album found on a site but without a price shows `-`, still linked to the site.
  - Each cell holds the site's span over the releases priced, such as `33 - 132` and `243 - 986`
    (point 33a). Its hyperlink's ScreenTip tells when the prices were fetched, as Discogs' terms
    ask, and each release's price, such as `US 1973 (367104): 32,50 EUR`; without a price, why.
  - Each price cell is a hyperlink to the site, opened in the default browser. For Discogs: the
    marketplace for every version of the master in the album's format,
    `https://www.discogs.com/shop/list?master=<id>&formatName=<format>`.
  - `Issues` collects every site's problems and notes, such as `Discogs: no match`. `Albums`
    gets no price issues.
- **Printing:** an `Include Prices` checkbox under `Print Report` on `Start` adds `Prices` to the
  same job, with the page numbers running on. Sheets always print in tab order, so `Prices` comes
  before `Summary` (agreed 2026-12-13). The choice is saved with the
  workbook and is unchecked in the committed one. Unchecked, no
  prices are printed at all: the `Price Span [DKK]` columns and the collection value rows on `Albums`
  and `Summary` are hidden during the print and put back after (agreed 2026-12-14, session
  "MCReporting Project Phase 2 Testing and Finishing Continued 2", round 2, points 1k7b and 5).
  - `Print Pretty` is removed, also from existing workbooks, and replaced by a second checkbox,
    `Include Notes and Issues`, right under `Include Prices` (same session, point 6a). Unchecked, as
    it is when added, it leaves out `Notes`, `Issues` and the red marking as `Print Pretty` did.
    `Print Complete` is renamed `Print Report` (2026-12-15, session "MCReporting Project Phase 2
    Testing and Finishing Continued 3", round 1, point 3a), since the checkboxes decide what it
    holds; its macro is still `PrintComplete`, by which existing workbooks' button is found.
  - Both checkboxes are saved with the workbook and are unchecked in the one released. On
    closing, Excel asks to save only if the user changed something, such as a checkbox, a filter or a
    column width: filling the sheets, `Get Prices` and printing leave the workbook marked as it was
    (agreed 2026-12-15, session "MCReporting Project Phase 2 Testing and Finishing Continued 3",
    round 1, points 2a, 2b and 1h5).
- **Banded rows (point 6b):** the tables on `Prices` and `Summary` get alternating
  white and grey rows like the `Albums` table. `Prices` is a filtered plain range, so the banding
  follows the visible rows, not the row numbers: a conditional format on a count of the visible rows.
  Its formula is in the names `bandPrices` and `bandSummary`, so it does not depend on the active
  cell. Both a name and a conditional format take a formula with the user's own list separator (`;`
  in Denmark), so a cell translates it first. `Master Data` stays as it is.
- **Price Span notes** (2026-12-21, session "MCReporting Project Phase 2 Finishing 2 eBay", round 1, point 4b): the headings
  on `Albums` and `Summary` have a note telling how the span is worked out, followed by the `EUR *` reason if any.
- **Collection value** (point 32, agreed 2026-12-13): a fourth heading row, right under the status
  line, on `Albums`, `Summary` and `Prices` - not on `Start` or `Master Data`. Same light-blue look
  as rows 1-3, copied from the status row, and repeated on every printed page with them. The
  tables move one row down (`HEADER_ROW` 4 to 5); an existing workbook gets the row inserted at
  its first start with 1.1.0. Text from `MCR_GetPriceTotals`: the sums of every priced album's
  lowest and highest price, such as `Collection value: 42.300 - 118.700 DKK (812 of 850 albums
  priced on Discogs, VG+; exchange rates of 11-12-2026)`. Emptied before every save like the
  other data. That the amounts are Discogs' price suggestions, not a valuation, is said on
  `Master Data` and in the README only.
  - `Summary` gets a `Price Span [DKK]` column per media, summed the same way.
    Since 2026-12-20 (round 2, point 2) one column per site: `Price Span [DKK]` merged over
    `Discogs`, `Tradera`, `eBay` in a second heading row, each summed for its own site only, as the
    sites price different albums; a site not built yet keeps an empty column. One Total row, no
    combined span: the value line in row 4 already has it. The site headings get the same notes as
    on `Prices`. A 1.1.0 sheet with one heading row is moved down a row once, keeping its look.
- **Sheet `Master Data`**, last. Filled by code, locked, never printed. It shows the settings
  from the INI file but does not edit them:
  - **Currencies:** code, name, home currency per unit (`DKK per unit`), rate date, source - only
    currencies a source uses.
  - **Price sources:** site, URL, currency, condition, calls per minute, releases per album,
    albums priced, no match, last fetch.
  - **Condition scale:** Discogs' grades, with the one used marked. Tradera's column, an estimated
    mapping to its own grades, was dropped in 1.1.0 (2026-12-20): its sold items carry only `New`
    or `Used`, and its prices are for any condition.
  - Its counts come from the database, so the sheet is emptied before every save like the others.

### Settings

- `[Discogs]` Token / CallsPerMinute (50, at most 60) / Formats / Releases / Years / MaxReleases
  (3); `[Prices]` Condition (`VG+`) / PriceMaxAgeHours (empty). An empty key means the default; a
  bad value is reported and the default used.
- **Media to Discogs format:** built-in defaults `CD`, `SACD`, `Vinyl`, `LP` (Vinyl/LP), `Single`
  (Vinyl/7"), `MC`, `Tape`, `Cassette` (Cassette) and `78` (Shellac), extended or overridden by
  `[Discogs] Formats` as `Media:Format` or `Media:Format/Kind` pairs, since media names are the
  user's own. The kind is one of Discogs' format descriptions; `7"` rather than `Single`, which
  Discogs often leaves out on singles. A media without a format, `(none)`, and `CD + Vinyl` get no
  price and an issue. Without the Media column any format is searched.
- **Countries and years per Discogs format:** `Releases.<Format>` and `Years.<Format>`, with
  `Releases` and `Years` for the formats without their own. The default is any country and any year,
  the most owned first (1c3a, 2026-12-19); `-` sets any for one format when `Releases` or `Years` names
  some. Bent's own values (`Releases.Vinyl=US, Denmark, UK`, `Releases.CD=Europe, UK & Europe, Denmark,
  Germany`, `Releases=Denmark, Europe, UK & Europe, UK`, `Years.Vinyl=1965-1982`, `Years.CD=1982-`) were
  the defaults until then; they now live in his `MCReporting.ini` and are examples in the sample INI.
- **Special releases:** `SkipCollectorsItems` (`Yes`) and `SkipKinds`, the format descriptions left
  out (`Limited Edition, Picture Disc, Quadraphonic, Promo, Test Pressing, White Label, Misprint,
  Mispress, Unofficial Release`; `-` for none). Countries, years, `MaxReleases` and both of these
  make up a match's stored selection.

### Database

- New collections: the album's match per site (master ID, format, the releases and the settings
  they were picked by, note, issue), the priced releases with price, currency, condition and fetch
  time, and the exchange rates.

### 1.1.0 scope, revised

Agreed 2026-12-14 (session "MCReporting Project Phase 2 v1.1.0 Testing and Finishing Continued",
round 1). 1.1.0 is not released with Discogs and DKK alone: it is announced on JRiver's forum,
which is largely American, so it must work outside Denmark. It therefore takes in what was
planned for 1.2.0, and more:

- **Generic defaults (point 2).** The country and year defaults under Settings, and the owner's
  name, are the owner's own. The built-in defaults become any country and any year, most owned
  first; the owner's values move to Bent's own `MCReporting.ini` and stay in `MCReporting.sample.ini`
  as commented-out examples.
- **Home currency (point 1g, 3a-3c).** Exchange rates come from the ECB's daily reference rates
  (`eurofxref-daily.xml`, no key) instead of Danmarks Nationalbank, EUR as base, cross rates for
  the rest. `[Prices] HomeCurrency` sets the currency; empty means the one of Windows' region
  (`RegionInfo.CurrentRegion`). The `[DKK]` headings, `Price Span [DKK]` and the totals show the
  chosen code, and numbers follow Excel's regional format.
  Built 2026-12-19 (session "MCReporting Project Phase 2 Testing and Finishing Continued 4", round 1,
  point 6): the ECB gives no currency names, so they come from .NET's `RegionInfo.CurrencyEnglishName`.
  A `HomeCurrency` that is no currency .NET knows is a settings error, and the region's is used; a
  currency without an ECB rate, such as `ARS`, shows the prices in EUR, marked `EUR *` in every
  currency heading - `Price Span [EUR *]` on `Albums` and `Summary`, `[EUR *]` on `Prices` - each with
  a hover note telling why, and the collection value line ends with the same reason (point 6, Bent:
  a user cannot be expected to look in `Master Data`). `Master Data` says it too
  in the `[Prices] HomeCurrency` row, which also tells whether the code is from the INI or the
  region. Rates stored as kroner per unit before 1c3b are converted to units per euro when read,
  with the source `Danmarks Nationalbank`, until the next `Get Prices` replaces them. VBA renames
  the price span column in place (`Price Span [<code>]`), so the user's formatting and filters stay.
- **Several price sites, in parallel (point 1d)** - as under *Later versions*, now in 1.1.0.
  Built 2026-12-20 (session "MCReporting Project Phase 2 Finishing 1 Concurrent Price Sources", round 1, point 1),
  with Discogs alone: `PriceJob` takes a list of pricers. The job is paused once every site still running waits, and
  the pause is timed from then until the first goes on. A site that fails stops alone; the job then ends as `Failed`,
  so the message keeps its red icon. With one site, the button, the dialog and the closing message are as before; with
  several, the progress is named `All`, and the dialog and the closing message have a line per site. VBA is unchanged.
  The shorter collection value line (round 1, point 8 of 2026-12-19) waits for Tradera, the first time it can be seen.
- **Tradera (point 1c)** as the second site. Built 2026-12-20 (session "MCReporting Project Phase 2
  Finishing 1 Concurrent Price Sources", round 2, point 1), from Tradera's documentation
  (`api.tradera.com/llms.txt`, the v4 OpenAPI spec):
  - **`GET /v4/pricing/sold-items`**, not `pricing/suggestion` (round 2, 1b1-1b2). Suggestion wants a
    leaf category, and Musik > Vinyl (2108), CD (2101) and Kassettband (2102) are split by genre,
    which an album does not tell; sold-items takes a category with its subcategories. One call per
    album, `query` = the words of artist and title (no leading `The`, no parts in brackets, title
    alone for a compilation), sales of the last 120 days. 1,000 calls a day and 30 a minute per
    application; `[Tradera] CallsPerMinute` defaults to 25.
  - **Second search (round 2, 1f4a-1f4b):** Tradera wants every word in the title, and the first live
    run priced 80 % of the albums with a 2-word search but only 41 % with 6 or more. An album not found
    with more than 3 words is searched once more: the artist and the first 2 title words that are
    neither small words (the, of, och, og, ...) nor numbers, noted `matched on fewer words`, as it may
    be another album. Up to some 40 % more calls, so a full run can pass the 1,000 a day.
    In the next live run (149 albums) it found 13 of 85, with 1-27 sales, and 75 and 431 for
    finds that were most likely the artist at large; so a second search finding more than 50 sales
    is taken as no match (round 2, 1g2b). The full run (3a) then searched 206 albums again and found
    20; of the 31 finds of the day only 7-9 were the album, the rest compilations searched on 2
    generic words or titles starting with the artist's own name. So it is off by default, and
    `[Tradera] SearchFewerWords=1` turns it on (round 2, 3a1).
  - **Every search (round 2, 3a3):** a possessive `'s` is dropped (`Pepper's` gave the word `s`,
    which no item's title has), and so are small words such as the, and, of, och, og and the n of
    Rock 'n' Roll, as sellers write `&` or leave them out; a title of small words only keeps them.
  - **Prices:** used copies only, new ones only when nothing else sold (noted `new items only`);
    stored as three quotes, low / median / high, the quartiles from four sales on, else the lowest
    and highest. Each run searches every album again, so a sale Tradera drops drops out here too.
  - **Licence (2.4, price data):** stored and shown from the API only, said to be from Tradera
    (heading note, ScreenTip, `Master Data` notice); the single sales are not shown, so they need no
    links of their own. The price cell links to a search on tradera.com.
  - **Settings:** `[Tradera] AppId`, `AppKey` (both or neither), `CallsPerMinute`, `Categories`
    (`Media:ID`, `Media:-` drops a default; without a Media column all of Musik, 21). The Return
    URLs of the application are left empty: MCReporting never signs in as the user.
  - **Daily limit:** HTTP 429 is retried after a minute; if it persists, Tradera stops alone
    (`SiteLimitException`), the job is not `Failed`, and the next Get Prices continues.
  - **Value line and heading notes (round 2, point 1d; round 1, point 8 of 2026-12-19):** with several
    sites the collection value line drops the site and condition; each site's heading on `Prices`
    gets a note of its own, starting `<Site>:`, with the albums it priced and what its prices are.
    The `EUR *` notes and the reason at the end of the value line stay as they were.
- **eBay Browse API (point 1b)** - not in 1.1.0, decided 2026-12-21 (session "MCReporting Project Phase 2
  Finishing 2 eBay", round 1, point 1b3); reconsidered for 1.2.0, see *Later versions*. Its column on `Summary`
  is kept but hidden (`SUMMARY_HIDDEN_SITES` in `modMCReporting.bas`). There is no other eBay code yet.
- **Keys per user (point 5).** Tradera and eBay need app keys, which must not ship in a public
  add-in; each user registers a free developer account of their own, as with the Discogs token. A
  site without keys is skipped silently and shown as `not configured` on `Master Data`.
- **Title in the INI (point 1e):** `[Owner] Title`, before `Name`; empty means today's title.
- **Title and document properties** (round 2, points 1a-1d and 2, agreed 2026-12-14). `A1` on every
  sheet and the workbook's `Title` property are data, not formatting: both are set from
  `[Owner] Title` when the workbook opens and on `Refresh Data`, and reset to the default title
  before every save, as a user's title may hold names. The pre-commit hook rejects a workbook
  whose `Title` is not the default. The default becomes `JRiver Media Center Music and Video
  Collection` (today `JRiver MediaCenter ...`). A `Title` typed in by hand is overwritten; the INI
  is the place for it. `Tags` (`JRiver; Media Center; MCReporting; music collection; albums;
  prices`) and `Categories` (`Report`) are written only when empty, so a user's own values stay.
  `Author` and `Last Modified By` are left alone.
- **Version on every sheet (point 1f, 4):** a first line `MCReporting v<version>` in the status
  cell `A3` of every sheet sharing rows 1-3, from the add-in's `AssemblyFileVersion`.
- **`Help` button (point 1j):** a Form button on every sheet, same width as the others and always
  the rightmost one: after the button row on `Start`, after `Refresh Data` or `Get Prices` in row 1
  on `Albums` and `Prices`, and right of the title in `A1` (merged or not) on sheets without buttons.
  Not printed. Each sheet's button opens
  its own section of `https://github.com/hardolf/JRiver.MediaCenter/wiki/MCReporting-User-Manual`, in the
  default browser: `#start`, `#albums`, `#prices`, `#summary` and `#master-data` (2026-12-21). GitHub names
  the anchors after the headings, so the page's headings for the sheets must keep the sheets' names.
  Found at the 1.1.0 release (2026-12-29): on a MediaWiki page GitHub does not scroll to a fragment on
  page load, in any spelling (`#prices`, `#Prices`, `#user-content-Prices`), so every button lands on
  the top of the manual. 1.1.0 ships that way, with the texts saying the button opens the manual; the
  dead fragment goes in 1.1.1, and one wiki page per sheet is an option for 1.2.0.
- **Wiki (point 1i)** in `hardolf/JRiver.MediaCenter.wiki`, MediaWiki, named like LyricsFinder's:
  `MCReporting`, `MCReporting-Installation`, `MCReporting-User-Manual`,
  `MCReporting-Development`, and a `= Reports =` section on `Home`. Written last, when the
  features are settled; it must be live when the `Help` button ships.
- **README (point 7)** cut down to a short description, requirements, the Discogs notice the API
  terms require, and links to the wiki.
- **Order (point 6):** finish the test of the current code first, then 1e/1f/1j, generic
  defaults, home currency, parallel sites with Discogs alone, Tradera, eBay, and last the wiki and
  README.

### 1.1.0 - findings of the first full run

Agreed 2026-12-14 (session "MCReporting Project Phase 2 v1.1.0 Testing and Finishing Continued",
round 3). A full `Get Prices` on 960 albums priced 520; 192 were not found and 248 had no price.
An analysis of the database (a LINQPad script on a copy) gave these causes and decisions:

- **Multi-disc sets (point 7).** 65 of the 191 `no match` were discs of one set, such as
  `Long Road Out Of Eden (CD 1)`. 7a: suffixes `(CD n)`, `(Disc n)`, `(LP n)`, `(MC n)` are removed
  before the search. 7b: the discs of a set share one match and one price, shown on the first
  disc; the others show `see (CD 1)`, so the collection value counts the set once.
- **Compilations (point 3).** 35 albums with the artist `(Multiple Artists)` or `Various Artists`,
  which Discogs calls `Various`. 3a: searched as `Various` plus the title. 3b: a hit needs the
  normalised title to match exactly; with a year in MC, releases within one year of it are
  preferred. 3c: the match gets the note `compilation, matched on title`.
- **Normalising (point 9)** for the comparison only, never for the user's tags: `And` equals `&`,
  a leading `The` is ignored, as are punctuation and accents; suffixes such as `- Remastered`,
  `- Bonus CD`, `(Deluxe)`, `(Deluxe Edition)` and `(Single)` are removed before the search.
- **Artist name variations (point 12a).** The comparison also accepts the name a release credits
  the artist by (Discogs' ANV), not only the artist's main name, as with `Bill Haley And The
  Comets` against `Bill Haley And His Comets`. The user's tags stay as printed on the record.
- **Pinned matches (point 12b).** `[Discogs] Masters` pins an album to a master, for what 12a does
  not solve: `Artist / Album: <master id>`, separated by `;`. A pinned album is never searched
  again. Per site.
- **`Unknown Album` (point 8)** is not searched; its issue is `album title unknown`.
- **Countries as a fallback (point 6a).** No release from the chosen countries no longer means no
  price: the most owned from any country are used, with the note
  `no Europe/Denmark/Germany release, used others`, as already done for years and kind. 102
  albums had this issue.
- **Media without a Discogs format (point 5),** such as `Internet` (141): no issue. 5a the price
  cells stay empty instead of `-`; 5b the ScreenTip says `Not priced: media "Internet" has no
  Discogs format`; 5c nothing in `Issues`; 5d the closing message counts them on their own, such
  as `..., 142 not priced (media without a Discogs format).`
- **`Notes` column on `Prices` (point 6b),** just left of `Issues`: `Discogs: <note>`, several
  separated by `; `. Only on `Prices`; printed by `Print Complete`, not by `Print Pretty`; never
  marked red. Notes are shown nowhere today.
- **Stale matches (point 4).** `Get Prices` deletes the matches and prices of albums that no
  longer exist (51 old `(none)` matches were left after a clean-up).
- **Empty cells (point 1a2a).** The add-in hands empty fields to VBA as `""`, which Excel stores as
  empty text, so `End`/`Ctrl+Arrow` treat the column as one block. `FillData` turns `""` into
  `Empty` in one helper before any table is written.
- **Filtering on `Prices` (point 11).** `FillData` sets an `AutoFilter` on heading row 6 over the
  data rows each time, lifting an active filter before writing and putting it back after, as
  on `Albums`. Price spans are text and filter as text, like `Price Span [DKK]`.
- **Column layout on `Prices` (point 13).** New site columns are inserted before `Notes` and
  `Issues`, which carry the user's formatting with them. `Notes` added to an existing sheet is
  inserted left of `Issues` with a copy of its formatting. A new sheet gets `Issues` and `Notes`
  width 30, wrapped, and top alignment on the whole sheet except row 3 (middle); a new
  `Master Data` gets top alignment too. Row 4 stays middle, set by `FormatValueRow` as today
  (point 14). Bent has formatted rows 1-2 alike on every sheet, `Issues` 30 wide and wrapped, and
  top alignment on `Albums`, `Prices` and `Master Data`.
- **`Include Prices`** (12e4 of the session "MCReporting Project Phase 2 Testing and Finishing")
  is still to be built.
- **Not fixed:** classical albums tagged by composer (Discogs files them inconsistently),
  private recordings, and `no VG+ price suggestion` (3 albums, no sales on Discogs). Spelling
  errors in the tags are the user's to fix in MC (Bent fixed 8 of them on 2026-12-14).
- **`Price issues` table on `Master Data` (round 4, point 2a):** built in the add-in
  (`MasterData.cs`) in 1c2, a row per cause with the count in all and per media, such as
  `no match | 191 | CD 112, Vinyl 57, MC 11, Tape 11`; examples come from filtering `Issues` and
  `Notes` on `Prices`. It replaced an uncommitted LINQPad script (round 4, point 2b).
- **What building 1c2 settled (2026-12-15):**
  - Discogs filters a master by the format of its *main* release, so the CD of an album that came out
    on vinyl first is found as a release only. `Enya / Watermark` was matched to a bootleg's master
    that way. An exact title therefore wins across the master and the release search; a hit with
    another title is taken only if neither has it.
  - Since earlier matches may be wrong for the same reason, `PriceMatch.Selection` carries the edition
    of the matching rules (`DiscogsPriceFetcher.MatchRules`). Raising it makes the next run search
    for every album again, once.
  - A search wants every word, and `And` does not find `&`: the words for "and" (also `og`, `och`, `und`,
    `et`) are left out of the search text and are equal in the comparison. Initials are tried joined
    and apart: Discogs finds `B.B. King` only joined, and `C. V. Jørgensen` only apart.
  - Name variations (12a) need no extra call per hit: Discogs shows the credited name in the search
    result, marked `*`. If artist and title find nothing, a search of the two anywhere follows,
    whose hits must match both.
  - A compilation's year counts only if its tracks have one year; several are the songs' own.
  - The discs of a set are grouped when needed, from the titles (`AlbumNames.LaterDiscs`); nothing about
    it is stored. Every disc counts as priced, the value counts once.
  - `Not priced` is stored as an issue starting with `not priced: `, so the database is unchanged. Its cells
    show `n/a` (round 2, point 1c2h8b, instead of the empty cells of 5a): Excel shows a hyperlink's ScreenTip over
    the text only, so an empty cell never showed why.
  - The `Price issues and notes` table lists the notes too, since the next analysis needs both.
  - Matches that may be wrong say so in `Notes` (round 2, point 2): `title differs: <Discogs' title>`, and for a
    compilation `other year: 1972` if no release priced is within a year of the album's own. Wrong ones are
    pinned with `[Discogs] Masters`, which also removes the note. The ID `0` excludes an album (round 2, point 8),
    for a wrong match with no right one to pin: `n/a`, no issue, and counted as `excluded` in the closing message.
    `Masters=` may be repeated, one album per line (round 2, point 9); any other key keeps its last value.
  - LiteDB ignores case in its IDs, so album keys do too (`AlbumRow.KeyComparer`, round 2, point 6). Albums that
    differ in case only stay two rows on the sheets, as a sign of a misspelled tag, but share one match and its
    prices, and the collection value counts them once.
  - The closing message starts with when the run started and ended, the pause duration and the total duration,
    pauses included, in hours and minutes (round 2, point 5).
  - To Discogs, `UK & Europe` is a country of its own, not part of `Europe`; it follows `Europe` in the
    defaults of `Releases.CD` and `Releases` (round 2, point 3).
- **Build order (round 4, point 1c):** 1c1 workbook and VBA (title, properties, version line,
  `Help`, `Include Prices`, filtering, empty cells, `Notes`, sample INI); 1c2 Discogs matching
  (the points above), then a new full run and the analysis again; 1c3 generic defaults, home
  currency, parallel sites, Tradera, eBay. Wiki and README last. Each block ends with the
  compile check, Bent's test in Excel, and a commit.

### Later versions

- **eBay as a third site.** Put off from 1.1.0 on 2026-12-21, after reading eBay's API License Agreement and the
  Browse API's documentation (session "MCReporting Project Phase 2 Finishing 2 eBay", round 1, point 1b1). The API
  itself has not been called. Asking prices of active listings only; sold items (Marketplace Insights) are closed to
  all but approved partners, and `findCompletedItems` was retired in February 2025.
  - **Not mixed with other sites (licence 8.1):** eBay content must be visually isolated from non-eBay content.
    Bent's idea: a pair of radio buttons, showing either eBay alone or Discogs and Tradera.
  - **Production access:** eBay says the Buy APIs are for partners in production, applied for through the eBay
    Partner Network, without guarantee; the call limits page says they need an additional license. Application keys
    may not be shared, so each user would need this. Whether an ordinary keyset works must be tried or asked.
  - **Age (8.1):** listing information shown may be at most 6 hours older than on eBay; if it is older, the
    application must tell how much. Content no longer public on eBay must be deleted.
  - **Prices (9):** eBay content may not be used to suggest or model prices for items listed on eBay. Bent takes a
    price span as not covered by this.
  - **Account deletion:** before production keys work, a developer must subscribe to eBay's notices of closed
    accounts at a public https address, or opt out as `Not persisting eBay data`. Each MCReporting user is
    the developer here, with an account and keys of their own. Storing prices, even without user data, may not fit the
    opt-out. Bent will not ask eBay (2026-12-21). Agreed the same day: eBay's prices are
    kept in memory only, never in the database, which also settles the age and deletion rules. Storing them for
    up to 6 hours, deleted at the next start, was considered and dropped: it keeps to the age rule, but is storing.
  - **Technical:** 5,000 calls a day, client credentials login, Buy It Now listings by default. Among the
    16 marketplaces are DE, NL, GB and US, but not Denmark or Sweden. One endpoint for all; the marketplace is a header
    (`X-EBAY-C-MARKETPLACE-ID`), so one more call per album for each. Chosen in the INI, not on the sheet.
  - **To tell the users (point 1b1g):** when eBay is built, the release notes and the wiki explain its special terms:
    shown apart from the other sites, asking prices only, fetched again after the workbook has been closed, and the
    keys and the opt-out each user sets up on an eBay developer account of their own.
- **LP, EP, single and other kinds of a medium.** Raised 2026-12-15 (round 2, point 7). With the media `Vinyl`
  alone, an album can be matched to a single of the same title. A user who tells them
  apart in Media Center is helped today: MCReporting knows the media `LP` and `Single`, and others can be
  added to `[Discogs] Formats`, such as `EP:Vinyl/EP`. To be decided: whether to let an album go before a
  single when the media does not tell, and which kinds to know by default (`EP`, `Maxi-Single`,
  `Mini-Album`, `12"`, `10"`, `CD` singles).
- **Qualifying the owner's own copies,** such as telling a first pressing by its matrix / runout
  in the dead wax, label and sleeve, which Discogs lists per release. Raised 2026-12-13 (round 1,
  point 22); not in 1.1.0. The catalogue number is taken up for 1.2.0, see *1.2.0 - more columns
  and catalogue numbers*.
- **The user's own home currency** - moved into 1.1.0, see above; first planned for 1.2.0. Raised 2026-12-13 (round 1, point 19).
  The `[DKK]` columns and totals are shown in a currency set in `MCReporting.ini` instead of
  always kroner. Danmarks Nationalbank is then either replaced by a source with rates for any
  base, or kept as the go-between (site currency -> DKK -> home currency), which its DKK base
  allows. To be settled when the work starts.
- **Several price sites, in parallel** - moved into 1.1.0, see above; first planned for 1.2.0, with the second site. Agreed
  2026-12-13 (round 1, points 15b4, 17c and 17d). Today `PriceJob` prices one site (`_pricer`).
  - The exchange rates are fetched once, first; they are shared by every site.
  - Then each site runs its own loop over the albums at the same time (`Task.WhenAll`), with its
    own `RateLimiter`, its own client and its own order (albums that site never looked up first).
    The sites wait on their own rate limits, not on each other.
  - Pause, Resume and Stop act on every site at once. A site that fails does not stop the
    others; the closing message has a line per site.
  - The database is shared. `ReportDatabase` opens the file per call with a direct connection, which holds it alone,
    so two sites saving at once would find it in use: every call takes a lock per database file instead (one file
    in use; tests have one each). Confirmed by a test of two sites saving at the same time.
  - The `Get Prices` button shows the share of the whole job, so Discogs done of three sites
    fills a third. The dialog shows a line per site, such as `Discogs 304 / 963 (31 %)` - which
    is why the progress text carries the site's name.
- **Modern .NET** (Bent, 2026-12-28), together with LyricsFinder 1.5.0, which moves to the newest LTS of modern
  .NET. If MCReporting moves too, `SharedComponents` (`McWsProxy`, `Utility`) need only one target instead of both
  `net48` and modern .NET. Excel-DNA (1.9.0) can probably host a modern .NET add-in; to be checked when the time comes,
  also whether Excel then allows add-ins on more than one .NET runtime in the same process. See "Future" in
  `docs/LyricsFinder-design.md`.

## 1.2.0 - more columns and catalogue numbers

Agreed 2026-12-29 (session "MCReporting 1.2.0 Design and Forum Post", round 1, points 1a, 1b
and 1c). Raised by a forum user, who asked for `Date (release)`, `Publisher` and `Catalog #` on
`Albums` "also to better identify a version". Bent answered "considered for 1.2.0"; nothing is
promised. The columns stop being a fixed set, but Media and Borrowed keep their roles.

- **Extra columns (point 1a).** A new INI section names any number of columns for `Albums`,
  each taken from a field, a playlist or a playlist group. The section and its key names are
  settled when the work starts.
  - **A field** gives the album's value when all its tracks agree. When they do not, the row is
    marked red with an issue, as for mixed years. Fields are checked against MCWS `Library/Fields`,
    by name or display name, as `SourceField` and `BorrowedField` are.
  - **Date fields** come from MCWS as day numbers, like `Date`, so the field's type is read from
    `Library/Fields` and the value shown as a date. To be verified on a live MC that the type is
    there.
  - **A playlist** gives `✓` or an empty cell, as Borrowed does. **A playlist group** gives the
    name of the child the album is in, as Media does. The code for both exists; it is generalised.
  - Display only: extra columns are not part of the album key and not used by the price search.
  - A name that does not exist stops Refresh Data, so a typing error never silently empties a
    column.
  - **VBA:** the `Albums` columns are counted, not fixed. Banding, sorting by a double-click on a
    heading, the jump to `Prices`, the print width and the headings follow the number of columns.
    An existing workbook must come through the change, as with the collection value row in 1.1.0.
- **Media and Borrowed (point 1c)** keep their keys, `[Playlists]` SourcePlaylistGroup /
  BorrowedPlaylist and `[Fields]` SourceField / BorrowedField, and their meaning: Media is part of
  the album key, `Summary`, the pie and the Discogs format; Borrowed has its empty-or-`0` rule.
  They are laid out by the same column code as the extra columns. The INI of 1.1.0 must keep
  working unchanged, or the version would be 2.0.0.
- **Catalogue number (points 1b and 1c)** gets a role of its own: a key such as
  `[Fields] CatalogNumberField`, naming the user's field, since MC has no one field for it.
  - Its column appears when the key is set, in a fixed place after `Year`, as Media and Borrowed
    appear only when set. Naming the same field among the extra columns stops Refresh Data with an
    error, as two equal columns would.
  - **Price search:** an album with a catalogue number is searched on Discogs by `catno` first,
    to find the very release the owner has, instead of up to `MaxReleases` releases picked from the
    master by country and year. With no hit, today's search is used. The note on `Prices` says
    which way the release was found.
  - This also sidesteps titles carrying a suffix of the owner's own, such as `(2026 AP)`, and a
    reissue whose year is outside `Years`.
  - Catalogue numbers are written differently from place to place (`CAPA 015 SA`, `CAPA-015-SA`),
    so they are normalised before they are compared.
  - The catalogue number is part of a match's stored selection, so a match found before it was
    set is looked up again.
  - **Label (`Publisher`) gets no role in 1.2.0**: a catalogue number alone usually pins a release,
    and label names are written too differently to search by. It can be an extra column. If `catno`
    gives too many hits, the label may later pick among them.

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
- `MCReporting\README.md` sits next to the workbook. Since 1.1.0 it is short (point 7 under
  *1.1.0 scope, revised*): what it is, requirements, the download, the plain-text INI warning,
  links to the four wiki pages, and the Discogs and Tradera notices. Installing in detail, the
  settings and `core.hooksPath` live in the wiki.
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
