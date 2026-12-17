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
  - **A manual search** shows every different lyric, the matching ones first.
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
  notes say so. 1.4.0 already removes services it does not know from the data file.
- **Fix CajunLyrics.**
  - Use `https://`. Done 2026-12-17, for Musixmatch too, which got the user's API key unencrypted. CajunLyrics
    redirects `http://`, so every lookup cost two requests. An address saved in the data file is corrected at the
    start if `http` is its only difference from `App.config`. There is no fallback to `http://`.
  - After about 7 quick requests the site answers 429 with a wait of about 10 seconds. One item takes 1-3 lookups
    or more, so the limit is soon reached: Richard Martin's log shows a 429 on the first item. The shared limit
    above handles the waiting; find a suitable pause for CajunLyrics.
- **Musixmatch texts:** remove the mention of free requests and 30% of the lyrics from
  `ReadMe.txt`, `ReadMe - Developer.txt` and wherever else it occurs, including the wiki.

### Errors found in the first user report

Reported by markf2748 on the JRiver forum, 2026-12-15:
<https://yabb.jriver.com/interact/index.php/topic,120908.0.html>

- **One failing service stops the whole "Search all".** `SearchAllProcessWorkerAsync` in
  `LyricsFinderCore.Process.cs` throws "A lyric service failed" as soon as any service has
  failed on an item, which ends that worker. Decision: suspend the failing service for the
  rest of the session, show the reason, and go on with the other services.
  Also stop the searches still running for an item when another service has found its lyric: with one request
  at a time per service, they would otherwise pile up in front of the next items.
- **HTTP 500 in the item information window.** When "Include calculated fields" is saved as
  checked, `ItemInfoForm_LoadAsync` sets the check mark before the fields are fetched. The
  `CheckedChanged` event then runs `FillData` with no `Key` field, and MCWS is asked for
  `File=-1`. Reproduced by Bent.
- **A service without its API key fails instead of being skipped.** Musixmatch answered 401 in the log of a second
  user, Richard Martin, on 2026-12-16. Musixmatch and STANDS4 must be skipped while their key is missing, with
  a message that the service needs one.
- **A missing data file at the first start is logged as an error.** It is normal for a new
  installation and should be logged as information.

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
    This needs a full release build and a trial installation of both setups. It moves to 1.4.2 if time is short.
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
- **Fix:** set `ForeColor` and `BackColor` explicitly in `LyricsFinderCore`. Check the other controls too: the
  text of the `Start search all` button is also missing with this skin.
- **The colours are fixed, independent of the skin** (Bent, 2026-12-16). Test with `Black on Black` and one light
  skin; testing them all is not worth it, as each one needs a restart of Media Center.
- **Not for 1.4.1:** letting LyricsFinder follow the colours of the skin. It is not known whether Media Center
  passes them on to a plug-in.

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
