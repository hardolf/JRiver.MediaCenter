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
3. Open `MCReporting.xlsm` and click `Enable Content` in the yellow bar, so its macros can run.

Excel asks again after each new installation, as the workbook is then a new file. To stop the
question, you can make the folder a trusted location yourself: in Excel, `File > Options >
Trust Center > Trust Center Settings... > Trusted Locations > Add new location...`, and choose
`Documents\MCReporting`. Every macro workbook in that folder then runs without asking, so only
do this if you keep nothing else there.

Installing a new version keeps your old workbook as `MCReporting.<date>.xlsm`, so changes you
made to it are not lost. Close Excel before installing. Uninstalling, in `Settings > Apps >
Installed apps`, removes the workbook, the kept copies and the add-ins, but leaves the settings
file and the database.

## Settings

On first start MCReporting creates its settings file, opens it in Notepad and closes the
workbook. Fill it in, save it, and open the workbook again.

- The file is `Documents\MCReporting\MCReporting.ini`, and that is the only place settings are
  kept. If your Documents folder has been moved, the file follows it.
- `[McWs]` is required: the access key, URL, user name and password of the Media Center
  Library Server. You find them under `Tools > Options > Media Network` in Media Center.
- **The values are stored as plain text, the password included.** Keep the file private.
- `[Owner] Name` is printed at the top of every page. It is optional.
- `[Playlists]` names the playlist group whose child playlists give each album its media (CD,
  Vinyl, ...) and the playlist of borrowed albums. Change them to match your library.

## Using it

- The workbook opens on `Start`, which shows a pie chart of the albums per media.
- `Refresh Data` on `Start` or `Albums` reads Media Center into a local database, `Documents\MCReporting\MCReporting.db`.
- `Print Complete` on `Start` prints all three sheets as one job; `Print Pretty` does the same
  without the `Issues` column and the red marking.
  This takes a little while.
- Opening the workbook fills the sheets from that database, without contacting Media Center.
- Filter with the buttons in the table headings. To sort, **double-click a heading**; double-click
  it again to reverse the order. The sort commands in the filter menus do not work, because the
  sheet is protected.
- `Summary` counts the albums per media for the whole collection, whatever the filter shows.
- The workbook itself never stores your data. It is emptied before every save and refilled
  afterwards.
- Rows marked red have a consistency problem, described in the `Issues` column: a missing
  artist or album, files in no source playlist, tracks of one album that disagree on being
  borrowed, a year that is missing on some tracks, year 0 or a single track with another year
  than the rest, or tracks in more than one source playlist.
- An album whose tracks have different years, such as a compilation, shows the range in
  `Year`, for example `1965-1978`.
- Albums whose tracks are in no source playlist show the media `(none)`.

## For contributors

- Build `MCReporting.sln` in the repository root. The add-ins land in
  `MCReporting\MCReporting.AddIn\bin\<Configuration>\net48\publish\`, where the workbook finds
  them during development. When both Debug and Release exist, it loads the newer one. Excel
  keeps an add-in loaded until it closes, so restart Excel after a rebuild.
- The VBA code lives in `MCReporting\VBA\`: import `modMCReporting.bas`, and paste
  `ThisWorkbook.doccls` into the `ThisWorkbook` module.
- Enable the pre-commit hook once per clone: `git config core.hooksPath .githooks`. It rejects
  a commit if a staged MCReporting workbook holds any data.
- `MCReporting\Installation\BuildSetup.cmd` builds the solution in Release and compiles
  `Output\MCReportingSetup.exe`; the release steps are in `MCReporting\Installation\ReadMe - Release.txt`.
  The version is `<Version>` in `MCReporting.AddIn.csproj`, and nowhere else.
