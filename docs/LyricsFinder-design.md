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
| STANDS4 | Blocked by bot protection on their side; support has been contacted | Keep, await their answer |
| LRCLIB | Free, no key, documented JSON API | Add in 1.4.1 |
| lyrics.ovh | Free, no key; one lookup took 5 seconds and no uptime promise was found | Add in 1.4.2 |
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
- **Versioned migration backup:** `LyricsFinder.pre-<version>.xml`, and rename an existing
  `pre-migration.xml` to `pre-1.4.0.xml`. Done 2026-12-19. The version is that of the running LyricsFinder (major.minor.build),
  so 1.4.1's https correction of a 1.4.0 data file gets a backup of its own. The rename runs at every start, right after the
  `.bak` copy, and touches neither file if both exist. Tests in `LyricsFinder.Tests` (`MigrationBackupTests`), which now
  references `LyricsFinderCore`.
- **`ReadMe - Release.txt` step 6c:** submit to Norton only if it blocks or flags a file. Done 2026-12-19.

## 1.4.2

- **Search queue and grid access.** Moved from 1.4.1 (Bent, 2026-12-18), as no user has noticed it. The `Queue<int>` is
  shared by several workers, which also write to the grid. Use a `ConcurrentQueue` and explicit marshalling to the UI
  thread.
- **Convert the last projects to SDK-style:** `LyricsFinderCore`, `LyricsFinderExe`, `LyricsFinderPlugin`,
  `Documentation` and `Installation`. Moved from 1.4.1 (Bent, 2026-12-18); needs a full release build and a trial
  installation of both setups.
- **Songs by other artists in "Search all".** Agreed 2026-12-17. If no service finds the song by the right artist, take
  the lyric of the same title by another artist, unless "Strict search only" is set.
  - Such items get their own status, e.g. "Found, other artist", so they can be checked, as songs with a common title
    such as "Angel" may get a wrong lyric.
  - It must be a second round, after all services have looked for the right artist. It costs extra requests for every item
    without a hit.
- **Add lyrics.ovh:** `https://api.lyrics.ovh/v1/{artist}/{title}`, JSON with a `lyrics`
  field, 404 when nothing is found. In a few samples it found ABBA, Pink Floyd and Kim
  Larsen, but not "Gasolin" without the apostrophe.
- **Connect again when the connection options are changed.** Agreed 2026-12-17, the version is not decided. Today they are
  only read at the start, so a change in Tools > Options needs a restart.
- **Follow the colours of the skin in the plug-in.** Added 2026-12-17. Fixed colours do not last, as custom skins are so
  popular (Bent). First find out whether Media Center passes its colours on to a plug-in, or whether they can be
  read from the skin. May be postponed further.
- **Musixmatch counts each returned track as a "Track" hit.** Proven 2026-12-18 with a debug line in `SearchTracksAsync`:
  17 `track.search` calls returned 54 tracks, and the dashboard showed Track 54 (as `/track.get`), Lyrics 8 = the lyrics
  found. The Basic plan lists "5k total calls / day" and 500 lyrics calls a day; the dashboard shows no limit for Track.
  Unknown whether the 5k total counts calls or hits; with hits, a "Search all" of about 700 songs may reach it. A
  rejection suspends the service for the session, so nothing breaks. Nothing changed in 1.4.1 (Bent); if needed later,
  ask Musixmatch, or limit the search with `page_size`.
- **The retry without parentheses wastes requests.** Found 2026-12-18: `ProcessAsyncWrapper` searches again with all
  parenthesized text removed when an item is not found and its artist, album or title holds a parenthesis. The album is
  not part of any service's search, and notes such as "(feat. ...)" are already removed by `RemoveRecordingNote`, so such
  a retry sends the same request again: 3 of 17 searches in a test. Kept as it is in 1.4.1 (Bent). Proposal: retry only
  when the artist or the title that is actually sent changes.
- **Playback from another playlist than "Playing Now".** Found by Bent 2026-12-18, 1.4.2 or later, not reported by users.
  After File > Select playlist with a playlist whose songs or order differ from "Playing Now", starting playback in
  LyricsFinder makes Media Center play a random song from "Playing Now" when that does not hold the selected song. Find out
  how playback addresses the song (probably by position in "Playing Now"), then design a fix.
- **Remember the position and size of each window.** Added 2026-12-18, 1.4.2 or later. Each window (main, lyrics, lyric
  services, options, item information …) keeps its own position and size, with separate values for standalone and
  plug-in, as they run on different screens and in different hosts. A saved position that is no longer on any screen
  must fall back to a visible one.
  - **To decide in the 1.4.2 design** (Bent, 2026-12-18): is a position relative to its host - Media Center for the
    plug-in, the main window for standalone - or absolute on the screen, and then on which screen? Today all dialogs
    except the lyrics window seem to be placed absolutely, and they only know one screen.
  - Prompted by the plug-in's lyrics window, which opened invisibly in 1.4.1 and blocked Media Center until Esc closed
    it.

## Considered and rejected

- **A low-intensity AZLyrics scraper:** see the table and the principles above.
- **A menu opening AZLyrics in the user's browser:** goes against running unattended.

## Announced on the forum

Bent's answer of 2026-12-15 says that 1.4.1 is planned for December 2026 with LRCLIB added,
the three dead services removed, and the "Search all", CajunLyrics and item information
fixes. It also mentions lyrics.ovh for 1.4.2.
