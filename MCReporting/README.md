# MCReporting

An Excel workbook that lists the music albums in your JRiver Media Center library, ready to
filter, sort and print. It only reads from Media Center and never changes anything there.

## Installing

1. Download `MCReportingSetup.exe` from the newest release at
   https://github.com/hardolf/JRiver.MediaCenter-MCReporting/releases and run it. It needs no
   administrator rights.
2. It installs `MCReporting.xlsm`, the add-ins `MCReporting.xll` and `MCReporting64.xll`, this
   README and the release notes into `Documents\MCReporting\`, and adds MCReporting to the Start
   menu.
3. Open `MCReporting.xlsm` - leave `Open MCReporting` ticked on the installer's last page, or use
   the Start menu - and click `Enable Content` in the yellow bar, so its macros can run.

Excel asks again after each new installation, as the workbook is then a new file. To stop the
question, you can make the folder a trusted location yourself: in Excel, `File > Options >
Trust Center > Trust Center Settings... > Trusted Locations > Add new location...`, and choose
`Documents\MCReporting`. Every macro workbook in that folder then runs without asking, so only
do this if you keep nothing else there.

Installing a new version keeps your old workbook as `MCReporting.<date>.xlsm`, so changes you
made to it are not lost. Close Excel before installing.

Some security programs, such as Norton's Ransomware Protection, do not let the installer change a
workbook in Documents. The installer then leaves your old `MCReporting.xlsm` as it is and installs
the new one beside it as `MCReporting <version>.xlsm`, which its last page tells you. In
`Documents\MCReporting`, rename or delete the old `MCReporting.xlsm`, then rename the new one to
`MCReporting.xlsm`; the Start menu opens that name.

Norton may show "We've just protected your file" during an upgrade, as the installer tries to
replace your workbook `MCReporting.xlsm`. Choose `Keep blocking`: the installer then puts the new
workbook beside the old one, as described above.

Uninstalling, in `Settings > Apps > Installed apps`, removes the workbook, the kept copies and the
add-ins, but leaves the settings file and the database. Such security programs may make it leave
the workbooks too; delete them yourself.

## Settings

On first start MCReporting creates its settings file, opens it in Notepad and closes the
workbook. Fill it in, save it, and open the workbook again.

- The file is `Documents\MCReporting\MCReporting.ini`, and that is the only place settings are
  kept. If your Documents folder has been moved, the file follows it.
- `[McWs]` is required: the access key, URL, user name and password of the Media Center
  Library Server. You find them under `Tools > Options > Media Network` in Media Center.
- **The values are stored as plain text, the password included.** Keep the file private.
- `[Owner] Name` is printed at the top of every page. It is optional.
- `Media` and `Borrowed` are optional columns. Leave their settings empty, and the columns are
  not shown. Each column takes its values either from a playlist or from a Media Center field,
  never both:
  - `[Playlists] SourcePlaylistGroup` is a playlist group whose child playlists name the media:
    a file in its child playlist `CD` is a CD. `[Playlists] BorrowedPlaylist` holds the borrowed
    files.
  - `[Fields] SourceField` is a field that holds the media; `[Fields] BorrowedField` a field
    that marks borrowed files (empty or `0` means not borrowed). They can be fields of your own,
    added under `Tools > Options > Library & Folders > Manage Library Fields` in Media Center.
  - A playlist or field that does not exist stops `Refresh Data` with a message naming it.
    Changes take effect at the next `Refresh Data`.

## Using it

- The workbook opens on `Start`, which shows a pie chart of the albums per media.
- `Refresh Data` on `Start` or `Albums` reads Media Center into a local database, `Documents\MCReporting\MCReporting.db`.
- `Print Report` on `Start` prints `Start`, `Albums` and `Summary` as one job. Check
  `Include Prices` to print the prices too, and `Include Notes and Issues` to print the `Notes`
  and `Issues` columns and the red marking.
  This takes a little while.
- Opening the workbook fills the sheets from that database, without contacting Media Center.
- Filter with the buttons in the table headings. To sort, **double-click a heading**; double-click
  it again to reverse the order. The sort commands in the filter menus do not work, because the
  sheet is protected.
- Double-click an album on `Albums` to jump to it on `Prices`, and its artist or album on `Prices`
  to jump back. It works when neither sheet has a filter, or both have the same one.
- `Summary` counts the albums per media for the whole collection, whatever the filter shows.
  Without the `Media` column it shows only the total, and `Start` has no pie chart.
- Two copies of an album are two rows: they differ in `Media`, or, without that column, in the
  folder they are in.
- The workbook itself never stores your data. It is emptied before every save and refilled
  afterwards.
- Rows marked red have a consistency problem, described in the `Issues` column: a missing
  artist or album, files without media, tracks of one album that disagree on being borrowed,
  a year that is missing on some tracks, year 0 or a single track with another year than the
  rest, or tracks with more than one media.
- An album whose tracks have different years, such as a compilation, shows the range in
  `Year`, for example `1965-1978`.
- Albums whose tracks have no media show the media `(none)`.

## For contributors

- Build `MCReporting.sln` in the repository root. The add-ins land in
  `MCReporting\MCReporting.AddIn\bin\<Configuration>\net48\publish\`, where the workbook finds
  them during development. When both Debug and Release exist, it loads the newer one. Excel
  keeps an add-in loaded until it closes, so restart Excel after a rebuild.
- The VBA code lives in `MCReporting\VBA\`: import `modMCReporting.bas`, and paste
  `ThisWorkbook.doccls` into the `ThisWorkbook` module.
- Enable the pre-commit hook once per clone: `git config core.hooksPath .githooks`. It rejects
  a commit if a staged MCReporting workbook holds any data, or if Visual Studio has reformatted
  a VBA file as VB.NET; turn off `Pretty listing (reformatting) of code` for Visual Basic there.
- `MCReporting\Installation\BuildSetup.cmd` builds the solution in Release and compiles
  `Output\MCReportingSetup.exe`; the release steps are in `MCReporting\Installation\ReadMe - Release.txt`.
  The version is `<Version>` in `MCReporting.AddIn.csproj`, and nowhere else.
