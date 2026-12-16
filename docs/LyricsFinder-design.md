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

- **Add LRCLIB.** Documentation: <https://lrclib.net/docs.md>.
  - Endpoints: `/api/get` and `/api/search` on `https://lrclib.net`. The lyric is in
    `plainLyrics`, which is `null` for instrumental tracks. `syncedLyrics` holds the timed
    version and is not used for now.
  - The `User-Agent` must name the application, its version and a link. With it the limit is
    about 90 requests a minute per IP address. Free registration gives an `Lrclib-App-Id`
    and about 180.
  - On 429 the client must wait as long as `Retry-After` says. They ask for sequential
    requests with 200-500 ms between them.
  - A search returns up to 20 records for one song, so near-identical hits need handling.
  - Coverage in a few samples: ABBA, Scooter, Kim Larsen and Gasolin' were found, TV-2 and
    Beausoleil were not. Miles Davis' "So What" gave records without lyrics, as it should.
  - It should be first in the service order of a new installation.
- **Move AZLyrics, ChartLyrics and Lololyrics** to `LyricServices.Old`. Done 2026-12-15. Services are
  loaded from the DLLs in the program folder, and an upgrade from 1.4.0 left the three DLLs there, so
  `Setup.iss` now deletes them (`[InstallDelete]`). Zip users must delete them by hand; the release
  notes say so. 1.4.0 already removes services it does not know from the data file.
- **Fix CajunLyrics.**
  - Use `https://`. The `http://` address is redirected, so every lookup costs two requests.
    Existing data files hold the old address, so they need it changed too.
  - Honour `Retry-After`. After about 7 quick requests the site answers 429 with a wait of
    about 10 seconds.
- **Musixmatch texts:** remove the mention of free requests and 30% of the lyrics from
  `ReadMe.txt`, `ReadMe - Developer.txt` and wherever else it occurs, including the wiki.

### Errors found in the first user report

Reported by markf2748 on the JRiver forum, 2026-12-15:
<https://yabb.jriver.com/interact/index.php/topic,120908.0.html>

- **One failing service stops the whole "Search all".** `SearchAllProcessWorkerAsync` in
  `LyricsFinderCore.Process.cs` throws "A lyric service failed" as soon as any service has
  failed on an item, which ends that worker. Decision: suspend the failing service for the
  rest of the session, show the reason, and go on with the other services.
- **HTTP 500 in the item information window.** When "Include calculated fields" is saved as
  checked, `ItemInfoForm_LoadAsync` sets the check mark before the fields are fetched. The
  `CheckedChanged` event then runs `FillData` with no `Key` field, and MCWS is asked for
  `File=-1`. Reproduced by Bent.
- **A missing data file at the first start is logged as an error.** It is normal for a new
  installation and should be logged as information.

### Projects and tests

- **New projects are SDK-style.**
- **The live tests of the lyric services are in `Tests\LyricServices.LiveTests`**, one class per service.
  Done 2026-12-15. `LyricsFinder.Tests` stays free of network access.
- **Convert the existing projects to SDK-style**, in two steps:
  - Before LRCLIB: `LyricsFinder.Tests`, the three remaining services and `SharedComponents`. Done 2026-12-16.
    `McWsProxy` and `Utility` wait for the MCReporting 1.1.0 release, as MCReporting uses them too.
  - Last: `LyricsFinderCore`, `LyricsFinderExe`, `LyricsFinderPlugin`, `Documentation` and `Installation`.
    This needs a full release build and a trial installation of both setups. It moves to 1.4.2 if time is short.
- **Macros in the build events:** `$(TargetDir)`, `$(TargetName)` and `$(ProjectDir)` are empty where an SDK-style
  project sets its build events. The old pre-build `del /s /q "$(TargetDir)*.*"` would then delete from another folder
  than intended, so leave it out when converting; the post-build events use the `$(MSBuildProject...)` macros instead.
- **Converted projects do not need the `NetAnalyzers` package.** They use the analyzers of the .NET SDK
  (`EnableNETAnalyzers`). The old projects keep the package until they are converted, so its update of 2026-12-15 waits.
- **`MessageInspection` and `HtmlAgilityPack` stay for now.** No service in the solution uses them after the
  move: `MessageInspection` logs WCF/SOAP messages, which only ChartLyrics had. Decision postponed.

### Open: unreadable text in the main grid

The same user sees very pale text on a bright background in the plug-in, readable only on
mouse over. Bent cannot reproduce it with dark skins in Media Center.

- **Theory, not confirmed:** the main grid never gets a text colour of its own, so it takes
  the host's, while its background is always the Windows window colour. A .NET Framework test
  showed that a light text colour on the parent does reach the grid. It is not known whether
  Media Center passes on a colour, and the theory does not explain the mouse over effect.
- **Possible fix:** set `ForeColor` and `BackColor` explicitly in `LyricsFinderCore`.
- **Awaiting from the user:** skin name, a screenshot, and whether the stand-alone program
  shows the same.

### Carried over from 1.4.0

- **Unsigned `Utility.dll` in the LyricsFinderFiles zip.** `Installation\Program.cs` packs
  `Build\LyricServices` first and skips duplicates, so the zip gets the copy that is never
  signed. Reorder the source folders, or let `BuildSetups.cmd` sign it.
- **`BuildSetups.cmd` has no log.** Use the pattern from MCReporting.
- **Search queue and grid access:** the `Queue<int>` is shared by several workers, which also
  write to the grid. Use a `ConcurrentQueue` and explicit marshalling to the UI thread. This
  touches the same code as the "Search all" error above.
- **Versioned migration backup:** `LyricsFinder.pre-<version>.xml`, and rename an existing
  `pre-migration.xml` to `pre-1.4.0.xml`.
- **`ReadMe - Release.txt` step 6c:** submit to Norton only if it blocks or flags a file.

## 1.4.2

- **Add lyrics.ovh:** `https://api.lyrics.ovh/v1/{artist}/{title}`, JSON with a `lyrics`
  field, 404 when nothing is found. In a few samples it found ABBA, Pink Floyd and Kim
  Larsen, but not "Gasolin" without the apostrophe.

## Considered and rejected

- **A low-intensity AZLyrics scraper:** see the table and the principles above.
- **A menu opening AZLyrics in the user's browser:** goes against running unattended.

## Announced on the forum

Bent's answer of 2026-12-15 says that 1.4.1 is planned for December 2026 with LRCLIB added,
the three dead services removed, and the "Search all", CajunLyrics and item information
fixes. It also mentions lyrics.ovh for 1.4.2.
