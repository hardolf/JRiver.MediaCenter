# LyricsFinder - design decisions and plans

Status: decisions agreed, work on 1.4.1 started 2026-12-15. First written 2026-12-15, after the first
user report on 1.4.0. The architecture itself is described in `solution-overview.en.md`.

## Principles

- **LyricsFinder must be able to run unattended.** A feature that needs the user to fetch or
  paste a lyric by hand is not a substitute for a lyric service.
- **Prefer documented APIs.** A service that answers with a CAPTCHA or a bot challenge is not
  circumvented, and a site's `robots.txt` is respected.
- **Check every lyric service before a release.** 1.4.0 shipped with three dead services.

## Lyric services, status 2026-12-15

| Service | Finding | Decision |
|---|---|---|
| AZLyrics | `search.azlyrics.com` no longer exists in DNS. The site is alive, but `robots.txt` bars `/search/`, and a plain HTTP request gets a CAPTCHA page. | Remove in 1.4.1, no scraper |
| ChartLyrics | API gives 404, main site is an empty nginx | Remove in 1.4.1 |
| Lololyrics | API gives 404 also for a real lookup, main site is alive | Remove in 1.4.1 |
| CajunLyrics | Works, but rate limited (see 1.4.1) | Keep and fix in 1.4.1 |
| Musixmatch | Works. No free plan on the price page; the cheapest is $49 a month. | Keep, correct the texts |
| STANDS4 | Blocked by bot protection on their side; support has been contacted. 2026-12-21: the API answers again (no WAF challenge, and Richard Martin used up his daily limit), but Bent got 403 Forbidden from both `abbreviations.com/services/v2` and `lyrics.com/lyric/…` during a search, while curl got 200 at once. 2026-12-22: the 403s were their rate limit, hit by the many lyric pages of a manual search (see "Limit the hits per search"); .NET's own `HttpClient` gets 200 too | Keep, await their answer |
| LRCLIB | Free, no key, documented JSON API | Add in 1.4.1 |
| lyrics.ovh | Free, no key; one lookup took 5 seconds and no uptime promise was found | Opted out 2026-12-19, see Considered and rejected |
| Genius | The API returns a link to the song page, not the lyric | Not used |

## 1.4.1

### Services

- **Add LRCLIB.** Built 2026-12-17. Documentation: <https://lrclib.net/docs.md>.
  - **One request per item**, `/api/search` with title and artist. It returns up to 20 records with the complete
    lyric in `plainLyrics`, which is `null` for instrumental tracks. `/api/get` is not used: without a duration it
    may return a live version. `syncedLyrics`, the karaoke version, is not used: of 120 records in six searches,
    none had only that one.
  - **An automatic search** takes a record only if artist and title match. A note such as "(Remastered 2011)" is
    ignored, "(Part 2)" is not. The nearest duration wins, then the album. MCWS writes the duration with the
    decimal separator of Windows, e.g. `198,426`.
  - **A manual search** shows every different lyric. Which songs fit is decided by the rule for all services, see below.
  - **The `User-Agent` names LyricsFinder**, its version and the repository, as LRCLIB requires. The other
    services still get the old one.
  - **Pause:** 700 ms, as the limit is about 90 requests a minute per IP address. The optional `Lrclib-App-Id`, set
    in the lyric service form, gives about 180, so the pause is then 350 ms.
  - **Active from the start**, also after an upgrade, as it needs no key. It is first in the list of a new
    installation and last in an existing one.
  - Coverage in a few samples: ABBA, Scooter, Kim Larsen and Gasolin' were found, TV-2 and
    Beausoleil were not.
- **Limit the requests per service.** Built 2026-12-17 in `RequestThrottle` and `AbstractLyricService`, for all services.
  - One request at a time per service, also when several items are searched at once. The pause is the longer of the
    service's own and "Delay between searches" in the options.
  - On 429, and on 503 with `Retry-After`, it waits as asked plus 10-30%, at most 60 seconds, and sends the request
    up to three times. After that, 429 suspends the service for the session.
- **Move AZLyrics, ChartLyrics and Lololyrics** to `LyricServices.Old`. Done 2026-12-15. Services are
  loaded from the DLLs in the program folder, and an upgrade from 1.4.0 left the three DLLs there, so
  `Setup.iss` now deletes them (`[InstallDelete]`). Zip users must delete them by hand; the release
  notes say so.
  - **The saved settings of a service without a DLL are kept** in the data file and written back, except for the services
    we have removed ourselves (`_retiredLyricServiceTypes`). Done 2026-12-17. 1.4.0 deleted them all, so one start without
    the DLLs cost Bent the Musixmatch API key. **Add a service to that list when it is removed in the future.**
  - If no services are found at all, a message says so at the start.
- **Fix CajunLyrics.**
  - Use `https://`. Done 2026-12-17, for Musixmatch too, which got the user's API key unencrypted. CajunLyrics
    redirects `http://`, so every lookup cost two requests. An address saved in the data file is corrected at the
    start if `http` is its only difference from `App.config`. There is no fallback to `http://`.
  - Pause of 1.5 seconds between requests. Done 2026-12-17. After about 10 quick requests the site answers 429 with a
    wait of 10 seconds. A pause of 1 second was not enough, while 14 requests with 1.5 seconds went through.
  - Compare artist and title, see below. The site answers with up to 25 songs that only share a word with the request,
    even when the artist is included, so "Cass Elliot Dialogue" got a Hank Williams Jr. lyric.
- **One rule for which songs fit, for all services.** Done 2026-12-17: `SelectMatchingSongs` in `AbstractLyricService`,
  which each service calls with its own results, as only the service knows where the artist and title are.
  - The title must always match. A note such as "(Live)" or "(w/ Cass Elliot)" is ignored, "(Part 2)" is not.
    "(Part 2)", "(Part2)" and "(Pt. 2)" are the same. A CD number, e.g. "(CD 1)", is ignored like "(Live)", as it only tells
    where the song is, while the parts of a song have different lyrics. Agreed 2026-12-17.
    The note is left out of the request too, as LRCLIB found nothing with "(w/ Barry McGuire)" in the title.
  - **"Search all" also requires the artist**, as nobody checks the lyric there. LRCLIB finds nothing without an artist;
    the other services then accept the title alone.
  - **A manual search** shows songs by other artists too, after those by the right one, e.g. for a Bob Dylan song sung by
    Joan Baez. So it also searches for the title alone. "Strict search only" leaves the other artists out.
  - Musixmatch now only gets the lyrics of the fitting tracks that have one (`has_lyrics`). Before, one item could cost 11
    requests of the daily limit.
- **A summary of the requests in the log after "Search all".** Done 2026-12-17: for each service the number of requests,
  the average answer time, and how often and how long it asked us to wait. The progress is only logged for each 10%.
- **Musixmatch: check the status of the lyric request too.** Fixed 2026-12-17. Musixmatch mailed Bent that the daily limit
  was exceeded, but a run after that logged no failures. Only the search for the track checked the status in the JSON
  header, so a rejected lyric request looked like "Not found". 401, 402 and 429 now suspend the service there too. 403 is
  only a failure there, as it may be about that track alone.
- **Musixmatch limits only the lyrics:** 500 `track.lyrics.get` a day with Bent's Basic Plan, and no limit on
  `track.search`, according to the dashboard 2026-12-17. The number is not in the code, as it may depend on the plan;
  LyricsFinder reacts to the status that Musixmatch answers.
- **Musixmatch texts:** the mention of free requests and 30% of the lyrics is removed from `ReadMe.txt`,
  `ReadMe - Developer.txt` (2026-12-17) and the wiki clone (`Lyric-Service-List`), which is pushed on the release day.

### Errors found in the first user report

Reported by markf2748 on the JRiver forum, 2026-12-15:
<https://yabb.jriver.com/interact/index.php/topic,120908.0.html>

- **One failing service stops the whole "Search all".** Fixed 2026-12-17.
  - A failing service no longer stops the search. One that fails 3 times in a row is left out of the rest of that
    search (`SearchFailures`), but is not suspended, as the network may just have been down. A clear rejection (wrong
    key, quota, bot protection) still suspends the service for the session.
  - There are no messages during the search, as it must be able to run unattended. One message at the end names the
    services that dropped out. Single failures are only logged and counted in the status line.
  - An item that no service could answer gets the status "Error", not "Not found". When no services are left, the
    search stops, and the remaining items stay unprocessed.
  - When a lyric is found, the requests still running for that item are canceled. With one request at a time per
    service, they would otherwise pile up in front of the next items.
  - The option "Serial service requests" never saved any requests, as all services were called at once. Now they are
    called one at a time until the first hit.
- **HTTP 500 in the item information window.** Fixed 2026-12-17. When "Include calculated fields" is saved as
  checked, `ItemInfoForm_LoadAsync` sets the check mark before the fields are fetched. The
  `CheckedChanged` event then runs `FillData` with no `Key` field, and MCWS is asked for
  `File=-1`. Reproduced by Bent.
- **A service without its API key fails instead of being skipped.** Fixed 2026-12-17. Musixmatch answered 401 in the
  log of a second user, Richard Martin, on 2026-12-16. Musixmatch and STANDS4 are now skipped while their key is
  missing (`MissingSettingText`). The message after "Search all" and the status line of the lyric window say so.
  - Being skipped must not be silent, as the user expects an active service to be used (Bent). "Search all" asks before it
    starts and lists all such services, the log names them, and the Lyric Services window shows them in red with an icon.
    The window opens with the first of them selected.
- **Crash when closing.** Fixed 2026-12-17. The timer that polls Media Center was waiting for an answer while the window
  closed, and then used images that were disposed. Closing now stops the timers first, and a waiting timer event ends
  without touching the window. When Windows kills the process, no code can run, but then the timers are gone too.
- **A missing data file at the first start is logged as an error.** Fixed 2026-12-17. It is normal for a new
  installation and should be logged as information.

- **The options window could not be closed at the first start.** Fixed 2026-12-17. Every empty connection option kept the
  focus, so only the X in the title bar worked, and then an error window came. Now the window can always be closed, after a
  warning that names the missing options. LyricsFinder stays open without a connection, and the status line tells what to do.
  Media Center is not closed, as the plug-in is only a guest there.

### Projects and tests

- **New projects are SDK-style.**
- **The live tests of the lyric services are in `Tests\LyricServices.LiveTests`**, one class per service.
  Done 2026-12-15. `LyricsFinder.Tests` stays free of network access.
- **The network-free tests of the lyric services are in `Tests\LyricServices.Tests`.** Added 2026-12-17 with LRCLIB.
  A test version of the service overrides `SendHttpGetAsync` and returns fixed answers. The other services can follow.
- **Convert the existing projects to SDK-style**, in two steps:
  - Before LRCLIB: `LyricsFinder.Tests`, the three remaining services and `SharedComponents`. Done 2026-12-16.
    `McWsProxy` and `Utility` wait for the MCReporting 1.1.0 release, as MCReporting uses them too.
  - Last: `LyricsFinderCore`, `LyricsFinderExe`, `LyricsFinderPlugin`, `Documentation` and `Installation`.
    This needs a full release build and a trial installation of both setups. Moved to 1.4.2 (Bent, 2026-12-18).
- **Macros in the build events:** `$(TargetDir)`, `$(TargetName)` and `$(ProjectDir)` are empty where an SDK-style
  project sets its build events. The old pre-build `del /s /q "$(TargetDir)*.*"` would then delete from another folder
  than intended, so leave it out when converting; the post-build events use the `$(MSBuildProject...)` macros instead.
- **Converted projects do not need the `NetAnalyzers` package.** They use the analyzers of the .NET SDK
  (`EnableNETAnalyzers`). The old projects keep the package until they are converted, so its update of 2026-12-15 waits.
- **`MessageInspection` and `HtmlAgilityPack` stay for now.** No service in the solution uses them after the
  move: `MessageInspection` logs WCF/SOAP messages, which only ChartLyrics had. Decision postponed.

### Unreadable text in the main grid

Reported by the same user, and reproduced by Bent on 2026-12-16 with the built-in skin `Black on Black`
in Media Center 36: the rows are white on white, and only the selected row can be read.

- **Cause:** the main grid has no text colour of its own, so it takes the light one of the host, while its
  background is always the Windows window colour.
- **Fix**, made 2026-12-17: `ForeColor` and `BackColor` are set explicitly in `LyricsFinderCore`, from which the other
  controls take theirs, and in the rows of the main grid. Without it, the
  text of the `Start search all` button was also missing with this skin.
- **The colours are fixed, independent of the skin** (Bent, 2026-12-16). Test with `Black on Black` and one light
  skin; testing them all is not worth it, as each one needs a restart of Media Center.
- **Not for 1.4.1:** letting LyricsFinder follow the colours of the skin, see 1.4.2.

### Carried over from 1.4.0

- **Unsigned `Utility.dll` in the LyricsFinderFiles zip.** `Installation\Program.cs` packs
  `Build\LyricServices` first and skips duplicates, so the zip gets the copy that is never
  signed. Reorder the source folders, or let `BuildSetups.cmd` sign it. Done 2026-12-19: the order is now `Plugin`,
  `Standalone`, `LyricServices`. The duplicates (`Utility.*`, `Newtonsoft.Json.*`) were byte-identical in all three
  folders, so the zip holds the same files as before, only the signed copies. `Installation.exe` also deletes every zip in
  `Release\` before packing (Bent, 2026-12-19), so an old version cannot be published by mistake; `ReleaseArchive` keeps them.
- **`BuildSetups.cmd` has no log.** Use the pattern from MCReporting. Done 2026-12-19, with two differences: the log is
  `Installation\BuildSetups.log`, not in `Output\`, which `Installation.exe` packs into both zip files; and it only waits for
  a key on failure when its window was opened for it (`%cmdcmdline%` names the script), so the post-build event never hangs.
  - `BuildRelease.cmd` logs too (Bent, 2026-12-19, after a warning about a test platform scrolled away): MSBuild's own file
    loggers write `Installation\BuildRelease.log` (normal) and `BuildRelease.warnings.log` (warnings and errors only), so the
    window shows the same as before. The unused `BuildRelease.txt` is gone.
  - The first log had 0 warnings; the "test platform" line was `del` saying "Could Not Find" for
    `Microsoft.VisualStudio.TestPlatform*.*`, a cleanup of files no longer built, like 10 more such lines. The cleanup
    deletes in the post-build events of LyricsFinderCore, -Exe, -Plugin and Installation are now `if exist … del` (and
    `for /r … do del` for the recursive one), so the log only shows real problems; `2>nul` was not used, as it would also
    hide e.g. "Access is denied". `BuildSetups.cmd` needed nothing: its only such delete already has `if exist`.
- **Versioned migration backup:** `LyricsFinder.pre-<version>.xml`, and rename an existing
  `pre-migration.xml` to `pre-1.4.0.xml`. Done 2026-12-19. The version is that of the running LyricsFinder (major.minor.build),
  so 1.4.1's https correction of a 1.4.0 data file gets a backup of its own. The rename runs at every start, right after the
  `.bak` copy, and touches neither file if both exist. Tests in `LyricsFinder.Tests` (`MigrationBackupTests`), which now
  references `LyricsFinderCore`.
- **`ReadMe - Release.txt` step 6c:** submit to Norton only if it blocks or flags a file. Done 2026-12-19.

### Moved back from 1.4.2

Bent, 2026-12-19, after the four items carried over from 1.4.0 were done. A fourth item, lyrics.ovh, was built and then
opted out the same day; see Considered and rejected.

- **Search queue and grid access.** Moved to 1.4.2 on 2026-12-18, as no user has noticed it, and back. The `Queue<int>` is
  shared by several workers, which also write to the grid. Use a `ConcurrentQueue` and explicit marshalling to the UI
  thread.
  - Done 2026-12-19. The real risk was not a `ConfigureAwait(false)` in a callee, which does not affect the worker's own
    awaits, but a missing WinForms synchronization context: the plug-in lost it after the first modal dialog until
    ccee496, and the workers then ran on thread-pool threads.
  - `ConcurrentQueue<int>` with `TryDequeue`/`TryPeek`. Each worker touches the grid in two synchronous blocks per item,
    read and mark before the search, write the result after it, through `RunOnUiThread` (`Invoke` when needed). The
    search and the logging stay outside; `StatusMessageAsync` was split so the status text part (`ShowStatusText`) can
    run inside a block.
  - The `IsDataChanged` getter no longer sets `FileSaveMenuItem` and `DataChangedTextBox`. As `EnableOrDisableToolStripItems(true)`
    enables File > Save with the rest of the menu, and a later getter call used to reset it, that method now sets
    File > Save from `_isGridDataChanged` itself.
  - No release note (Bent): nothing the user sees changes.
  - Added 2026-12-19 for Bent's test: after "Search all" the log has a line under the final status with the count of
    every status in the grid, also those with 0 (`GetGridStatusSummary`), so its numbers can be checked; the grid allows
    only one selected row, so it cannot be copied out and counted.
  - Done 2026-12-19 (Bent, 4c): a service that is suspended or left out during "Search all" gets a notice at once
    (`NoticeDroppedServicesAsync`, after each song), so the user need not wait for the message at the end, which stays.
    The notice line now holds several notices, one on each line (`AddNoticeAsync`, `RemoveNotice`, `ClearNotices`; a
    `WrappingStatusLabel`); the connection notice is removed alone when the search is over, and the next "Search all"
    clears them all. Services suspended before the search get no notice.
- **Log files in UTF-8.** Found in Bent's test of the search queue, 2026-12-19: æ, ø and å in the Musixmatch debug lines
  showed as codes in Notepad++. The logs were ANSI (Windows-1252), as `Log4net.*.xml` named no encoding; Notepad++ guessed
  UTF-8 on the pure ASCII start and showed the ANSI bytes as codes. Done 2026-12-19: `<encoding value="utf-8" />` on
  all four appenders, which writes a BOM at the start of a new file; a file already in ANSI gets UTF-8 appended until it
  rolls over the next day.
- **Dialogs on the other screen.** Found in Bent's plug-in test, 2026-12-19, with Media Center on the second screen: four
  dialogs had no owner, so Windows placed them, mostly on the primary screen, where they are easily missed while
  LyricsFinder waits. Done 2026-12-19: the "Data is changed" question of `ReloadPlaylistAsync`, Help > About, the item
  information window and the log-file dialog now get LyricsFinder as owner; `Logging.ShowLogDir(IWin32Window)` is a new
  overload, the old one stays. Left without an owner: the unhandled-exception box and the plug-in's "Fatal plugin error",
  as they may run on any thread or while LyricsFinder is failing.
- **Connect again when the connection options are changed.** Agreed 2026-12-17. Today they are
  only read at the start, so a change in Tools > Options needs a restart.
  - Done 2026-12-19. The Options window still asks "Do you want to use the new values?" when a value is changed, and only
    Yes saves them; only then, and only if one of the four connection options differs, does LyricsFinder call
    `McRestServiceClient.Init` again (`InitConnection`) and reload the playlist with a reconnect (Bent: always ask first).
  - Unsaved changes in the grid: the reload asks as before; if the user keeps them, the new options are used at the next
    File > Reload. Incomplete options give the "Not connected" status line, which no longer asks for a restart.
  - During "Search all" (Tools > Options is not disabled then) nothing changes until the search is over; its `finally`
    then connects again (`_isConnectionChangePending`). The notice has its own status line (`NoticeStatusStrip`, hidden
    otherwise), as the progress of the search overwrote it in the status line at once (Bent's test, 2026-12-19).
  - A short message instead of the technical error report (Bent, 2026-12-19), as a typo in the options now leads straight
    to a connection attempt: `ConnectionProblem.GetUserMessage` recognizes "cannot reach" (refused connection, unknown host,
    timeout) and 401 (user name or password), and `ReloadPlaylistAsync` shows its text; the full report is still logged.
    Other failures keep the technical report. Tests in `LyricsFinder.Tests` (`ConnectionProblemTests`).
  - Found on the way and fixed 2026-12-19 (Bent): `OptionForm_FormClosingAsync` is `async void` and set `e.Cancel = true`
    after `await SaveAsync()` when saving failed, which is too late, so the window closed anyway despite "try again". Now
    Yes keeps the window open first, and a successful save closes it with `BeginInvoke(Close)` and `_isSaved`.
- **The retry without parentheses wastes requests.** Found 2026-12-18: `ProcessAsyncWrapper` searches again with all
  parenthesized text removed when an item is not found and its artist, album or title holds a parenthesis. The album is
  not part of any service's search, and notes such as "(feat. ...)" are already removed by `RemoveRecordingNote`, so such
  a retry sends the same request again: 3 of 17 searches in a test. Proposal: retry only
  when the artist or the title that is actually sent changes.
  - Done 2026-12-19 in `SongMatcher.GetRetryItem`: it returns `null` when the artist and `RemoveRecordingNote` of the title
    would be unchanged, and `ProcessAsyncWrapper` then makes no retry. The album no longer triggers a retry and is kept as
    it is, as LRCLIB and STANDS4 use it to choose. A part number such as "(Part 2)" is kept in the retry's title: before,
    the songs found were compared with the title without it, so the lyric of another part could be taken.
    Tests in `LyricServices.Tests` (`SongMatcherTests`). `McMplItem.CloneAndRemoveParenthesizedText` is no longer used,
    but stays, as it is public in `McWsProxy`.

## 1.4.2

Moved to 1.4.3 (Bent, 2026-12-26): converting the last projects to SDK-style, remembering the position and size of
each window, following the colours of the skin in the plug-in, and removing `LyricElementHost`. Also "Search all"
taking a lyric by another artist with its own status (Bent, 2026-12-26), whose line is taken out of the release notes.

Also for 1.4.3 (Bent, 2026-12-28, after markf2748's forum Reply #58):
- **No empty error logs.** log4net creates `LyricsFinder.Plugin.error.log` at the start, so every day the plug-in runs
  leaves an empty error log. Create it only when there is something to write.
- **"Skip this version" in the update reminder,** so the same version is not offered at every start.
- **STANDS4: recognize "Lyrics currently unavailable".** Found 2026-12-28 in the release check of 1.4.2: the STANDS4
  API still answers, but every STANDS4 (lyrics.com) lyric page shows "Lyrics currently unavailable…" instead of
  `<pre id="lyric-body-text">`, with any User-Agent and also in a browser. LyricsFinder then reports each song as not
  found without a word. A known issue in the 1.4.2 release notes. STANDS4 support answered on 2026-12-31: licensing
  restrictions, availability may vary by country, and the API offers no lyric text. It is per song: on 2027-01-02,
  12 of 15 STANDS4 (lyrics.com) pages tried had the text again, while Hotel California still showed the message. So
  recognize the text per page and do not suspend the service (Bent, 2027-01-02, replacing "suspend for the session" of
  2026-12-28). When the first page of a song shows "Lyrics currently unavailable", skip its other pages with the same
  title and artist in that search, and report the song as "withheld by STANDS4 (lyrics.com), licensing" rather than
  not found (Bent, 2027-01-02). Measured that day: "Dimples" (Spencer Davis Group) is withheld, and each "Search all"
  fetched its ~20 pages, the largest single share of the page requests; after ~130 pages in 5 minutes, the third run
  got two 403s from STANDS4 (lyrics.com), the rate limit of 2026-12-22.
- **The request count mixes API calls and lyric pages.** "Req. today" in the Lyric Services window and the summary
  after a search count every `HttpGetStringAsync` call, so the API calls and the fetched lyrics.com pages alike, while
  STANDS4's daily limit counts only its API calls. Richard Martin (forum Reply #54 and #61, 2026-12-27/28) therefore
  compared "23 requests" with the limit of 100. Count the API calls separately, or name the column after what it
  counts (Bent, 2026-12-28).
  Decided 2027-01-02 (Bent): "Req. today" and "Req. total" count only the API calls; the STANDS4 (lyrics.com) page
  fetches are not counted there. The summary after a search shows the pages on their own, e.g. "26 requests (+60
  pages)", because the pages are what hits the STANDS4 (lyrics.com) rate limit (403). The counters are only shown, not
  checked against a limit, and `RequestCountToday`/`RequestCountTotal` keep their names, so the XML schema is
  unchanged. Only STANDS4 fetches pages; the other services are not affected.
- **A title ending in "in'" is searched again with "ing"** when the first search finds nothing, e.g. "California
  Dreamin'" (0 results from the STANDS4 API) as "California Dreaming" (72), like the second search without the text in
  parentheses. Found 2026-12-28; may help the other services too (Bent: an improvement in any case).
- Kept (Bent): the update check still runs at every start by default (`UpdateCheckIntervalDays` 0). A longer interval
  only applies to new data files and would delay the news of a fix.

Still in 1.4.2 (Bent, 2026-12-26, "the full monty"): seven lines of the release notes, written ahead in the planning
commit 5f5a89b, describe what is not built yet, and all of it but "Search all" by another artist is built before the
release: the title of the Options dialog and the shortcut keys of the grid's context menu, own icons for "Start search
all" and "Start play", the toolbar buttons, and remembering the last playlist together with the playback from another
playlist. Then the release tasks (wiki text on the result order,
lyrics.ovh in the announcement).

Known limitations, moved to 1.4.3 (Bent, 2026-12-26), found when the display's scale was changed from 125 % to 150 %
while the standalone version ran with a lyrics window open. Both are rare, and the main window lays itself out right
once the lyrics window is closed:
- The main window's frame grew with the new scale, but its grid and status line kept the old width, leaving an empty
  strip on the right, until the lyrics window was closed.
- After that, a white rectangle stayed in the top right of the main window, right of the play control's slider,
  around "0:00 / 2:40 - 1 of 26": a surface that was not painted again.

Found 2026-12-26 and fixed: "Playlist data changed", a `ToolStripTextBox`, got a wrong font after a change of scale,
too large with `ScaleToolStripItemFontsForDpi` (now skips `ToolStripControlHost`) and too small without it, as Windows
Forms scales such an item's font wrongly itself. It now takes the bottom bar's font in bold (`ApplyDataChangedFont`).
Not seen in the many earlier scaling tests, as the box is only shown when there are unsaved changes: **in a scaling
test, first change a lyric (one character is enough) or run a "Search all" that finds one, so every field is shown.**

- **Convert the last projects to SDK-style:** `LyricsFinderCore`, `LyricsFinderExe`, `LyricsFinderPlugin`,
  `Documentation` and `Installation`. Moved from 1.4.1 (Bent, 2026-12-18); needs a full release build and a trial
  installation of both setups. Moved on to 1.5.0 (Bent, 2026-12-28), as part of its new structure, as it cannot be done
  and tested quickly: a COM-visible user control with designer and resx files, the plug-in's `COMReference`, the
  build events and the Inno Setup step, `Deterministic` against `GetLinkerTime`, then a release build and a trial
  installation of both setups.
- **Songs by other artists in "Search all".** Agreed 2026-12-17. If no service finds the song by the right artist, take
  the lyric of the same title by another artist, unless "Strict search only" is set. Moved to 1.4.3 (Bent, 2026-12-26),
  and it is not settled that it should be built at all: Bent is not sure it is a good idea.
  - Such items get their own status, e.g. "Found, other artist", so they can be checked, as songs with a common title
    such as "Angel" may get a wrong lyric.
  - It must be a second round, after all services have looked for the right artist. It costs extra requests for every item
    without a hit.
- **Follow the colours of the skin in the plug-in.** Added 2026-12-17. Fixed colours do not last, as custom skins are so
  popular (Bent). First find out whether Media Center passes its colours on to a plug-in, or whether they can be
  read from the skin. May be postponed further.
- **Musixmatch counts each returned track as a "Track" hit.** Proven 2026-12-18 with a debug line in `SearchTracksAsync`:
  17 `track.search` calls returned 54 tracks, and the dashboard showed Track 54 (as `/track.get`), Lyrics 8 = the lyrics
  found. The Basic plan lists "5k total calls / day" and 500 lyrics calls a day; the dashboard shows no limit for Track.
  Unknown whether the 5k total counts calls or hits; with hits, a "Search all" of about 700 songs may reach it. A
  rejection suspends the service for the session, so nothing breaks. Nothing changed in 1.4.1 (Bent); if needed later,
  ask Musixmatch, or limit the search with `page_size`.
  - Settled 2026-12-19 and moved to 1.4.1 (Bent): the limit counts returned tracks. Bent's tests that day made 934
    `track.search` calls, which returned 4,892 tracks (dashboard Track 5,545 in 24 hours), and Musixmatch sent its
    over-quota warning, far below 5,000 calls. Only 1,304 of the tracks had lyrics; 355 calls returned a full page of 10.
  - Done 2026-12-19, after reading docs.musixmatch.com: `f_has_lyrics=1` on both searches (returns only tracks with lyrics,
    which were the only ones used), and `page_size=5` on the title-only search for other artists (default 10). Test in
    `MusiXmatchServiceTests`. To check: one "Search all" the next day, comparing the log with the dashboard.
  - Checked 2026-12-20, one "Search all" with all services and "Overwrite existing lyrics": the log shows 679
    `track.search` lines returning 2,796 tracks (2,259 with lyrics); the dashboard ended at Track 2,537, Lyrics 248 of
    500 a day and Other 162, 2,947 in all. Track still follows the returned tracks, not the calls. The dashboard lags
    about an hour. `f_has_lyrics=1` only cut the tracks per call from 5.2 to 4.1, as Musixmatch fills the page with
    other tracks that have lyrics; the artist search still uses the default page of 10. Bent's playlist is only an
    example: user texts describe the limit in general terms, not by his counts.
- **Limit the hits per search** (Bent, 2026-12-20). The next lever on the Musixmatch quota is `page_size` on the
  artist search. Two ways, to decide in the 1.4.2 design:
  - a parameter of Musixmatch in the Lyric Services window;
  - one setting for all services in Tools > Options, which would also limit the hits of the manual search.
  Either way it adds to the XML data file, so the schema change needs Bent's ok.
  - **Also the lyric pages of a manual search** (Bent, 2026-12-22). A manual search fetches the page of every song with
    the title, also by other artists unless "Strict search only" is set (`SelectMatchingSongs` and
    `ExtractMatchingLyricTextsAsync` in `AbstractLyricService`), with no upper limit. STANDS4 always searches the title
    alone, so a well-known title such as "Da Doo Ron Ron" gives many pages: with the default delay lyrics.com answered 403
    after less than a minute (its rate limit), with 5 seconds between requests the search ran for minutes and was given
    up with Esc. With "Strict search only" the same search was quick (STANDS4 then also requires the album, so it found
    nothing). The limit must therefore also cap the pages fetched per service, the right artist's first.
  - **Decided 2026-12-22 (Bent), to be built right after Bent's own finds and before Richard's report:** one setting for
    all services in Tools > Options, "Max. lyrics per service in a manual search", 1-100, default 10, applied in
    `SelectMatchingSongs`; Musixmatch's artist search sends it as `page_size`. Its tooltip explains the cost of a high
    value (time, rate limits such as the 403 of lyrics.com, the daily limits). New optional element
    `MaxLyricsPerService` in `MainData`, ignored by older versions, 10 when missing; no migration.
  - **Built 2026-12-22.** The cap sits in `AbstractLyricService.TakeMaxLyrics`, called by
    `ExtractMatchingLyricTextsAsync` (CajunLyrics, Musixmatch, STANDS4) and by LRCLIB after `LrclibMatcher.Sort`, not
    in `SelectMatchingSongs` as planned: LRCLIB sorts its matches afterwards, so a cap there could drop its best match.
    The progress "page x of y" counts the capped pages. Musixmatch sends `page_size` in a manual search only: the
    artist search asks for the max., the title search for at most 5. An automatic search is unchanged, as it stops at
    the first lyric. A value outside 1-100 in the data file gives the default.
  - **The automatic search keeps the default page of 10** (Bent, 2026-12-22). Measured with Musixmatch alone in a
    "Search all", logging the position of the track that gave the lyric: about 1 in 10 lyrics came from below
    position 1, and most of those from below position 3. They were cover versions by less known artists, which
    Musixmatch ranks below the original or popular versions even when searching by artist. A page of 3 would have
    lost those lyrics while saving well under half of the returned tracks, and the daily limit of 500 lyrics is spent
    by the lyric requests, which a smaller page does not reduce. The temporary logging is removed again.
- **Log every HTTP request** (Bent, 2026-12-22) at debug level: start, address with keys redacted, status code and
  duration. Today the failures are only collected and shown when the search is over, so a search that hangs or is
  canceled leaves nothing in the log.
- **An honest User-Agent for all lyric services** (Bent, 2026-12-22). LRCLIB already sends
  `LyricsFinder v<version> (https://github.com/hardolf/JRiver.MediaCenter)`, read from the assembly; CajunLyrics,
  Musixmatch and STANDS4 still get the fake IE11 string of `Utility.cs` (misspelled "Trident / 7.0; rv: 11.0"). The
  version stays in the string (Bent): bans go by IP or key, a filter matches the name prefix, as asked of STANDS4, and
  the version lets a service block one faulty version only. Built as `AbstractLyricService.UserAgent`, the default of
  `RequestHeaders`. The fake IE11 string is gone from `Utility`: Utility 2.3.0 has `DefaultUserAgent`, its own honest
  string until the application sets one; LyricsFinder sets it to its own at start (MCWS and the update check), the
  MCReporting add-in to `DiscogsClient.UserAgent`. Tested live 2026-12-22: all four services, exe and plug-in,
  MCReporting prices and Refresh Data.
- **Title of the Options dialog** (Bent, 2026-12-20): "LyricsFinder Options", not "LyricsFinder setup"
  (`LyricsFinderCore.cs`, `new OptionForm("LyricsFinder setup", …)`). Done 2026-12-26.
- **Playback from another playlist than "Playing Now".** Found by Bent 2026-12-18, 1.4.2 or later, not reported by users.
  After File > Select playlist with a playlist whose songs or order differ from "Playing Now", starting playback in
  LyricsFinder makes Media Center play a random song from "Playing Now" when that does not hold the selected song. Find out
  how playback addresses the song (probably by position in "Playing Now"), then design a fix.
  - Done 2026-12-26, tested by Bent in both versions. Cause: when the song's key was also in "Playing Now",
    `PlayOrPauseAsync` played by the row's index in LyricsFinder's list, which is another position in "Playing Now".
  - LyricsFinder takes the initiative, at play only (Bent): showing another playlist, play of a new song always replaces
    "Playing Now" with it first; pause and resume go straight to Media Center. Changing the playlist or the song in
    LyricsFinder does not touch Media Center, and changes made in Media Center are not pulled into LyricsFinder.
  - The replacement is repeated at each new song, also when "Playing Now" already holds the list: it is the only way to
    be right after the user changed "Playing Now" in Media Center meanwhile (Bent: keep it, see what testing shows).
- **Remember the position and size of each window.** Added 2026-12-18, 1.4.2 or later. Each window (main, lyrics, lyric
  services, options, item information …) keeps its own position and size, with separate values for standalone and
  plug-in, as they run on different screens and in different hosts. A saved position that is no longer on any screen
  must fall back to a visible one.
  - **To decide in the 1.4.2 design** (Bent, 2026-12-18): is a position relative to its host - Media Center for the
    plug-in, the main window for standalone - or absolute on the screen, and then on which screen? Today all dialogs
    except the lyrics window seem to be placed absolutely, and they only know one screen.
  - Prompted by the plug-in's lyrics window, which opened invisibly in 1.4.1 and blocked Media Center until Esc closed
    it.

### From the second user report on 1.4.1

Richard Martin, forum reply #51 of 2026-12-21, standalone version. Agreed with Bent the same day.

- **Remove LyricsFinder's own quota check.** STANDS4 suspended itself with "exceeding the daily limit of 0 requests":
  the suspension was right, as STANDS4 itself answered `DAILY USAGE EXCEEDED`, but `DailyQuota` is never read from
  `App.config` (only `QuotaResetTime` is), so it is 0 for every user, in every version. The calculation in
  `Stands4Service.IsQuotaExceededAsync` was already disabled with `ret = false`, and the 429 handling covers all
  services; Musixmatch never had such a check. Remove:
  - `DailyQuota`, `QuotaResetTime` and the service time zone from `Stands4Service`, its display properties and its
    `App.config`, and the `IsQuotaExceededAsync` override.
  - The "Next quota reset time" column of the Lyric Services window, and its "Quota" column too (Bent, 2026-12-22), as
    it only ever showed `DailyQuota`. "Req. today" stays, as it counts for all services.
  - `IsQuotaExceededAsync` as a whole (Bent, 2026-12-22): from `ILyricService` and `AbstractLyricService`, with its
    checks in `ProcessAsync` and `HttpGetStringAsync`. Without the STANDS4 override it answered `false` for every
    service, and it never had anything to do with a 429, which `HttpGetStringAsync` handles after the request. Removing
    an interface member only matters to lyric services built outside the repository; none is known.
  - The text when STANDS4 rejects loses the number: "is exceeding the daily limit of 0 requests per day" becomes
    "is exceeding the daily limit" (Bent, 2026-12-22, after STANDS4 really answered `DAILY USAGE EXCEEDED` in a test).
  - No schema migration: `XmlSerializer` skips the old elements on reading (`OnUnknownElement` does nothing), they
    disappear at the next save, and 1.4.1 reading a new file gets the defaults. Therefore 1.4.2, not 1.5.0 (Bent).
- **The standalone main window and its fonts shrink when the lyrics window opens.** Reproduced by Bent on 2026-12-22
  with the released 1.4.1, main display at 125% after a new sign-in: the main window shrank from about 1230 to 990
  pixels wide with smaller text, stayed so after the lyrics window was closed, and the play controls in its menu bar
  (play button, slider, "0:00 / 2:44 - 1 of 695") disappeared. At 100% on the main display nothing shows, which is why
  it was not seen before. Cause: `LyricForm` hosts a WPF `ElementHost`, and the exe declares no DPI awareness; WPF, loaded for the first time,
  makes the process DPI aware, and at a display scale above 100% Windows stops scaling the windows already open. The
  plug-in is not affected, as Media Center is DPI aware itself. Fix (Bent, 2026-12-21): declare `PerMonitorV2` from the
  start in the exe's `App.config` (with `EnableWindowsFormsHighDpiAutoResizing`), and test every form at 125% and
  150%, not the smaller `DisableDpiAwareness` attribute. The test must include the play controls of the main window
  and moving a window between screens with different scales.
  - **Built 2026-12-22**, after Microsoft's page on high DPI in Windows Forms (.NET Framework 4.8): `DpiAwareness =
    PerMonitorV2` in `System.Windows.Forms.ApplicationConfigurationSection` of the exe's `App.config`;
    `EnableWindowsFormsHighDpiAutoResizing` is on by default with it, so it is left out. A new `app.manifest` in
    LyricsFinderExe declares Windows 10 compatibility (Windows 11 shares the ID), without which .NET does not detect
    Windows 10 and PerMonitorV2 has no effect, and `asInvoker`, which ends UAC virtualization (Bent); LyricsFinder
    writes only to Documents and AppData. No DPI element in the manifest, as it would override `App.config`. No WPF
    switch: targeting 4.8, WPF scales per monitor by default. The plug-in is untouched: it runs in Media Center's
    process with its configuration.
  - Release notes say "Tested on Windows 11 only" (Bent, 2026-12-22); the installer keeps its minimum of Windows 7 SP1.
  - **What Windows Forms does not scale** (found in Bent's test at 125 %, 2026-12-22; fixed for all windows, Bent):
    saved window sizes, fixed pixel numbers in code, ToolStrip items and DataGridView column widths and row heights.
    - The saved sizes of the lyrics window, Item information and the standalone main window, and the main grid's
      column widths, are kept at 100 % (`Utility.LogicalDpi`, 96) and scaled with `Utility.ScaleForDpi` on reading
      and writing. Values saved before were mostly saved at 100 %, so they need no conversion.
    - Pixel numbers in code go through `LogicalToDeviceUnits`: the play control's margins in the main and the lyrics
      window, the details of the Lyric Services window, the slack of the error window, and the widths of the menu
      bar's data-changed text box; "Current playlist items" became a self-sizing label, without the colon (Bent).
    - `Utility.ScaleColumnsForDpi` scales the fixed and minimum column widths and the row heights of the main grid,
      the Lyric Services grid and the Item information grid when they open, and again on a move to another display
      (`OnDpiChanged`, and `OnDpiChangedAfterParent` for the main window's user control, which also places the play
      control again).
    - Unlike the configuration, this code also runs in the plug-in, where Media Center decides the DPI; at 100 % it
      changes nothing.
  - **A window opened on a display with another scale** (Bent, 2026-12-23): .NET Framework gives a new window the DPI
    of the primary display at sign-in, and a window created on a display with another scale gets no DPI message, so
    Windows Forms scales it only halfway. Imitating the messages (`ApplyDisplayDpi`) left holes: TableLayoutPanel rows
    and grid header styles were not scaled. Instead the window is created on a display with the
    expected DPI, the primary one if possible (`Utility.PlaceForDisplayDpi`), and moved to its place in `OnShown`;
    Windows then sends the real messages, as on a move by the user, which was tested OK. A scale changed while the
    window is open is the same path. The search window is then set to its owner's size again, before it is placed
    beside it. `SetFormLocationAndSize` now also keeps a window wholly on its screen, which a larger scale can prevent.
    First built in the lyrics window only (2026-12-23). `ApplyDisplayDpi` is removed. The cover picture
    (`BitmapForm`) is left out: a hover popup with a picture in pixels gains less from scaling than a flash on the
    primary display would cost (1a11, 2026-12-23). The lyrics window keeps its own `OnShown`, which is tested.
    The main window needs no move: placed in `Load`, it gets the real DPI messages at once (measured 2026-12-24), so
    it is moved first and its saved size is scaled to the new DPI after that (1a13); before, the size was computed at
    the old DPI and the window opened far too small on a display with another scale.
    Dialogs open on the main window's display, also when they were closed on another (verified in 1.4.1 by Bent,
    2026-12-24), so a dialog needs the move only when the main window is on a display with another scale.
    The dialogs follow the main window's path, without a flash: `Utility.PlaceOnOwnDpiDisplay` in the constructor
    creates the window on a display with the expected DPI, and `OnLoad` moves it to its place, still hidden, which
    gives the real DPI messages (1a15). Two things then still go wrong, both measured in the Options dialog
    (2026-12-24): setting the owner (in `CreateHandle` and `ShowDialog`) makes Windows send DPI changes back and forth
    while the window is hidden, after which an auto-sized label keeps its text measured at the old font and is cut
    off; and a window centred before it is scaled grows past the working area. So `OnLoad` then calls
    `Utility.RefreshTextMeasurement` and places the window once more at its scaled size (1a19). Tested OK in Options
    with the main window in all four corners of a 150 % display; rolled out to the other dialogs (1a21), where the
    old hidden-move helper `MoveToDisplayDpiWhenShown` made the text boxes too small and is removed.
    In Item Info, opened directly on a 150 % display, the DPI changes back and forth left the grid's default cell
    style, which the rows use, one change behind (8.25 pt while the grid had 12.375 pt), as both Windows Forms and
    `ScaleCellStyleFontsForDpi` scale it; it now gets the grid's own font in `OnLoad` and after each DPI change
    (`SetRowFontFromGrid`, 2026-12-26).
    Not a DPI matter, found in the same test: in the plug-in, Item Info never painted the room between its controls,
    so old screen content and trails of the controls stayed there, at any scale. Media Center skins the frame of the
    plug-in's windows and swallows `WM_ERASEBKGND` (0 of them reached the window, measured 2026-12-26); the other
    windows are filled by panels and do not show it. Item Info sets `DoubleBuffered`, so the background is painted
    in `WM_PAINT` instead. The standalone version was not affected.
    - The window shows for a moment on the primary display before the move (Bent: does not bother). It cannot be
      hidden: Windows sends no DPI message to a hidden window. Tried and dropped: creating it just outside all displays.
      Windows gave it the owner's DPI at once, before the text boxes existed, so their fonts were not scaled.
  - **The play control** (2026-12-23): the main window used to make a new one each time a lyrics window closed, a
    leftover from when it was a window of its own (2020), and only hid the old one, which stayed in the window. The main
    window now keeps its own, hidden while a lyrics window is open, and a lyrics window gets one that is disposed with
    it. A control is added to its window before it is placed: Windows Forms scales a control when it is added to a
    window above 100 %, which scaled the main window's new play control twice.
  - **The column headers of the main grid** kept 8.25 pt on every display: the header style holds its own copy of the
    font, which Windows Forms does not scale. It is set to `null`, so the headers follow the grid's font (2026-12-23).
  - **A window's `MinimumSize` and `MaximumSize`** stay in 100 % pixels when it changes DPI, so the lyrics window could
    not be made taller than 1000 pixels at 150 %. Scaling them from the old DPI to the new went wrong, as the DPI
    messages a new window gets do not match the DPI its limits are in. `Utility.ScaleSizeLimitsForDpi` therefore sets
    them from the limits at 100 % in `OnDpiChanged`, before and after Windows Forms' own handling (2026-12-23).
  - **The whole bottom border resized like the bottom-right corner** on a display left of or above the primary one,
    in the lyrics window and the main window, also in 1.4.1. Not a DPI matter: the form's size grip reads the mouse
    position as unsigned numbers, so negative screen coordinates land in the grip. `SizeGripStyle` is `Hide` in both;
    the window's own corner still resizes (2026-12-23).
  - **The search window flickered in wrong sizes when it was closed** on a display above 100 %: a window gets four DPI
    changes when its WPF part is set up or torn down, and the search window, shown with `Show`, was still visible
    while it was torn down. It is now hidden in `OnFormClosed`, as Windows Forms does with a dialog (2026-12-23).
  - **The lyric text was scaled twice** on every display above 100 %, also on a move by the user: `ElementHost` passes
    its Windows Forms font, already scaled to the display, on to WPF, which scales it once more. `SpellBox` now maps the
    font itself and gives WPF its size at 100 % (2026-12-23).
  - **Find and replace is a panel in the lyrics window** (Bent, 2026-12-25), not a window of its own. The old
    Find/Replace dialog lost its buttons at both 100 % and 150 %: with `AutoSize` off, Windows Forms reckoned its frame
    without the title bar; its `PreferredSize` was right, but its grid had rows of a fixed 25 pixels, which it measured
    unscaled and laid out scaled; and the dialog was reused, so a Find/Replace after a Find kept the Find height. Each
    was fixed in turn, until Bent asked whether the whole construction was standard. It was close to Notepad, but not
    quite: the OK button turned into "Next", F3 with the dialog closed only reopened it, "Find/replace" replaced without
    showing the occurrence first, "Replace all" worked only from the cursor on, nothing was said when the text was not
    found, and every replacement set the whole text, which lost the undo history.
    - **The panel** (`Forms\FindReplacePanel.cs`, a user control) sits below the item fields and is shown when needed,
      as in Visual Studio Code and the Windows 11 Notepad: Edit > Find (Ctrl+F) shows the find row, Edit > Replace
      (Ctrl+H) both rows, an "×" button or Esc with the cursor in the panel hides it; Esc in the lyric still closes the
      window. After Esc has hidden the panel, Esc is ignored until it has not come for half a second, so a bouncing
      key, a double press or a held key does not close the window as well (Bent, 2026-12-25). F3 and Shift+F3 find
      the next and previous occurrence, also with the panel hidden; the Edit menu's "Find / Replace next..." is gone,
      as in Visual Studio Code. Enter in the find text finds the next, Shift+Enter the previous, Enter in the replace
      text replaces. "Aa" is Match case. The search starts over at the other end,
      "Cannot find ..." goes to the status line, "Replace" replaces the selected occurrence and finds the next, as in
      Notepad, and "All" replaces in the whole lyric as one step that Ctrl+Z takes back (`SpellBox.ReplaceSelection`,
      `BeginChange`, `EndChange`). The find logic is `Utility`'s `TextSearch`, with tests in `TextSearchTests`.
      With a button of the panel focused, Ctrl+Z (Edit > Undo) undoes in the lyric, as in Visual Studio Code; in the
      panel's text boxes it undoes their own typing (Bent, 2026-12-25). Ctrl+Y (Edit > Redo) likewise redoes in the
      lyric from a button of the panel. A Windows Forms text box has no redo, but after an undo its buffer holds the
      undone change, so in the panel's text boxes Ctrl+Y undoes once more while the text is as the undo left it, and
      a second Ctrl+Z in a row still does nothing (Bent, 2026-12-26).
      A find from the panel gives the lyric the focus while it selects the occurrence (host `Select()`, then the WPF
      focus) and puts the cursor back in the panel: the WPF text box shows its selection without the focus only if it
      lost the focus with a selection, so Ctrl+F, a text and Enter in a newly opened window found the text invisibly
      (2026-12-25; giving the lyric the focus once when the panel was shown, with an empty selection, did not help).
    - **No fixed pixels:** the icon buttons use the Segoe MDL2 Assets symbol font at the size of the window's font (with
      plain characters if the font is missing), and the panel's rows and columns size to their content. The fonts of
      its text boxes and icon buttons are made again whenever the panel's font changes (`OnFontChanged`); made once in
      the constructor, before the panel was in the window, they kept the default font at 100 % on a 150 % display
      (2026-12-25).
    - **The lyrics window is laid out by docking** instead of controls at fixed positions: the item fields at the top,
      the find panel below them, the trackbar and buttons at the bottom (`LyricButtonPanel`), and the lyric in the
      rest (`LyricTextPanel`). The item fields' label row sizes to its content; their first row keeps its fixed height,
      as it is the room below the menu for Media Center's play control (`PositionAndResizeMcPlayControl`).
    - The "Search..." button is called "Search Lyrics..." (Bent), as a search shows several lyrics to choose from.
    - `LyricElementHost`, an empty `ElementHost` that nothing uses, lay behind the lyric at the same place; it is
      hidden instead of moved along. To be removed once it is certain that nothing needs it.
- **Remember the last playlist** and load it at the start. Adds an optional element to the XML data file, which an older
  version ignores; agreed for 1.4.2 (Bent). To be solved together with the playback from another playlist than
  "Playing Now" (above), as both are about the playlist LyricsFinder shows versus the one Media Center plays (Bent,
  2026-12-22).
  - Built 2026-12-27 (Bent's ok of 3i4a-3i4g): choosing a playlist saves `LastPlaylistId` and `LastPlaylistName` in
    the data file ("Playing Now" is id 0), and the first load at the start shows that playlist. It is found by its id,
    so a renamed playlist is still found. If it no longer exists, or Media Center cannot give its items, "Playing Now"
    is shown, the saved playlist is reset, and the status line says `The last playlist "<name>" was not found;
    "Playing Now" is shown instead.` No answer from Media Center at all keeps the saved playlist for the next try.
  - Standalone and plug-in share the data file and therefore the last playlist (Bent). No option in Options.
  - Tested OK by Bent 2026-12-27.
  - Found while building it, moved to 1.4.3 (Bent, 2026-12-27): `LoadPlaylistAsync(string menuItemName)` takes the
    playlist's name from the menu item's name, where `_` is also the delimiter, so "My_List" is shown as "List" in
    "Collecting the ... playlist". The saved last playlist uses the real name and is not affected.
- **Own icons for "Start search all" and "Start play".** The three start/stop buttons share one `ImageStart` image in
  `LyricsFinderCore.resx`.
  - Done 2026-12-26, tested by Bent in both versions. Coloured icons drawn with GDI+ at the display's scale
    (`ButtonIcons`), so they are sharp at any scale and alike on Windows 10 and 11: "Search all" a blue magnifier with a
    small green play triangle, while running with a red stop square (Bent); play green, pause orange, stop red. Also on
    the play items of the grid's context menu (Bent). The bitmaps in the resx files stay as the designer's images.
  - The context menu keeps its changing texts (Bent), now "Play", "Pause", "Resume" and "Stop". The play control's
    tooltip is "Play / Pause the current item"; Tools > Start play keeps "Start / stop", as it stops.
  - "Stop" on another song than the playing one started that song: the stop handler restarted with the selected song,
    meant for a double-click or Enter on another song. Now stop only stops, and a double-click or Enter calls
    `PlayOrStopSelectedAsync`, which stops the selected song if it plays and else plays or resumes it.
- **"Start search all" and "Save items to MediaCenter" as buttons on the toolbar**, between Help and the play controls.
  The Save button is only enabled when there is something to save. To decide when it is built (2026-12-22): the play
  controls sit on the row of "Current playlist items", above the File/Tools/Help menu, so "between Help and the play
  controls" means either that row, between the label and the play button, or the menu row after Help; the 20-pixel gap
  after the label (Bent) then counts from the last button. Rejected (Bent): letting the "Start search all"
  button turn into Save after a search; the status area at the bottom left already shows that items need saving.
  - Built 2026-12-27 on the menu row after Help (Bent): Save (`TopSaveButton`, a blue diskette from `ButtonIcons`,
    the same as File > Save, enabled with it), Overwrite (see below), Start search all (`TopSearchAllStartStopButton`,
    in step with the one at the bottom and the one in the Tools menu). The play control covers both rows of the panel,
    so it now starts 20 pixels after whichever row is longer, the label's or the menu bar's, and is placed again at
    every layout of the menu bar. The bottom "Start search all" stays as it is (Bent).
  - The menu row stays the top row, above "Current playlist items" (Bent, 2026-12-27). The hosted "Overwrite" check
    box, added to the menu bar inside `InitializeComponent`, made the tool-strip panel put the menu bar in the second
    row, whatever the order of `Controls.Add` and the locations; added later it does not (tested in plain WinForms).
    `PutMenuBarOnTop` joins both rows again to row 0 after `InitializeComponent`. The three new items have no vertical margin, and the check box is as high as its text, so
    the menu row is 24 pixels at 100 % as before (the check box's own preferred size made it 29).
  - One flat background (`SystemColors.Control`) for the bars and their panels in the main window, the lyrics window
    and the play control (`FlatBars`, Bent): the standard renderer painted the bars as a gradient from RGB 240 to 252,
    so the play control, flat RGB 240 on the right where the gradient is lightest, stood out. Set per bar, not as
    `ToolStripManager.Renderer`, as the plug-in runs in the Media Center process.
- **"Overwrite" check box instead of the "Skip / Overwrite existing lyrics" toggle** (Bent, 2026-12-27). The toggle
  showed its state as its text, so it was unclear whether the text said what happens now or what a click does. Now a
  real check box (`CheckBoxToolStripItem`, a `CheckBox` in a `ToolStripControlHost`) with the text "Overwrite" and the
  tooltip "Overwrite existing lyrics (Alt+E)", both on the menu bar after Help and at the bottom right; the two follow
  each other. Alt+E toggles it wherever the focus is (`ProcessCmdKey`). Not saved: it always starts unchecked, so
  existing lyrics are never overwritten by mistake (Bent). Order on the menu bar after Help (Bent): Save, Overwrite,
  Start search all.
- **Finishing touches of the main window** (Bent, 2026-12-27):
  - "Current playlist items" is in line with the text of File: the label's left margin is File's inner padding plus
    half the room File leaves around its centred text (2 + 2 pixels at 100 %), set again at every change of scale.
  - The play control's place is computed from the menu bar items' preferred sizes, not from the place of the last item,
    which was out of date at the start (the play control covered "Start search all" until the first search). Both
    "Start search all" buttons have the width of the wider of their two texts (`FixWidthToWidestText`), so the play
    control does not move when the text switches. When it does move, the place it left is repainted: its transparent
    background left the old image of the play button on the bars ("ghosts").
  - The "Overwrite" check box shows only the tool strip's own tooltip: a tool strip does show tooltips over a hosted
    control, so an own `ToolTip` showed it twice.
  - File > Exit (Alt+F4 shown, Alt+X dropped), hidden since 2019, is shown standalone only and closes the main window,
    which asks about unsaved data. In the plug-in, Media Center closes LyricsFinder.
  - F5 reloads the current playlist besides Alt+R (`ProcessCmdKey`, as a menu item has one shortcut key); Help >
    Release notes... opens the ReleaseNotes.html installed next to LyricsFinderCore.dll.
  - The plug-in takes the keyboard focus when "LyricsFinder" is selected under "Services & Plug-ins" (Bent,
    2026-12-27): Media Center shows our window but leaves the focus where it was. On `VisibleChanged` and at the end of
    `InitCoreAsync`, `FocusGridInPlugin` focuses the grid after a `BeginInvoke`, only when Media Center is the
    foreground window and the focus is not already inside LyricsFinder. If Media Center turns out not to hide and show
    our window on a view switch, log the window messages of a switch and hook the right one instead.
  - No Alt keys in the plug-in (Bent, 2026-12-27): Media Center takes them, e.g. Alt+E opens its Edit menu and Alt+F,
    T, H and I do not reach LyricsFinder; F5 does not either. For one consistent line, `RemoveAltKeysInPlugin` removes
    every Alt shortcut key of the menus and the grid's context menu (Alt+R, I, Y, O, U, A, L), the access keys of the
    titles File, Tools and Help and "(Alt+E)" from the Overwrite tooltips; Alt+E and Alt+L are only handled
    standalone. The letters inside an open menu and the keys without Alt are kept. The lyrics and search windows are
    windows of their own and keep all their keys (tested by Bent).
    The shortcut texts that are left are shown in the plug-in too (Bent, 2026-12-27): Forward/Rewind, Ctrl+S and F1;
    before, the plug-in hid all of them.
- **The shortcut keys of the context menu of the songs in the grid must be put right** (Bent, 2026-12-23; also found
  by Richard). In `LyricsFinderCore.Designer.cs`:
  - Alt+L is the shortcut of both "Clear lyrics" and "Edit / search lyrics"; one of them must get another key.
  - Alt+P does not work: it puts the focus on the File menu without opening it. The designer gives "Play / pause"
    Ctrl+P, not Alt+P, so the first step is to see which key the menu shows; Alt plus a letter is also the menu
    bar's access key, which is why the focus goes to File.
  - Go through the other keys of the menu at the same time ("Item information" is Alt+I).
  - Done 2026-12-26, tested by Bent in both versions. Alt+L stays on "Edit / search lyrics"; "Clear lyrics" gets no key
    (Bent), so it is not done by accident. The menu item is "Play / Pause".
  - Ctrl+P is Media Center's own play/pause key and in the plug-in Media Center takes it from the main window, playing
    the song selected in Media Center; from the lyrics window it does not (Bent). Alt+P opens Media Center's Player
    menu. So the main window shows "Space, Ctrl+P" in the standalone version and "Space" in the plug-in (`MainPlayKeys`):
    the context menu and the tooltips of the play buttons. The lyrics window keeps "(Ctrl+P)".
  - Alt+L in the grid beeped, an old fault: the key press went on to the menu bar as an access key. Fixed with
    `SuppressKeyPress` and opening the modal lyrics window by `BeginInvoke`, as its message loop passed the key press
    on before the handler returned.
- Playback from another playlist than "Playing Now" (above) is mentioned in the answer to Richard.

### Found by Bent while testing the report, 2026-12-22

- **A search without a usable lyric service opens an empty window.** Found with only STANDS4 active and its token
  missing: Edit / search lyrics > Search opened the result window empty, with no message. `LyricForm` searches at once
  (`LyricSearch.SearchAsync` skips services with a `MissingSettingText`), and the only note is appended to its status
  line, which was not shown either (see the status line below). "Search all" asks "search without them?" via
  `ConfirmSkippedServices`, which makes no sense when no service is left. Agreed fix (Bent): one common check before
  every search, manual and "Search all". When no service can be used, a message says why - none is active, the active
  ones are skipped (by name, with what is missing), or they are suspended - and ends with what to do in
  Tools > Lyric Services; the search is not started and no empty window opens. With services left, "Search all" behaves
  as today.
- **"0 lyric found"** in the status line of the lyrics window: the plural is only used above 1 (`LyricForm.cs`,
  `lyricStr`); it must be "0 lyrics".
- **A long text in the status lines of the lyrics window disappears completely.** Both `LyricFormStatusStrip` and
  `LyricFormFoundStatusStrip` have a fixed width of 384 pixels (`AutoSize = false`, `Dock = None`), and their labels
  size to the text; a label wider than a `StatusStrip` goes to its overflow, which a `StatusStrip` cannot show. That is
  why the "skipped" note above was not seen. Fix (Bent, 2026-12-22): the status lines follow the width of the window
  and wrap a long text, as the main window's status line has done since 1.4.1.
  - **Progress while searching** (agreed with Bent, 2026-12-22): a manual search can run for minutes, so the status line
    shows "page x of y" while the lyric pages are fetched, and ends with the number found: "0 lyrics", "1 lyric",
    "2 lyrics" (Bent, 2026-12-22), and likewise "1 second", otherwise "seconds" (Bent). One line per service, as they search at the same time, ending with "..." while
    it searches and "." when it is done, e.g. "STANDS4 page 7 of 18..." above "Musixmatch page 5 of 5." (Bent).
- **The order of the manual search results** (Bent, 2026-12-22): kept as in 1.4.1, the right artist first from all the
  services, then the other artists, so browsing switches between the services. As it confuses (Bent forgot it himself),
  the "Source:" line says " - other artist" on such a lyric, and the wiki page on the manual search must explain the
  order at the 1.4.2 release. No dialog after the search.

## Future

- **Modern .NET and a GUI done properly** (Bent, 2026-12-23), in a later version, perhaps 1.5.0. The cause of the 1.4.2
  scaling work is that Windows Forms on .NET Framework 4.8 supports per-monitor DPI only partly, and .NET Framework
  gets no new versions after 4.8.1.
  - **Target:** the newest LTS of modern .NET at the time, `net10.0-windows` (supported until November 2028) or .NET 12
    if the work starts after November 2027, with `UseWindowsForms`.
  - **The plug-in is the open question.** `LyricsFinderCore` is a Windows Forms user control that Media Center opens
    through COM (`ProgId("MediaCenter.LyricsFinder.LyricsFinderCore")`). As far as known, modern .NET does not support
    hosting a Windows Forms control as an ActiveX control in a host that is not .NET itself, and a process can load
    only one modern .NET runtime, which other Media Center plug-ins could also need. A small prototype must settle it
    before the version is planned. The alternatives:
    - A thin .NET Framework 4.8 plug-in that starts the LyricsFinder program and talks to it. **Bent leans to this
      one**, to be examined when the time comes.
    - The plug-in stays on .NET Framework 4.8, and only the program moves.
    - The plug-in is dropped.
  - `SharedComponents` must target both `net48` and modern .NET as long as MCReporting stays on .NET Framework. If
    MCReporting moves too, one target is enough (Bent, 2026-12-28); its Excel-DNA add-in can probably run on modern
    .NET, to be checked when the time comes.
  - **Installation: framework-dependent** (Bent, 2026-12-23). Modern .NET is not part of Windows, which brings only
    .NET Framework 4.8/4.8.1, and the Windows Desktop Runtime of the right major version cannot be expected on the
    users' PCs. The installer checks for it and installs it when missing (about 55 MB); LyricsFinder itself stays small,
    and the runtime gets its security fixes through Microsoft Update. Inno Setup has no check of its own for modern
    .NET, so it takes a registry check or a known helper script. Rejected: self-contained, which needs no runtime but
    makes the installer about 70-150 MB and a new LyricsFinder release for every .NET security fix. A thin .NET
    Framework plug-in, if chosen, needs no runtime at all.
  - **The DPI workarounds of 1.4.2** are each marked with the comment `// net48 DPI workaround:` (Bent, 2026-12-23):
    search for `net48 DPI workaround` to find them, and their callers by the helpers' names. Each is tested on modern
    .NET before it is removed, as not all of them are necessarily fixed there. A workaround for a .NET Framework bug
    that has nothing to do with DPI is marked `// net48 workaround:`, so searching for `net48` finds both kinds.
- **Media Center's search box searches in the plug-in** (idea, Bent, 2026-12-27; no version). Today the box at the
  top of Media Center only searches Media Center's own playlists, and it takes the keyboard focus from the plug-in.
  It needs COM the other way, from Media Center to LyricsFinder; the plug-in already gets `MCAutomation` and its
  `FireMJEvent` in `Init`, but whether the box's text can be read through it is unknown. Bent tried a closer COM
  integration in the early versions and found MCWS easier to work with. Not to take much time in 1.5.0 (Bent,
  2026-12-28), though it could be fun.
- **Smaller items left over from the 1.4.0 release** (agreed 2026-12-04, moved here 2026-12-28), no version chosen:
  - **Inno Setup 7.** 1.4.x stays on 6.7.4. Read the 7.0 changelog first, then fix the ISCC path in
    `Installation.csproj` and in `ReadMe - Release.txt`.
  - **The plug-in setup warns** when it finds the plug-in already registered in another Media Center version. All
    versions share one COM registration, so uninstalling from one removes it from all; today only the release notes,
    the wiki and `ReadMe.txt` say so.

## Considered and rejected

- **A low-intensity AZLyrics scraper:** see the table and the principles above.
- **A menu opening AZLyrics in the user's browser:** goes against running unattended.
- **lyrics.ovh** (`https://api.lyrics.ovh/v1/{artist}/{title}`, documented in the README of
  <https://github.com/NTag/lyrics.ovh>). Moved to 1.4.1, built for manual searches only, and opted out the same day (Bent,
  2026-12-19), before the release. The project is parked in `LyricServices.Old\LyricsOvhService`, its tests in its `Tests`
  folder; the wiki lists it under the services that are opted out. `IsAutomaticSearchSupported`, added for it, was
  removed again.
  - It asks LRCLIB first, which LyricsFinder already asks directly with a check of artist and title. Only otherwise does it
    scrape other sites; its own server uses NetEase Cloud Music, eLyrics.net and Paroles.net. That goes against "Prefer
    documented APIs" above.
  - The answer holds only the lyric, neither artist nor title, so `SelectMatchingSongs` cannot be used, and the lookup is
    loose: "Waterlo" and "Waterloo (Live)" gave Waterloo, and "Another Brick in the Wall (Part 2)" gave the lyric of Part I
    (tested 2026-12-19). "Search all" could therefore take a wrong lyric unnoticed.
  - A 404 took 5.1-5.3 seconds (4 of 4), as it waits for all its sources; it caches a miss for 6 hours.

## Announced on the forum

Bent's answer of 2026-12-15 says that 1.4.1 is planned for December 2026 with LRCLIB added,
the three dead services removed, and the "Search all", CajunLyrics and item information
fixes. It also mentions lyrics.ovh for 1.4.2.

- **The 1.4.2 announcement must say that lyrics.ovh was opted out** (Bent, 2026-12-22), as the forum still expects it.
  The reason is already in the 1.4.1 release notes ("Considered, but not included").
