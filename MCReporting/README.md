# MCReporting

An Excel workbook that lists the music albums in your JRiver Media Center library, ready to
filter, sort and print. It only reads from Media Center and never changes anything there.

## Installing

1. Download the release zip.
2. **Before extracting it**, right-click the zip, choose `Properties`, tick `Unblock` and click
   `OK`. Office blocks macros and add-ins in files downloaded from the internet; unblocking the
   zip first means the extracted files are not blocked.
3. Extract `MCReporting.xlsm`, `MCReporting.xll` and `MCReporting64.xll` into one folder.
4. Open `MCReporting.xlsm` and allow macros.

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
- `Refresh Data` on `Start` reads Media Center into a local database, `Documents\MCReporting\MCReporting.db`.
  This takes a little while.
- Opening the workbook fills the sheets from that database, without contacting Media Center.
- Filter with the buttons in the table headings. To sort, **double-click a heading**; double-click
  it again to reverse the order. The sort commands in the filter menus do not work, because the
  sheet is protected.
- `Summary` counts the albums per media for the whole collection, whatever the filter shows.
- The workbook itself never stores your data. It is emptied before every save and refilled
  afterwards.
- Rows marked red have a consistency problem, described in the `Issues` column: tracks of one
  album that disagree on year or on being borrowed, or that are in more than one source playlist.
- Albums whose tracks are in no source playlist show the media `(none)`.

## For contributors

- Build `MCReporting.sln` in the repository root. The add-ins land in
  `MCReporting\MCReporting.AddIn\bin\<Configuration>\net48\publish\`, where the workbook finds
  them during development.
- The VBA code lives in `MCReporting\VBA\`: import `modMCReporting.bas`, and paste
  `ThisWorkbook.doccls` into the `ThisWorkbook` module.
- Enable the pre-commit hook once per clone: `git config core.hooksPath .githooks`. It rejects
  a commit if a staged MCReporting workbook holds any data.
