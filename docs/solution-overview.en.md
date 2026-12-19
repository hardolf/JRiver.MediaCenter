# LyricsFinder / JRiver.MediaCenter — architecture and onboarding report

Status: reviewed 2026-08-25 on branch `master`, status updated 2026-12-04.
§5.1, §5.3, §5.4, §5.6, §5.7, §5.8 and §5.9 are fixed and tested; the rest is in [section 9](#9-outstanding).

> English version. The Danish original is [`solution-overview.da.md`](solution-overview.da.md).

---

## Contents

- [1. What is this?](#1-what-is-this)
  - [1.1 Solutions](#11-solutions)
- [2. Projects and dependencies](#2-projects-and-dependencies)
  - [2.1 Non-code projects](#21-non-code-projects)
  - [2.2 Key architectural detail: lyric services are loaded dynamically](#22-key-architectural-detail-lyric-services-are-loaded-dynamically)
- [3. Target frameworks, packages and central configuration](#3-target-frameworks-packages-and-central-configuration)
  - [3.1 Runtime packages](#31-runtime-packages)
  - [3.2 Central configuration](#32-central-configuration)
- [4. Architecture and data flow](#4-architecture-and-data-flow)
  - [4.1 Startup](#41-startup)
  - [4.2 Connecting to Media Center](#42-connecting-to-media-center)
  - [4.3 The search flow](#43-the-search-flow)
  - [4.4 Persistence](#44-persistence)
- [5. Technical risks, code smells and security](#5-technical-risks-code-smells-and-security)
  - [5.1 `XmlSerializer` with `knownTypes` → assembly leak (high)](#51-xmlserializer-with-knowntypes--assembly-leak-high) <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26**</span>
  - [5.2 Counters may never be saved (high)](#52-counters-may-never-be-saved-high) <span style="color:#0A6E85">**&#10004; Fixed 2026-11-30**</span>
  - [5.3 HttpClient is recreated on every authenticated call (high)](#53-httpclient-is-recreated-on-every-authenticated-call-high) <span style="color:#0A6E85">**&#10004; Fixed 2026-11-29**</span>
  - [5.4 No URL encoding in MCWS calls (high)](#54-no-url-encoding-in-mcws-calls-high) <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26**</span>
  - [5.5 The threading model holds only by accident (medium-high)](#55-the-threading-model-holds-only-by-accident-medium-high) <span style="color:#0A6E85">**&#10004; Fixed 2026-12-19**</span>
  - [5.6 `WhenAny(predicate)` does not swallow exceptions as intended (medium)](#56-whenanypredicate-does-not-swallow-exceptions-as-intended-medium) <span style="color:#0A6E85">**&#10004; Fixed 2026-08-28**</span>
  - [5.7 CancellationToken never reaches the HTTP layer (medium)](#57-cancellationtoken-never-reaches-the-http-layer-medium) <span style="color:#0A6E85">**&#10004; Fixed 2026-11-29**</span>
  - [5.8 CR+LF does not survive the configuration file (medium)](#58-crlf-does-not-survive-the-configuration-file-medium) <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26**</span>
  - [5.9 Two divergent serialization paths (medium, needs verifying)](#59-two-divergent-serialization-paths-medium-needs-verifying) <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26**</span>
  - [5.10 Security](#510-security)
  - [5.11 Build setup](#511-build-setup)
  - [5.12 Other code smells](#512-other-code-smells)
- [6. Test gaps](#6-test-gaps)
  - [6.1 Entirely untested](#61-entirely-untested)
  - [6.2 An expanded test regime](#62-an-expanded-test-regime)
- [7. Build, test and run commands](#7-build-test-and-run-commands)
  - [7.1 Prerequisites](#71-prerequisites)
  - [7.2 Restore and build](#72-restore-and-build)
  - [7.3 Tests](#73-tests)
  - [7.4 Running](#74-running)
  - [7.5 Logs and data](#75-logs-and-data)
- [8. If I had to prioritize](#8-if-i-had-to-prioritize)
- [9. Outstanding](#9-outstanding)
  - [9.1 Counters are maintained incorrectly in `LyricSearch` (medium, new)](#91-counters-are-maintained-incorrectly-in-lyricsearch-medium-new) <span style="color:#0A6E85">**&#10004; Fixed 2026-11-30**</span>
  - [9.2 Three independent daily-reset rules (low, new)](#92-three-independent-daily-reset-rules-low-new)
  - [9.3 `DailyQuota` is never seeded from `App.config` (low, new)](#93-dailyquota-is-never-seeded-from-appconfig-low-new)
  - [9.4 `IsConfigurationFileUsed` is `static` (low, new)](#94-isconfigurationfileused-is-static-low-new) <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01**</span>
  - [9.5 Raw interpolation still lives in the lyric services (medium)](#95-raw-interpolation-still-lives-in-the-lyric-services-medium) <span style="color:#0A6E85">**&#10004; Fixed 2026-12-02**</span>
  - [9.6 Still open from sections 5 and 6](#96-still-open-from-sections-5-and-6)
  - [9.7 STANDS4 sits behind an AWS WAF challenge — the app gets 202 and an empty body (high, new)](#97-stands4-sits-behind-an-aws-waf-challenge--the-app-gets-202-and-an-empty-body-high-new)
  - [9.8 Found and fixed during the smoke test of §5.3 and §5.7 (2026-11-29)](#98-found-and-fixed-during-the-smoke-test-of-53-and-57-2026-11-29) <span style="color:#0A6E85">**&#10004; Fixed 2026-11-29**</span>
  - [9.9 A disabled service is enabled again after a restart (low, new)](#99-a-disabled-service-is-enabled-again-after-a-restart-low-new) <span style="color:#0A6E85">**&#10004; Resolved 2026-11-30**</span>
  - [9.10 Found and fixed for 1.4.0 (2026-12-03/04)](#910-found-and-fixed-for-140-2026-12-0304) <span style="color:#0A6E85">**&#10004; Resolved 2026-12-04**</span>

---

## 1. What is this?

The repo holds extensions for **JRiver Media Center** (MC). The bulk of it is
**LyricsFinder**: a tool that fetches song lyrics from online lyric services and writes them
back into MC's media library.

The same code ships in two guises:

| Edition | Assembly | Host |
|---|---|---|
| Stand-alone | `LyricsFinderExe.exe` | Windows Forms app |
| MC plug-in | `LyricsFinderPlugin.dll` | COM object embedded in Media Center |

Both are thin shells around `LyricsFinderCore`, a `UserControl` that contains the entire UI and
all the logic. `LyricsFinderPlugin` **inherits** directly from `LyricsFinderCore`, and
`MainForm` in the exe hosts the same control. The constructor flag
`base(isStandAlone, entryAssembly)` is the only real difference — among other things it picks
which log4net configuration is read.

### 1.1 Solutions

| File | Contents |
|---|---|
| `LyricsFinder.sln` | **The active solution.** 16 projects including `LyricsFinder.Tests`. |
| `Visualizations.sln` | Contains only the `Visualizations` project. |

The other `.sln` files under `Lib/` and `C# Plugin Template/` are third-party SDK samples and
templates — not part of the product.

---

## 2. Projects and dependencies

Every project is a **classic (non-SDK) csproj**, `net48`, `AnyCPU`, using `packages.config` for
NuGet. `Directory.Build.props` sets exactly one thing globally: `LangVersion 13.0` — C# 13
against .NET Framework 4.8, which is supported but brings no runtime features.

```
                    ┌──────────────────┐        ┌────────────────────┐
                    │ LyricsFinderExe  │        │ LyricsFinderPlugin │
                    │   (WinExe)       │        │ (COM, inherits Core)│
                    └────────┬─────────┘        └─────────┬──────────┘
                             │                            │
                             └────────────┬───────────────┘
                                          ▼
                              ┌────────────────────────┐
                              │   LyricsFinderCore     │  ← UI + orchestration + data model
                              │  (Library, COM-visible)│
                              └───┬───────────┬────────┘
                                  │           │
                    ┌─────────────┘           └──────────────┐
                    ▼                                        ▼
          ┌──────────────────┐                    ┌────────────────────┐
          │    McWsProxy     │                    │ MessageInspection  │
          │ (MCWS REST client)│                   │   (WCF tracing)    │
          └────────┬─────────┘                    └─────────┬──────────┘
                   │                                        │
                   └──────────────┬─────────────────────────┘
                                  ▼
                        ┌──────────────────┐
                        │     Utility      │  ← strings, HTTP, async/UI helpers, XML
                        └──────────────────┘
                                  ▲
   ┌──────────────────────────────┴──────────────────────────────┐
   │  6 lyric service plug-ins (each: Library + MSTest in one dll)│
   │  AZLyrics · CajunLyrics · ChartLyrics · Lololyrics ·         │
   │  MusiXmatch · Stands4                                        │
   │  → reference Core + McWsProxy + Utility                      │
   └──────────────────────────────────────────────────────────────┘
```

### 2.1 Non-code projects

| Project | Role |
|---|---|
| `Installation` | Console exe that **builds the release zips**. Also owns `SharedAssemblyInfo.cs` (shared version for all assemblies) and `Setup.iss` (Inno Setup). |
| `Documentation` | Empty `Main()`. Exists only to copy HTML documentation into `Build/`. |
| `MjpCreator` | Generates MC `.mjp` package files. **No longer used** — the call has been commented out in `Installation/Program.cs` since v1.3.1, because MC uses RegSvr32 rather than RegAsm. |
| `Visualizations` | ASP.NET-based; only in `Visualizations.sln`. Independent of LyricsFinder. |

### 2.2 Key architectural detail: lyric services are loaded dynamically

`LyricsFinderCore` does **not** reference the service projects. Instead
`InitLyricServicesAsync()` (`LyricsFinderCore.Private.cs:524`) scans the program folder, calls
`Assembly.LoadFrom()` on **every `*.dll`**, and instantiates every type deriving from
`AbstractLyricService`. The service projects, by contrast, hold a compile-time reference *to*
Core so they can inherit from it. The dependency is inverted at runtime — hence the
`ProjectDependencies` entries in the .sln file and the many `xcopy` post-build events.

---

## 3. Target frameworks, packages and central configuration

* **TFM** (Target Framework Moniker): `net48` throughout. `LangVersion 13.0`.
* **Signing:** `LyricsFinderCore`, `LyricsFinderPlugin`, `McWsProxy`, `Utility` and
  `MessageInspection` are strong-named. The `.snk` files live in the repo.
* **COM:** `LyricsFinderCore` and `LyricsFinderPlugin` are `ComVisible` with a `ProgId`.
  They are registered by the plug-in setup (RegAsm), not by the build; `RegisterForComInterop` was removed
  from Debug on 2026-11-29, so Visual Studio no longer needs to run as administrator. `LyricsFinderPlugin` has a `COMReference` to MC's type library
  (GUID `{03457D73-…}`), which can only be resolved if Media Center is installed.

### 3.1 Runtime packages

*Development and analyzer packages are omitted.*

| Package | Version | Used by |
|---|---|---|
| `log4net` | 3.5.0 | Core |
| `Newtonsoft.Json` | 13.0.4 | Core, MusiXmatch |
| `HtmlAgilityPack` | 1.13.1 | AZLyrics, Lololyrics |
| `Microsoft.CodeAnalysis.NetAnalyzers` | 10.0.403 | all |
| MSTest 4.5.2 + `Microsoft.NET.Test.Sdk` 18.11.0 | | the 6 service projects and `LyricsFinder.Tests` |

The service projects and `LyricsFinder.Tests` also pull in about 20 transitive packages through
the test packages. `Microsoft.ApplicationInsights` is held at 2.x in `packages.config` and
`.github/dependabot.yml`, because 3.x brings Azure, OpenTelemetry and `Microsoft.Extensions.*`,
about 38 more unused packages per project. The test packages are a consequence of unit tests living
in the **same assembly** as the production code — see §6.2.

### 3.2 Central configuration

| File | Meaning |
|---|---|
| `LyricsFinderCore/App.config` → `LyricsFinderCore.dll.config` | `localAppDataFile` = `%MYDOCUMENTS%\LyricsFinder\LyricsFinder.xml` (expanded by `Utility.ExpandPath` to the real Documents folder, see §9.10) |
| `LyricsFinderCore/Log4net.Standalone.xml` / `Log4net.Plugin.xml` | log4net appenders; log files in the same folder |
| `LyricServices/*/App.config` | **Initial** seeding only, of `ServiceName`, `CreditUrl`, `Comment` and so on. After first start everything is read from the XML data file. |
| `Installation/Properties/SharedAssemblyInfo.cs` | `AssemblyVersion 1.3.7.0`, linked into Core, Exe and Plugin |

---

## 4. Architecture and data flow

### 4.1 Startup

```
Program.Main / Plugin.Init
  → LyricsFinderCore.InitCoreAsync()
      1. InitLoggingAsync()          – picks the Standalone or Plugin log4net config
      2. LyricsFinderCoreConfigurationSectionHandler.Init()
      3. InitLocalDataAsync()
           a. ensure/verify write access to the data folder
           b. InitLyricServicesAsync()  → Assembly.LoadFrom on every *.dll
           c. LyricsFinderDataType.Load(xml)  → deserialize previously saved services
           d. merge in new services + RefreshServiceSettingsAsync() per service
      4. if MCWS setup is missing → OptionForm
      5. McRestService.Init(accessKey, url, user, password)   ← static fields
      6. ReloadPlaylistAsync(isReconnect: true)
```

### 4.2 Connecting to Media Center

`McWsProxy` is a **static** class over MC's REST API (MCWS, default
`http://localhost:52199/MCWS/v1`).

```
ConnectAsync()
  → GET /Alive             (retry up to MaxMcWsConnectAttempts, 500 ms pause)
  → compare AccessKey against the configured one
  → GET /Authenticate      (Basic auth, user/password)  → McWsToken stored statically
  → every other call sends ?Token=<McWsToken> in the query string
```

### 4.3 The search flow

```
SearchAllProcessAsync
  ├─ creates MaxQueueLength (default 10) "workers" over one shared Queue<int>
  └─ each worker:
       row = MainGridView.Rows[i]
       LyricSearch.SearchAsync(data, mcItem, …)
         ├─ for each active service: service.Clone()   ← clone per search, avoids shared state
         │     → clone.ProcessAsyncWrapper(mcItem, ct, isGetAll)
         │          → ProcessAsync (service-specific: HTTP/HTML scrape/SOAP/JSON)
         │          → if nothing found: retry with parenthesized text stripped from
         │            artist/album/title
         │          → AddFoundLyric() → FoundLyricList + hit counters
         ├─ isGetAll     : Task.WhenAll (all services in parallel)
         ├─ serial flag  : await each task in order, stop at the first hit
         └─ otherwise    : AsyncUtility.WhenAny(predicate) – first service with a hit wins
       finally: reload the XML data file, fold the clones' counters back, save the XML again
  └─ result is written into the DataGridView cell (not yet into Media Center)
```

Note that the search result lands **only in the grid**. Only when the user saves is
`McRestService.SetInfoAsync(key, "Lyrics", lyrics)` called
(`LyricsFinderCore.Private.cs:879`), which writes the text back to MC.

### 4.4 Persistence

All user data — MCWS URL, user and password, window positions, grid columns, and **the entire
service list with its tokens and counters** — lives in a single XML file,
`LyricsFinder.xml` in the user's Documents folder, serialized with `XmlSerializer` via
`SharedComponents.Serialize`. `LyricsFinderDataType.IsChanged` decides "dirty" by
**serializing the whole object to a string and comparing it against a stored baseline string**.

---

## 5. Technical risks, code smells and security

Ordered by how much they matter in practice.

### 5.1 `XmlSerializer` with `knownTypes` → assembly leak (high)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26.**</span> All four construction sites in `SharedComponents/Utility/Serialize.cs` now go
> through a private `GetSerializer(Type, Type[])` backed by a static
> `ConcurrentDictionary<string, XmlSerializer>`, keyed on `AssemblyQualifiedName`. Because the
> cached instance is shared, `XmlDeserializeFromString` now attaches and detaches
> `UnknownElement` under `lock (serializer)` with a `finally`. The “Not used in this solution
> version” header comment is gone.
>
> Correction: the leak hit `Stands4Service` too. Because `knownTypes` is `params`, even an
> *empty* array reaches the non-caching overload — the fix therefore routes an empty list to
> `XmlSerializer(Type)`. The per-song `Load` in `LyricSearch`'s `finally` was removed on
> 2026-11-30; see §9.1.

`Serialize.ToXmlWithNewlines` and `XmlDeserializeFromString` call
`new XmlSerializer(type, knownTypes)`. **Only** the `XmlSerializer(Type)` and
`XmlSerializer(Type, string)` overloads cache the generated serialization assembly; every other
overload generates a fresh dynamic assembly per call, which can never be unloaded.

The call path makes this serious: `IsChanged` serializes the whole data model on **every
read**, `SaveAsync` does it again, and `LyricSearch.SearchAsync` runs `Load` + `SaveAsync` in
its `finally` for **every single song**. A search across a 1000-track playlist therefore
produces thousands of dynamic assemblies plus as many full read/write round trips on the XML
file. Expected symptom: growing memory use and increasing sluggishness the longer a
"Search all" runs.

### 5.2 Counters may never be saved (high)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-11-30.**</span> Fixed together with §9.1: `LyricSearch` no longer reloads the data file per song, but adds the clones' counters to the Core's live services and saves the live model. Smoke-tested 2026-11-30.
>
> Correction: the counters were not lost — they stayed in the live model and were written by other saves. It was the per-song save that never wrote anything, see §9.1.

In `LyricSearch.SearchAsync` (`LyricSearch.cs:128`) the **parameter** `lyricsFinderData` is
**overwritten** with a fresh object read from disk. The clones' counters are then folded back
onto the `service` objects, which came from the **original** — now overwritten — instance,
while `SaveAsync()` is called on the **newly loaded** one. The increments to
`RequestCountTotal` / `HitCountTotal` are thus applied to objects that are never saved. This
should be verified against observed behaviour, but the code reads as a bug.

### 5.3 HttpClient is recreated on every authenticated call (high)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-11-29.**</span> `Utility` now has one static
> anonymous `HttpClient` that is never recreated, and one client with credentials that is only rebuilt
> when the user name or password changes. The old client is not disposed, so a call in progress can
> finish, and `PreAuthenticate` saves the 401 round trip on every call after the first. Every call
> goes through `SendAsync`, and the timeout is set per call with a linked `CancellationTokenSource`
> and `CancelAfter`, so the `TimeSpan` overflow is gone. Smoke-tested against MC 36 on 2026-11-29.
>
> Three corrections to the text below: the race is mostly theoretical, because `SetInfoAsync` runs
> sequentially. `timeoutMilliSeconds` had no real effect for the lyric services, because they use the
> anonymous client, which never got a timeout; 0 or negative now means 100 seconds, `HttpClient`'s
> own default. And `LyricServices\PostBuild.cmd` was removed in the same round, see §5.11.

`SharedComponents.Utility.CreateHttpClient` is called from `HttpGetStringAsync` /
`HttpGetImageAsync` **every time** a username and password are supplied. It `Dispose()`s the
existing static `HttpClient` and creates a new one. Two problems:

* **Socket exhaustion / TIME_WAIT** — the classic HttpClient anti-pattern.
* **Race** — the field `_httpClientWithCredentials` is static and mutable. With two
  authenticated calls in flight (say `SetInfoAsync` across several rows), one can dispose the
  client the other is using → `ObjectDisposedException`.

Note also that `timeoutMilliSeconds` only takes effect for the *credentialed* client, and only
when it has just been recreated; `new TimeSpan(ms * 10000)` additionally overflows above
roughly 214 seconds.

### 5.4 No URL encoding in MCWS calls (high)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26.**</span> A new `UrlEncoded()` extension
> in `SharedComponents/Utility/Utility.cs` is now applied to every interpolated string value in
> `McRestService.CreateRequestUrl` — `McWsToken`, plus `field`/`value` in `SetInfo` and
> `GetInfo`/`GetInfoFull`. The unused `using System.Web` was removed. Verified against a
> running Media Center process.
>
> Two corrections to the text below: `Uri`/`UriBuilder` already escaped spaces, CR+LF and
> non-ASCII, so only `&`, `#`, `+` and literal `%XX` sequences were actually broken. And
> `HttpUtility` was never even reachable — `McWsProxy.csproj` has no `System.Web` reference.
> The same raw interpolation still exists in the lyric services (`CajunLyricsService`,
> `LololyricsService`, `MusiXmatchService`, `Stands4Service`) — deliberately outside the scope
> of §5.4.

`McRestService.CreateRequestUrl` builds query strings by plain string interpolation. There is
**not a single** call to `Uri.EscapeDataString` or `HttpUtility.UrlEncode` anywhere in the
codebase. Worst case:

```csharp
case McCommandEnum.SetInfo:
    sb.Append($"…&Field={field}&Value={value}");   // value = the entire lyric text
```

A lyric containing `&`, `#`, `+` or `%` is either truncated or misparsed, and multi-KB texts
risk exceeding the server's URL length limit. `System.Web` is `using`'d in the file, but
`HttpUtility` is never used. Writing lyrics should be a POST with a body.

### 5.5 The threading model holds only by accident (medium-high)

`SearchAllProcessWorkerAsync` does three things that are normally illegal:

* `Queue<int>.Dequeue()` from ten concurrent workers without a lock — `Queue<T>` is not
  thread-safe.
* Direct access to `MainGridView.Rows[…]` and cell values from async workers.
* The `IsDataChanged` **getter** has side effects — it sets `FileSaveMenuItem.Enabled` and
  `DataChangedTextBox.Visible`.

It works in practice because none of the awaits on the path back to the worker use
`ConfigureAwait(false)`, so every continuation is posted back to the UI thread and thereby
serialized. But that is an invisible contract: **a single `ConfigureAwait(false)` added
anywhere in the `LyricSearch` or `AbstractLyricService` chain will break both the queue and
the grid access.** Use `ConcurrentQueue<int>.TryDequeue` and explicit UI marshalling instead of
relying on the synchronization context.

> <span style="color:#0A6E85">**&#10004; Confirmed and partly fixed 2026-12-04.**</span> The risk materialised in `AbstractLyricService.ExtractAllLyricTextsAsync`: it fetches all hits in parallel with `ConfigureAwait(false)`, so two hits could reach `AddFoundLyric` at once and fail with "Collection was modified". Fixed with a per-instance lock around the found lyric list. The queue and the grid access above are unchanged.

> <span style="color:#0A6E85">**&#10004; Fixed 2026-12-19 (1.4.1).**</span> The queue is now a `ConcurrentQueue<int>`, and the workers read and write the grid only in two blocks per item that run on the UI thread (`RunOnUiThread`). The `IsDataChanged` getter has no side effects any more. One correction to the text above: a `ConfigureAwait(false)` in `LyricSearch` or a service does not affect the worker's own awaits; the real risk was a missing WinForms synchronization context, which the plug-in lost after the first modal dialog until 2026-12-18.

### 5.6 `WhenAny(predicate)` does not swallow exceptions as intended (medium)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-08-28.**</span> `AsyncUtility.WhenAny` now applies the predicate only to tasks with status `RanToCompletion`, so `.Result` can no longer throw `AggregateException`. Faulted and canceled tasks are skipped, and `CollectExceptions` in the `finally` block of `LyricSearch` gathers the failures with their original types on both the parallel and the serial path. Covered by hermetic tests in `Tests/LyricsFinder.Tests`, which passed on 2026-11-08.

`AsyncUtility.WhenAny` (`AsyncUtility.cs:378`) calls `condition(task)`, and the predicate in
`LyricSearch` is `t => t.Result.LyricResult == …`. On a faulted task, `.Result` throws an
**`AggregateException`**, not the original `LyricServiceBaseException`. So
`catch (LyricServiceBaseException)` at `LyricSearch.cs:112` never fires, and a quota overrun on
the parallel path propagates as an unexpected exception type. Same pattern on the serial path
(`LyricSearch.cs:102`, `task.Result` after `await`).

### 5.7 CancellationToken never reaches the HTTP layer (medium)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-11-29.**</span> The token now reaches all the
> way down: `AbstractLyricService.HttpGetStringAsync` and `Utility.HttpGetStringAsync`/`HttpGetImageAsync`
> take a `CancellationToken`, and `AsyncUtility.RandomizedDelayAsync` uses `Task.Delay(int,
> CancellationToken)`. A canceled search is no longer reported as a service failure, and the rows
> involved show "Canceled". Covered by hermetic tests (`HttpCancellationTests`, `AsyncUtilityTests`)
> and smoke-tested on 2026-11-29: Stop during "Search all" bites within a few seconds and without an
> error dialog. `McWsProxy` still has no token; its calls go to the local Media Center.
>
> Correction: the test on 2026-11-08 showed that Stop was not just slow as described below — it also
> failed before the fix.

The token is threaded neatly through the entire upper layer and then stops dead.

The chain is intact all the way down:
`SearchAllProcessWorkerAsync` → `LyricSearch.SearchAsync(…, cancellationToken, …)` →
`ProcessAsyncWrapper` → `ProcessAsync` → `ExtractAllLyricTextsAsync` →
`ExtractOneLyricTextAsync(uri, cancellationToken)`.

The break happens in `AbstractLyricService.HttpGetStringAsync(Uri requestUri)`
(`AbstractLyricService.cs:441`), which takes no token and forwards to
`SharedComponents.Utility.HttpGetStringAsync(requestUri, timeoutMilliSeconds: TimeoutMilliSeconds)`.
Neither that method nor `HttpGetImageAsync` has a `CancellationToken` parameter, and
`McWsProxy` contains **zero** occurrences of the type at all.

**The consequence is user-visible:** pressing Stop during a "Search all" does not abort a
request already in flight — it only prevents the next item from starting.
`AsyncUtility.RandomizedDelayAsync` makes it worse: its `Task.Delay(delay)` takes no token
either, so with a high `DelayMilliSecondsBetweenSearches` Stop can take several seconds per
worker to bite.

**An implementation detail that bites immediately:** on .NET Framework 4.8,
`HttpClient.GetStringAsync` has **no** CancellationToken overload — that arrived in .NET 5. The
fix therefore requires `SendAsync(HttpRequestMessage, cancellationToken)` followed by
`ReadAsStringAsync()`. That is exactly the rework §5.3 already proposes in order to get rid of
the recreated `HttpClient`, so the two should be done in the same pass.
`Task.Delay(int, CancellationToken)`, by contrast, does exist on net48 and is a pure addition.

`CLAUDE.md` prescribes "Use CancellationToken in I/O, database, and HTTP calls where
appropriate", so this is a gap against the project's own rules and not merely an improvement.

### 5.8 CR+LF does not survive the configuration file (medium)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26.**</span> `AbstractLyricService` gained `ReadServiceSettings(Assembly)`, a
> `ServiceSettings` dictionary and a one-argument `ServiceSettingsValue(key)`. The
> configuration is now read directly as XML, and **both forms are supported**: the attribute
> form with `&#xD;&#xA;`, and a `lyricService` section with one child element per setting. On a
> clash the element form wins. The old `Settings` pair is kept for compatibility.
>
> Both forms were first exercised against a running Media Center — Stands4 on the element form,
> the other five entitized. After that, **all six services were converted to the element form**.
> The attribute form is still read, but no configuration file uses it any more; only MusiXmatch
> keeps an `appSettings`, holding the single `ClientSettingsProvider.ServiceUri` that belongs to
> .NET's own plumbing. Every single value was verified byte-identical to the attribute version
> it replaced.
>
> Correction to the text below: a double space is *not* the signature of CR+LF. XML normalizes
> CR+LF to a single LF (§2.11) *before* attribute-value normalization (§3.3.3), so one line
> break yields one space. The double spaces came from a stray trailing space before the break.

Multi-line values lose their line breaks. This hits both when `LyricsFinder.xml` is created for
the first time and on subsequent saves.

**The mechanism** is XML's attribute-value normalization rule (XML 1.0 §3.3.3): a *literal* CR,
LF or TAB inside an **attribute value** is replaced by a single space by any conforming parser.
The line break is gone the moment the value is read, and cannot be recovered afterwards. Only
the character references `&#xD;` / `&#xA;` survive. The service settings live in exactly such
attributes — `<add key="Comment" value="…" />` — and are therefore exposed.

**The evidence is in the repo.** MusiXmatch writes its `Comment` using entities and makes it
all the way through to the data file:

```xml
<!-- MusiXmatchService/App.config -->
value="No user ID required.&#xD;&#xA;Token required, may be obtained from:&#xD;&#xA;…"
```
```xml
<!-- LyricsFinder.xml, lines 118-121 -->
<Comment>No user ID required.&#xD;
Token required, may be obtained from:&#xD;
…</Comment>
```

AZLyrics and Stands4 write raw line breaks inside the attribute, and their text now carries
**double spaces** exactly where the line breaks used to be — the signature of CR and LF each
being turned into one space:

```
"No user ID or token required.··Use this service for manual lyric searches only,··as automatic…"
```

This is already true in `HEAD`, not just in the working tree: the damage happened at some
earlier point and was committed, so the three `App.config` files have themselves become the
corrupted source.

#### 5.8.1 The byte counts confirm the write path itself is sound

Counting the current data file
(`%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`, 9257 bytes):

| Measurement | Count |
|---|---|
| `&#xD;` entities | 12 |
| Literal CR bytes | 160 |
| Literal LF bytes | 172 |

All 160 CRs are part of CR+LF pairs and come from `Indent = true`, whose `NewLineChars`
defaults to `"\r\n"` — that is pure pretty-printing between elements. The remaining
`172 − 160 = 12` lone LFs match the 12 entities **exactly**: every embedded line break in text
content is written as `&#xD;` plus a literal LF, precisely as `NewLineHandling.Entitize`
prescribes. None of them were lost.

The conclusion is therefore unambiguous: `XmlSerializeToFile` does the right thing, and the
fault lies entirely upstream in the `App.config` attributes. That is also why a fix in the
serialization code will not help — the source is what needs repairing.

#### 5.8.2 Consequences for the two symptoms

* *New file* — `AbstractLyricService.RefreshServiceSettingsAsync` seeds `Comment`,
  `CreditTextFormat` and others from `App.config` via `ServiceSettingsValue`. The parser hands
  back already-flattened text, so a fresh `LyricsFinder.xml` inherits the flattening. The data
  file's write path is itself correct — the source was destroyed beforehand.
* *Saving changes* — as long as the values are written back into an attribute without
  entitizing, they are flattened again on the next read. The round trip is lossy every time.

Note where this hurts: `CreditTextFormat` is the block appended to **every single saved lyric**
in the media library. It is intact in the current data file (`&#xD;` on lines 125-133), but it
sits in the same attribute layer and is one flattening accident away from losing its line
breaks in everything that gets saved.

#### 5.8.3 Direction for a fix

The quick way out is to use `&#xD;&#xA;` in all `App.config`
attributes, as MusiXmatch already does. That works, but the entities must be maintained by hand
forever — a developer who presses Enter inside an attribute destroys the value without noticing.

The durable fix is to move the multi-line settings out of attributes and into child elements.
Note that the rule there is a different one: in **element content**, CR+LF is normalized to a
single LF (XML 1.0 §2.11) — so the line break *survives*, it just becomes LF instead of CR+LF.
That is the decisive difference from attributes, where the break disappears entirely.

*Before — the break dies on read:*

```xml
<appSettings>
  <add key="Comment" value="No user ID required.
Token required, may be obtained from:
https://about.musixmatch.com/api-pricing" />
</appSettings>
```

*After — the break survives as LF:*

```xml
<lyricService>
  <ServiceName>MusiXmatch</ServiceName>
  <Comment>No user ID required.
Token required, may be obtained from:
https://about.musixmatch.com/api-pricing</Comment>
</lyricService>
```

The read side gets simpler at the same time. These settings are only used for seeding at first
start, so the whole `ConfigurationManager` machinery can go in favour of plain XML reading:

```csharp
// Replaces ConfigurationManager.OpenExeConfiguration(assy.Location) in RefreshServiceSettingsAsync
private static Dictionary<string, string> ReadServiceSettings(Type serviceType)
{
    var configPath = Assembly.GetAssembly(serviceType).Location + ".config";
    var ret = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    var doc = new XmlDocument { XmlResolver = null };

    using (var reader = XmlReader.Create(configPath, new XmlReaderSettings { XmlResolver = null }))
        doc.Load(reader);

    foreach (XmlNode node in doc.SelectNodes("/configuration/lyricService/*"))
    {
        // Element content comes back with LF; WinForms wants CR+LF.
        ret[node.Name] = node.InnerText.LfToCrLf();
    }

    return ret;
}
```

Two points about that shape: `LfToCrLf()` already exists in `SharedComponents.Utility` and does
exactly that last step, and `XmlResolver = null` keeps the XXE line consistent with the rest of
the codebase.

Be aware that `Utility.DllConfigurationFile()` *cannot* be used here — it calls
`Assembly.GetExecutingAssembly()` and therefore points at `Utility.dll`, not at the service
being read. `Assembly.GetAssembly(serviceType)` is the correct form, and it is also what
`RefreshServiceSettingsAsync` already uses.

Whichever route is chosen: repair the three committed `App.config` files at the same time.
Their line breaks cannot be inferred from the code and must be typed back in by hand.

### 5.9 Two divergent serialization paths (medium, needs verifying)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26.**</span> A private `ToXmlWithNewlinesCore(object, Type, Type[])` now carries the logic,
> and `XmlSerializeToString` passes `objectInstance.GetType()` instead of letting `T` infer to
> `object`. The string and file paths therefore share one serializer; `ToXmlWithNewlines<T>` is
> unchanged.
>
> Clarification: the concrete consequence was that `InitialXml` got the root element `anyType`
> instead of `LyricsFinderDataType`. Whether the `object`-typed serializer actually omitted
> fields was never verified — and no longer needs to be.

Related to the above, and worth looking at in the same pass. `Serialize` has two write paths
that do not use the same serializer:

* `XmlSerializeToFile` uses `objectInstance.GetType()` — the concrete type.
* `XmlSerializeToString` calls `ToXmlWithNewlines<T>(this T obj, …)` with `objectInstance`
  **statically typed as `object`**. Type inference therefore binds `T` to `object`, and
  `new XmlSerializer(typeof(object), knownTypes)` is constructed — a different serializer from
  the one the file path uses.

The consequence is that the `IsChanged` baseline (`InitialXml`) is produced by a different
serializer from the one that writes the file. The two are internally consistent, so dirty
detection probably works — but if the `object`-typed serializer omits fields that the concrete
one includes, changes to precisely those fields will go undetected and `SaveAsync` will
silently skip the save (`if (IsChanged && IsSaveOk)`). This is a plausible contributing cause
of "changes are not saved", but I have not verified which fields actually differ.

### 5.10 Security

| Topic | Assessment |
|---|---|
| **MCWS password in cleartext** | `MainDataType.McWsPassword` is an `[XmlElement]` and is stored unencrypted in `LyricsFinder.xml` under `Documents`. The same goes for the Stands4 `Token`/`UserId` and the MusiXmatch token. Consider DPAPI (`ProtectedData`) or Windows Credential Manager. |
| **Token in the query string** | `McWsToken` is sent as `?Token=…` on every URL. Against `localhost` the exposure is limited, but tokens end up in log files: `HttpGetStringAsync` embeds the full URL in its exception messages, which are written to `LyricsFinder.*.error.log`. <span style="color:#0A6E85">**&#10004; Fixed 2026-12-02.**</span> `Utility.RedactQuery()` replaces the value of `apikey`, `token`, `tokenid` and `uid` with `***` in every failure and timeout message from the HTTP layer (2026-11-29). The last two gaps were closed 2026-12-02: an MCWS URL that cannot be built, and an MCWS response that cannot be read as XML — it is now quoted with at most 500 characters and the token masked. The token in the URL itself is unchanged; MCWS requires it. |
| **`Assembly.LoadFrom` on every `*.dll`** | Any DLL placed in the program folder is loaded and instantiated. The folder is `Program Files` and requires admin rights, so this is not an acute vulnerability — but there is no strong-name or signature validation of "plug-ins". |
| **`.snk` files in the repo** | The strong-name keys are committed. Strong naming is not a security boundary, but anyone can now sign assemblies with the same identity. |
| **XXE** | Handled correctly — `XmlResolver = null` is set consistently in `McMplResponse`, `McPlayListsResponse` and `LyricsFinderDataType`. |
| **HTML scraping** | AZLyrics and Lololyrics parse foreign HTML with HtmlAgilityPack and put the result into a `DataGridView`. The content is never rendered as HTML, so the XSS risk is low. |

### 5.11 Build setup

* **Hard-coded Visual Studio paths.** `BuildRelease.subroutine.cmd:17-18` only looks in
  `D:\Program Files [(x86)]\Microsoft Visual Studio\{2017,2019,2022,2026}\Community\…`. The
  script does not work on a machine where VS sits on C:, or with Professional/Enterprise. Use
  `vswhere.exe`.
* **`del /s /q "$(TargetDir)*.*"` as a pre-build** in Core, Exe and Plugin, combined with
  post-build `xcopy` chains that copy across project folders and into
  `Installation\Build\{Plugin,Standalone,LyricServices}`. `LyricsFinderCore` **empties**
  `Build\LyricServices` in its post-build. The whole thing depends on the build order in the
  `.sln` file's `ProjectDependencies` and is neither incremental-safe nor parallel-build-safe.
* **Binding redirects do not match the package versions.** `LyricsFinderCore/App.config`
  redirects `Newtonsoft.Json` to `12.0.0.0`, while `packages.config` has 13.0.4 (assembly
  version `13.0.0.0`). Likewise for `System.Buffers` (`4.0.3.0` vs. package 4.6.1) and
  `System.Numerics.Vectors`. Can produce a `FileLoadException` at runtime.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> `Newtonsoft.Json` now redirects to `13.0.0.0`,
  `System.Buffers`/`System.Numerics.Vectors` are removed in Core and Exe, and
  `System.Collections.Immutable` is raised to `11.0.0.0` in the test project and the service configs.
  *Correction:* "can produce a `FileLoadException`" was overstated — the redirects matched no
  referenced assembly version and therefore had no effect.
* **Fixed 2026-11-08.** `LyricServices\PostBuild.cmd` now fails the build when a source file is missing or `xcopy` fails. `MediaCenter.sln` has been replaced by `Visualizations.sln`. **Superseded 2026-11-29:** `PostBuild.cmd` has been removed; the `LyricsFinderCore` post-build event now puts the shared files in `Installation\Build\LyricServices`, so every file has one writer.
* **No CI.** `.github/` contains only `ISSUE_TEMPLATE` and `dependabot.yml`. No workflows. Hermetic tests are the
  prerequisite; the plan is in §6.2.
* **Version inconsistency.** `SharedAssemblyInfo.cs` = 1.3.7.0; `Setup.iss` `AppVersion` and
  the registry `Version` = hard-coded 1.0.0; `ReleaseNotes.html` tops out at v1.3.1; the latest
  commit is titled "Starting v1.4.0 changes".
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-02.**</span> Setup reads the version and copyright from the built `LyricsFinderCore.dll`, and `ReleaseNotes.html` has been brought up to 1.4.0.
* **`Setup.iss`: `IsMc32()` can never return `true`.** `McVersion` is set to
  `Copy(McInstVersions[Idx], 1, 2)` — just the two version digits, e.g. `"34"` — but `IsMc32`
  tests `Pos('32-bit', McVersion)`. A 32-bit MC installation therefore gets 64-bit `RegAsm` and
  `HKLM64` registry keys. If the user selects only the `standalone` component, the version page
  is skipped and `NextButtonClick` never sets `InstallDir`.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-02.**</span> `IsMc32` now uses the architecture of the selected installation (`McInstIs64`). The `InstallDir` problem went away on 2026-12-03, when the plug-in and the stand-alone program got a setup each.
* **`BuildAndInstallLyricsFinder.cmd`**: `:wait / if exist %_out_file% goto :wait` loops for as
  long as the file **exists** — the logic looks inverted relative to the comment "Waiting for
  the build completion".
  *Clarification 2026-12-04:* the logic is right. `BuildRelease.subroutine.cmd` creates `BuildRelease.txt` at the start and deletes it when the build is done, so the loop must indeed wait as long as the file exists. Not a defect.

### 5.12 Other code smells

* **`LyricsFinderCore` is a prime candidate for splitting up**: `LyricsFinderCore.cs` (1369
  lines) + `.Private.cs` (1296) + `.Process.cs` (486) in one partial class that mixes UI, MCWS
  orchestration, file system and business logic. This is the main reason no unit tests exist
  for the core (§6.2).
* **`StackTrace` inside a property getter.**
  `LyricsFinderCoreConfigurationSectionHandler.Instance` builds a `new StackTrace()` and reads
  `GetFrame(1).GetMethod().Name` on **every** access, to work out who is calling. Expensive,
  and unreliable as soon as the JIT inlines.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> Removed together with `IsUsed` and `CheckUse`:
  the only caller is `LocalAppDataFile`, nothing read `IsUsed`, and `CheckUse` was empty.
* **`Utility.GetLinkerTime`** reads the PE header timestamp. With deterministic builds
  (`<Deterministic>true</Deterministic>` in `McWsProxy`; the Roslyn default) that field is a
  hash, not a date — so the function yields meaningless "build times".
  <span style="color:#0A6E85">**&#10004; Closed without change 2026-12-04.**</span> *Clarification:* deterministic builds are only the default in SDK-style projects. Core and Exe are classic csproj files without `<Deterministic>`, and their timestamps have been checked to be real build times. It only becomes a problem with a move to the SDK format.
* **`RandomizedDelayAsync`** creates `new Random()` per call. On .NET Framework it is seeded
  from the system clock, so concurrent calls within the same tick get an **identical** delay —
  which defeats the whole purpose of spreading requests out to avoid rate limiting.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> One shared, locked `Random` through the new
  `AsyncUtility.GetRandomizedDelay`, covered by tests. A negative delay now means no delay.
* **`AbstractLyricService._semaphoreSlim` is `static`.** Counters for **all** services are
  serialized through one global semaphore, even though the lock only protects instance fields.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> Each instance has its own plain `lock`; nothing
  is awaited while it is held, and the methods keep their `Task` signatures.
* **`AbstractLyricService.ProcessAsyncWrapper`** accesses `ret.LyricResult` without a null
  check — an override returning `null` yields an NRE.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> A guard now throws an `InvalidOperationException`
  naming the service. No current service returns `null`.
* **`InitLocalDataAsync`**: `Path.Combine(DataDirectory, dataFile + ".tmp")` where `dataFile`
  is already an absolute path. It works, because `Combine` ignores the first argument when the
  second is rooted, but it is unintentional and confusing.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> The file name is now built without `Path.Combine`; same file, same name.
* **Dead code.** `LyricServices.Old/` (ApiseedsService, LyricWikiService) is in no solution.
  `McPlayControlForm.cs` (411 lines) sits in the Core folder but is **not** listed in
  `LyricsFinderCore.csproj` and is therefore never compiled. `MjpCreator` is out of service.
  `Serialize.cs` carries the comment "Not used in this solution version" while actually being
  central.
* **Generated files in the source tree.** `MessageInspection.dll/.pdb/.xml`,
  `*.GeneratedMSBuildEditorConfig.editorconfig` and `*.CodeAnalysisLog.xml` sit alongside the
  source in every service folder, copied there by `PostBuild.cmd`, removed 2026-11-29. They are not git-tracked,
  but they clutter the listing.
* **Exception discipline.** Around 50 occurrences of `throw new Exception(...)` — hard to catch
  selectively. There is, by contrast, a well-developed `LyricServiceExceptions.cs` hierarchy
  that simply is not used consistently.
* **95 `async void` methods.** Almost all are WinForms event handlers and therefore
  conventional, but `LyricsFinderExe/Program.cs` installs **neither**
  `Application.ThreadException` nor `AppDomain.UnhandledException`. An exception escaping an
  `async void` handler closes the program without a log entry.
  <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> *Correction:* the handlers existed — they were
  installed in the `LyricsFinderCore` constructor, not in `Program.cs`. The real problem was that they
  were added per instance and never removed, also in the Visual Studio designer, and that
  `ThreadException` blocked the UI thread on an error handler that itself needed that thread, so the
  dialog only appeared after a one-second timeout. They are now registered statically once per process
  and skipped in the designer; `ThreadException` awaits, `UnhandledException` logs synchronously and
  shows a plain `MessageBox`, and faulted fire-and-forget tasks are logged through
  `TaskScheduler.UnobservedTaskException`.

---

## 6. Test gaps

> **Update 2026-11-08.** `Tests/LyricsFinder.Tests` has been added, with 16 hermetic tests of parts of `Utility` and `AsyncUtility`. The rest of this section is about the live tests in the service projects.

There are **28 `[TestMethod]`** in total — all in the six lyric service projects, and all of
them **integration tests against live third-party websites**:

| Project | Tests |
|---|---|
| Lololyrics | 10 |
| CajunLyrics | 8 |
| AZLyrics | 4 |
| ChartLyrics / MusiXmatch / Stands4 | 2 each |

They carry three hard out-of-process dependencies:

1. **Network and third-party services.** The tests look up hard-coded songs ("Bruce Daigrepont
   – La Jalouserie") and fail when a site changes its markup, goes down, or rate-limits. The
   AZLyrics configuration itself warns that automatic searching can get your IP banned.
2. **The user's real data file.** `[TestInitialize]` calls
   `LyricsFinderDataType.GetLyricService<T>()`, which reads
   `%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`. The tests therefore **cannot** run
   on a clean machine or in CI, and they depend on the user having configured real API tokens
   for Stands4 and MusiXmatch.
3. **Test code inside the production assembly.** The MSTest references live in the service DLLs
   themselves, which consequently ship with the whole test infrastructure. The post-build script
   removes `Microsoft.VisualStudio.TestPlatform*` by hand.

### 6.1 Entirely untested

| Area | Comment |
|---|---|
| `SharedComponents.Utility` | Around 30 pure string functions (`ToSentenceCase`, `ToTitleCase`, `RemoveParenthesizedText`, `ToNormalizedLineEndings`, `TrimStringLines`) — trivial to test, and with known edge cases: `ToTitleCase` indexes `lines[i][0]`, and `CapitalizeWordTitle` throws on words containing spaces. |
| `Serialize` / `LyricsFinderDataType` | Round trip, the v1.1→v1.2 migration (`<Service>` → `<LyricService>`), `IsChanged` semantics. |
| `McWsProxy` | `CreateRequestUrl` per command — exactly where the encoding bug sits. Testable entirely without a network. |
| `LyricSearch` | The orchestration: parallel vs. serial, first-hit, counter fold-back. No network needed with fake services. |
| `AbstractLyricService` | Quota handling, retry-without-parentheses, duplicate filtering in `AddFoundLyric`. |
| `LyricsFinderCore` | None — and the code is not structured for it. |
| `Installation` / `Setup.iss` | None. |

> **Recommended order** now lives in §6.2, together with the rest of the planned test work.

### 6.2 An expanded test regime

*This is the single place where the planned test work is described. §6.1 records what is
untested; everything below is what to do about it. Other sections point here rather than
repeating it.*

**The order to build it in.** (1) A separate `*.Tests` project per layer, so MSTest leaves the
production assemblies — that also sheds the transitive tail described in §3.1.
(2) Pure unit tests of `Utility`, `McRestService.CreateRequestUrl` and `Serialize` — fast,
hermetic, and covering two of the suspected bugs in §5. (3) `LyricSearch` with in-memory fakes.
(4) The existing network tests made passive, see below. (5) CI, once (1)–(4) hold.

**Offline fixtures.** The three out-of-process dependencies above trace back to one missing
piece: nothing can serve a lyric service's response except the lyric service itself. The fix is
a fake `HttpMessageHandler` injected into `AbstractLyricService`, returning saved HTML/JSON
fixtures instead of calling the network. `HttpMessageHandler` is a BCL type, so this needs no
new NuGet package.

That makes the parser tests hermetic and fast, and it turns "a lyric site changed its markup"
into a failing *parser* test instead of today's failure, in which network trouble and a code
defect are indistinguishable.

**Capturing the fixtures is browser work.** For each service, open a real result page, save the
exact response body to `Tests/Fixtures/<Service>/<artist>-<title>.html`, and record the source
URL and capture date beside it. These files rot, and a stale fixture that quietly disagrees
with the live site is worse than no fixture at all.

**Use the same pass to settle the open `CA1309` cluster.** The analyzers flag 31 sites with
"use ordinal string comparison", and they split three ways — only the first group is a browser
question:

| Where | Sites | How to decide |
|---|---:|---|
| Lyric-service parsers — `Stands4Service` 6, `AZLyricsService` 2, `LololyricsService` 1 | 9 | From captured markup: casing, non-breaking spaces, en-dashes and accented artist names all change the answer |
| `McWsProxy` response parsing — `McPlayListsResponse` 4, `McResponse`, `McResponseDescendents`, `McMplItem` | 7 | MCWS field names are machine-generated ASCII; ordinal is almost certainly correct |
| `LyricsFinderCore` internals — `DisplayProperty` 6, `LyricsFinderDataType` 2, `LyricServiceForm` 2, five others | 15 | Internal keys and enum names — decidable by reading the code, no capture needed |

The hard-coded test song already carries an en-dash ("Bruce Daigrepont – La Jalouserie"),
exactly the class of character that makes a culture-sensitive comparison diverge from an
ordinal one. The nine parser sites are worth deciding from real bytes rather than from reading
the call sites.

**Make the live tests passive.** The 28 existing tests stay — only they catch a lyric site
changing its markup, which is precisely what fixtures cannot. But they must stop running by
accident, and they must be started deliberately from Visual Studio. Mark them and exclude them
by default:

```csharp
[TestClass]
[TestCategory("Live")]          // on the class, so all its tests inherit it
public class UnitTest { … }
```

```xml
<!-- LyricsFinder.runsettings — select once via Test > Configure Run Settings -->
<RunSettings>
  <RunConfiguration>
    <TestCaseFilter>TestCategory!=Live</TestCaseFilter>
  </RunConfiguration>
</RunSettings>
```

Test Explorer's **Run All** then skips them. Running them is a deliberate act: group by
**Traits**, select `Live`, Run. `vstest.console.exe` takes the same filter as
`/TestCaseFilter:"TestCategory!=Live"`. `[Ignore]` would also grey them out, but it cannot be
lifted without editing code, so it is the wrong tool for tests that are meant to be runnable
on demand.

**Dependency 2 above disappears in the same pass.** `[TestInitialize]` reads the user's real
`%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`. Point it at a checked-in fixture data
file and the tests stop requiring a configured machine or real API tokens.

**CI becomes possible once the above holds.** `.github/` currently contains only
`ISSUE_TEMPLATE` and `dependabot.yml`, and no workflows (§5.11). A Windows runner building the solution on every push
would stop compile breaks at the commit, and it runs on GitHub's machine, so it never touches
the local `Build\`, `Output\` or `Release\` folders. Only the hermetic tests belong there — the
`Live` category stays excluded.


---

## 7. Build, test and run commands

### 7.1 Prerequisites

* Windows, Visual Studio 2022 or newer with the **.NET desktop development** workload —
  classic csproj files and the WinForms designer. `dotnet build` alone is **not** enough.
* .NET Framework 4.8 Developer Pack.
* JRiver Media Center installed — `LyricsFinderPlugin` has a `COMReference` to MC's type
  library and cannot be built without it.
* Administrator rights are not needed to build. The plug-in is registered by `LyricsFinderPluginSetup.exe` through the
  `.cmd` files in `Installation`.

### 7.2 Restore and build

NuGet restore must go through `nuget.exe` or `msbuild -t:Restore`, not `dotnet restore` — the
projects use the `packages.config` format:

```powershell
# from the repo root
nuget restore LyricsFinder.sln
msbuild LyricsFinder.sln -p:Configuration=Debug   -p:Platform="Any CPU"
msbuild LyricsFinder.sln -p:Configuration=Release -p:Platform="Any CPU"
```

Locate `msbuild` without hard-coding the path:

```powershell
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" `
        -latest -requires Microsoft.Component.MSBuild -property installationPath
& "$vs\MSBuild\Current\Bin\MSBuild.exe" LyricsFinder.sln -p:Configuration=Release
```

The project's own scripts — these require VS to sit on `D:\`, see §5.11:

```
LyricsFinder\Installation\BuildRelease.cmd                   # elevated clean+release build
LyricsFinder\Installation\BuildAndInstallLyricsFinder.cmd    # build, then the two setups in Output
```

Note that `BuildRelease.subroutine.cmd` runs `-t:Clean,Build`, and that several projects carry
`del /s /q "$(TargetDir)*.*"` as a pre-build — building is destructive to output folders.

### 7.3 Tests

```powershell
vstest.console.exe `
  LyricsFinder\LyricServices\CajunLyricsService\bin\Debug\CajunLyricsService.dll `
  LyricsFinder\LyricServices\LololyricsService\bin\Debug\LololyricsService.dll `
  LyricsFinder\LyricServices\AZLyricsService\bin\Debug\AZLyricsService.dll `
  LyricsFinder\LyricServices\ChartLyricsService\bin\Debug\ChartLyricsService.dll `
  LyricsFinder\LyricServices\MusiXmatchService\bin\Debug\MusiXmatchService.dll `
  LyricsFinder\LyricServices\Stands4Service\bin\Debug\Stands4Service.dll
```

Or through Test Explorer in Visual Studio. Remember the prerequisites from §6: network, an
existing `%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`, and valid tokens for Stands4
and MusiXmatch. Tests in CI will fail.

These are the live integration tests. §6.2 proposes marking them `[TestCategory("Live")]` and
excluding them by default, so they run only when started deliberately from Test Explorer.

The hermetic tests in `LyricsFinder.Tests` need neither network nor tokens. Run them in Test Explorer by right-clicking the `LyricsFinder.Tests` node and choosing `Run`. `Run All` would start the live tests as well.

### 7.4 Running

**Stand-alone:**

```
LyricsFinder\LyricsFinderExe\bin\Debug\LyricsFinderExe.exe
```

The first start shows `OptionForm`, where the MCWS URL, Access Key, username and password must
be filled in. The Access Key is found in Media Center under *Tools → Options → Media Network*.

**As an MC plug-in:** requires COM registration and a registry key under
`HKLM\SOFTWARE\J. River\Media Center <version>\Plugins\Interface\LyricsFinder` — use the
installer (`Installation\Output\LyricsFinderPluginSetup.exe`) rather than doing it by hand.

### 7.5 Logs and data

```
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.xml                    # all user data
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.Standalone.log         # info
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.Standalone.error.log   # warn+
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.Plugin[.error].log
```

`%MYDOCUMENTS%` is the user's real Documents folder, also when it has been moved. Options shows the actual paths.

Delete `LyricsFinder.xml` to reset to factory settings — the services are recreated from the
`App.config` seeds on the next start.

---

## 8. If I had to prioritize

1. **URL encoding in `McRestService`** (§5.4) — a small fix for a directly user-visible bug.
   <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26.**</span>
2. **Cache the `XmlSerializer` instances** (§5.1) and drop the per-song `Load` + `Save` from
   `LyricSearch`'s `finally` — that is both the leak and the biggest performance problem.
   <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26.**</span> The cache is in place, and the per-song `Load` was removed on 2026-11-30, see §9.1.
3. **Verify the counter logic** in `LyricSearch.SearchAsync` (§5.2).
   <span style="color:#0A6E85">**&#10004; Fixed 2026-11-30.**</span>
4. **One static `HttpClient`** with `HttpRequestMessage`-based auth instead of recreating the
   client per call (§5.3). Thread `CancellationToken` all the way down through
   `HttpGetStringAsync` and `McWsProxy` at the same time (§5.7) — it is the same rework, because
   `GetStringAsync` on net48 has no token overload.
   <span style="color:#0A6E85">**&#10004; Fixed 2026-11-29.**</span>
5. **Move multi-line settings out of XML attributes** (§5.8) and repair the three `App.config`
   files whose line breaks have already been flattened.
   <span style="color:#0A6E85">**&#10004; Fixed 2026-08-26.**</span> Both forms are read now; Stands4 runs the element form. Attribute normalization is lossy on
   every single read, and `CreditTextFormat` ends up in every saved lyric.
6. **`ConcurrentQueue` plus explicit UI marshalling** in the search workers (§5.5), so the code
   does not depend on an invisible contract.
7. **Clean up the build**: `vswhere` instead of `D:\` paths, fix the binding redirects, delete
   `LyricServices.Old` and `McPlayControlForm.cs`.
8. **Build the test regime in §6.2** — separate test projects, offline fixtures, the live tests
   made passive, then CI. A round-trip test of multi-line text through `App.config` → data file
   → `App.config` would have caught §5.8, and there is still no safety net to refactor against.

---

## 9. Outstanding

Status as of 2026-12-02. §5.1, §5.2, §5.3, §5.4, §5.7, §5.8 and §5.9 are fixed and tested against a running Media Center, and §5.6 is fixed and covered by unit tests. §9.1, §9.4, §9.5, §9.8 and §9.9 are resolved as well, the code part of §9.7 is in place, and several items in §5.10–§5.12 are fixed, see §9.6. What follows is what is left, including three things that only surfaced while doing the
fixing.

### 9.1 Counters are maintained incorrectly in `LyricSearch` (medium, new)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-11-30.**</span> All three points. The per-song `Load` is gone, and `SaveAsync()` now runs on the live model, which is the one the counters are added to; the data file is about 10 KB, so a save per song costs nothing. The clone's totals are reset before `ProcessAsyncWrapper` starts, so the race is gone. Smoke-tested 2026-11-30.
>
> Correction to the third point: the clone's `...Today` values are *not* ignored — the Stands4 quota check counts on `RequestCountToday` in the clone (`Stands4Service.cs:310`). They are therefore kept on purpose, and a comment in the code now says so.

Three separate problems in the same piece of code, all around `RequestCountToday` /
`RequestCountTotal`:

* **The reset races the work it is supposed to precede.** `LyricSearch.cs:70-72` starts
  `ProcessAsyncWrapper` and only *then* calls `serviceClone.ResetTotalCountersAsync()`. The clone's
  totals are meant to act as a delta for this one song, but the clone is already running.
  `IncrementRequestCountersAsync` sits in the `finally` of `HttpGetStringAsync`
  (`AbstractLyricService.cs:471`), and `RandomizedDelayAsync` runs first, so the reset almost always
  wins — but with `DelayMilliSecondsBetweenSearches` at 0 and a fast response an increment can be
  reset away. The fix is to reset *before* starting the task, or to clone with zeroed counters.
* **The per-song save is a guaranteed no-op.** This refines §5.2: the increments land on objects
  from the *original* instance, while `SaveAsync()` is called on the newly loaded one
  (`LyricSearch.cs:128` and `:150`). The newly loaded instance is untouched since `Load`, so
  `IsChanged` is false and `if (IsChanged && IsSaveOk)` skips the write entirely. The counters are
  *not* lost — they stay in the Core's live model and get written by one of the other `SaveAsync()`
  call sites — but this one costs a full XML read per song while never writing anything.
* **Half-reset clone.** `ResetTotalCountersAsync` zeroes only the totals. The clone's `...Today`
  values are copied from the original and then ignored.

### 9.2 Three independent daily-reset rules (low, new)

| Location | Condition | When |
|---|---|---|
| `AbstractLyricService.cs:661` | `LastRequest.Date < Now.Date` | at startup only |
| `LyricsFinderCore.cs:897` | `Now.Date > MainData.LastMcStatusCheck.Date` | on the MC status timer |
| `Stands4Service.cs:300` | `QuotaResetTime` in UTC | on every quota check |

They can fire in any order and at different moments. If `RequestCountToday` is to be trustworthy,
there should be one rule.

### 9.3 `DailyQuota` is never seeded from `App.config` (low, new)

`Stands4Service.RefreshServiceSettingsAsync` reads `QuotaResetTimeZone` and `QuotaResetTime`, but
not `DailyQuota`, so the setting never reaches the property. The impact is low today, because the
quota calculation is deliberately disabled (`ret = false;` with a comment at
`Stands4Service.cs:309-312` — the service is left to report it itself), but the `DailyQuota` column
in the service form displays the value.

> **Clarification 2026-08-27.** The consequence is smaller than the text suggests: the property is
> XML-serialized along with the service and therefore sits in the data file, independently of
> `App.config`. The calculation in `IsQuotaExceededAsync` does have a value to work with — only the
> `App.config` route is broken. See §9.7.

### 9.4 `IsConfigurationFileUsed` is `static` (low, new)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-12-01.**</span> The flag is now an instance property, so every service has its own. It is still `[XmlIgnore]`, so the data file is unchanged.

`AbstractLyricService.cs:98` declares it `public static bool`, yet it is assigned per instance in
`RefreshServiceSettingsAsync` (`:632`) and read as instance state at `:639` and in
`Stands4Service.cs:417` after the `base` call. Every service therefore shares one flag. It works
only because `InitLyricServicesAsync` (`LyricsFinderCore.Private.cs:452-457`) walks them
sequentially and each override reads the flag immediately afterwards.

### 9.5 Raw interpolation still lives in the lyric services (medium)

> <span style="color:#0A6E85">**&#10004; Fixed 2026-12-02.**</span> The new `Utility.BuildRequestUri(baseUrl, (name, value)…)` builds the whole request URL and URL-encodes every name and value; values are formatted with `InvariantCulture`, and a `null` value is left out. All five services that build their own URLs use it, and the doc comment on `AbstractLyricService.HttpGetStringAsync` points new services to it. Covered by tests in `UtilityTests`.
>
> Correction: it was five services, not four. `AZLyricsService` set `ub.Query = $"q={…}"`, and `UriBuilder.Query` escapes neither `&` nor `#` — "Simon & Garfunkel" was searched as "Simon ".

§5.4 fixed `McRestService.CreateRequestUrl`, but the four services that build their own URLs —
`CajunLyricsService`, `LololyricsService`, `MusiXmatchService` and `Stands4Service` — still
interpolate artist, album and title straight into the query string. `UrlEncoded()` now exists in
`SharedComponents/Utility/Utility.cs` and can be applied directly.

### 9.6 Still open from sections 5 and 6

| Item | Topic | Note |
|---|---|---|
| §5.5 | Threading model holds by accident | The risk materialised in the parallel search and was fixed there 2026-12-04. The queue and the grid access fixed 2026-12-19 |
| §5.10 | Security | Tokens in log files fixed 2026-12-02. Password and tokens are still cleartext in the data file |
| §5.11 | Build setup | Test packages and `MediaCenter.sln` cleaned up 2026-11-08, binding redirects fixed 2026-12-01, the `Setup.iss` items fixed 2026-12-02/03. CI and the build scripts stand |
| §5.12 | Other code smells | Fixed 2026-12-01: the `StackTrace` getter, `Random` per call, the static semaphore, the null check in `ProcessAsyncWrapper`, `Path.Combine` and the exception handlers; `GetLinkerTime` closed without change 2026-12-04. Splitting the Core, dead code, generated files and exception discipline stand |
| §6 | Test gaps | `LyricsFinder.Tests` now covers parts of `Utility` and `AsyncUtility`. `Serialize` and `CreateRequestUrl` still have no safety net. The plan is consolidated in §6.2 |

### 9.7 STANDS4 sits behind an AWS WAF challenge — the app gets 202 and an empty body (high, new)

> <span style="color:#0A6E85">**&#10004; Code part fixed 2026-12-02.**</span> `Utility.HttpGetAsync` now recognises a bot challenge before the status check — the `x-amzn-waf-action` header (AWS WAF), `cf-mitigated: challenge` (Cloudflare) or an empty 202 response — and throws the new `HttpBotChallengeException`. `AbstractLyricService.HttpGetStringAsync` turns it into a `LyricServiceBlockedException` with a readable message and stops the clone, so the search suspends the service for the rest of the session. This covers every service without code of its own. Covered by tests in `HttpCancellationTests`.
>
> A suspension's reason is now also the innermost lyric service error in the chain rather than the services' "process failed for …" wrapper — quota errors included.
>
> The block itself is unchanged: only STANDS4 can lift it. The request has been sent, and the answer is pending.

Found 2026-08-27 while smoke testing §5.6, on "Enya — Shepherd Moons — Angeles". The symptom was
`ArgumentNullException: Value cannot be null. Parameter name: xml` from `Serialize.cs:232` by way of
`Stands4Service.cs:356`, and the whole "Search all" was aborted.

**The underlying cause is confirmed by calling the application's own HTTP layer** (`Utility.dll` run
through LPRun, so the same static `HttpClient`, the same headers, the same `AutomaticDecompression`):

```
status = 202
x-amzn-waf-action: challenge
Server: awselb/2.0
Content-Type: text/html; charset=UTF-8
```

The body is an AWS WAF JavaScript challenge — *"In order to continue, we need to verify that you're
not a robot. This requires JavaScript."* A browser solves it and receives an `aws-waf-token` cookie;
`HttpClient` cannot. Without an `Accept: text/html` header the WAF answers 202 with an **empty**
body, and that empty string is what ends up in `XmlDeserializeFromString`.

**This is not what I first wrote.** Neither the quota, load, the search term, the credentials, the
URL building nor compression explains it. The measurements:

| Client | Result |
|---|---|
| Firefox | 200, 11,988 bytes of XML — the first hit is Enya – Angeles itself |
| Python `urllib`, the app's IE11 User-Agent | 200, `Content-Encoding: gzip`, 1,269 bytes |
| .NET `HttpClient`, the app's own code | **202**, 0 bytes — twice in a row |
| .NET `HttpClient`, Firefox UA, TLS 1.2 pinned, no User-Agent, with/without `Accept-Encoding` | **202**, 0 bytes in every variant |
| .NET `HttpClient` + `Accept: text/html,…` | **202**, 1,979 bytes: the challenge page itself |

No combination of headers moves the needle. The difference lies below the HTTP layer — most likely
the TLS fingerprint, where .NET Framework's SChannel differs from the browser's NSS and Python's
OpenSSL. The WAF rule also appears to be reputation- or rate-based, which explains why Python got
through earlier the same evening from the same IP.

**The consequence is that the service cannot deliver anything.** Every request is met by the
challenge, so no search reaches the API. The data file's counters could show how long this has been
going on, but they are not used as evidence here: they are neither correct (§9.1, §9.2) nor stable —
they reset whenever the data file is recreated.

**Two defects in our own code, which the challenge merely exposed:**

* **An empty response toppled the whole run.** Fixed 2026-08-27: a guard in
  `Stands4Service.ProcessAsync` between the quota check and the deserialization returns `this`, so
  the item ends up as "Not found". `base.ProcessAsync` has already set `LyricResult = NotFound`.
* **The status code is thrown away.** `Utility.HttpGetStringAsync` uses `HttpClient.GetStringAsync`,
  which only throws on an *error* status. **202 is a success status**, so a challenge response is
  indistinguishable from an empty but valid one. The app can neither log, report nor react to it.
  The move to `SendAsync(HttpRequestMessage, cancellationToken)` that §5.3 and §5.7 require anyway
  would give access to both the status and the headers — and with it the ability to report "the
  service is blocked by a bot protection" instead of a silent "Not found".
  *Status 2026-11-29:* the rework is done, so the status code is now available in
  `Utility.HttpGetAsync`, but it is not yet passed up to the services; 202 still passes as success.

**The real remedy lies outside the code.** A JavaScript challenge cannot be solved from an
`HttpClient`, and reusing a browser's `aws-waf-token` is both fragile and against the intent. A paid
API key should not be caught by a bot rule meant for web page traffic; the right move is to contact
STANDS4 and ask them to exempt the `services/v2/` endpoint from the WAF rule. Until then the service
is effectively out of order, whatever the code does.

### 9.8 Found and fixed during the smoke test of §5.3 and §5.7 (2026-11-29)

* **An empty "No lyrics search filter" overrode "Skip existing lyrics".** `"".Split(',', ';')`
  yields `[""]`, and every text contains the empty string, so "Search all" searched every song again
  and overwrote existing lyrics in the grid. The bug was old but hidden by a non-empty filter; it
  surfaced when the data file was recreated. Fixed with `Utility.SplitToTrimmedList`, and
  `Utility.Contains` now ignores empty entries. The list is rebuilt on every "Search all", so a change
  in Options takes effect without a restart, and the field's help text has been rewritten. Covered by
  new tests in `UtilityTests`.
* **A Musixmatch failure status turned into a `RuntimeBinderException`.** The API answers HTTP 200
  and puts the real status in `message.header.status_code`; on failure `body` is an empty array.
  `MusiXmatchService` now reads the status first: 404 is "not found", 401/402/403/429 disable the
  service with a readable `LyricsQuotaExceededException`, and other codes raise a
  `LyricServiceBaseException`.

### 9.9 A disabled service is enabled again after a restart (low, new)

> <span style="color:#0A6E85">**&#10004; Resolved 2026-11-30.**</span> **The behaviour is decided to be the desired one for all lyric services:** a service that disables itself stays off for the rest of the session only, and is active again after a restart.
>
> Correction: the behaviour only held by accident. `LyricSearch` set `IsActive = false` on the Core's live service, and any later save of the live model — Save, closing the LyricForm, the service form, a changed column width — wrote it to the file. Now the new `[XmlIgnore] SuspendedReason` is set instead (`IsSuspended` is derived from it), and `ActiveLyricServices` leaves suspended services out; `IsActive` is the user's own choice alone. The data file schema is unchanged.
>
> The service form shows a suspended service unchecked and in grey text, with the reason as tooltip; ticking it resumes the service at once. Smoke-tested 2026-11-30.
>
> Two small things remain: the services' own error messages still say "disabled", and a quota overrun at startup (`RefreshServiceSettingsAsync`) still clears `IsActive` permanently — of no practical consequence today, because the Stands4 quota calculation is switched off.
>
> <span style="color:#0A6E85">**&#10004; Fixed 2026-12-02.**</span> Both small things. The messages now say the service is suspended for the rest of the session and can be resumed in the service form. The startup quota check is removed: it also threw an exception that aborted loading the services after it. The quota is already checked before every request, so an exhausted quota is reported at the first search and suspends the service there.

When a service disables itself — the AZLyrics IP-ban page, the Stands4 quota, a Musixmatch failure
status — `IsActive = false` is only set on the object in memory. `LyricSearch` reloads the data file
into a local variable and saves that, so the change never reaches the file; probably the same cause
as §9.1. Confirmed in the smoke test on 2026-11-29. That "Search all" stops at the first service
failure, on the other hand, has been decided to keep.

### 9.10 Found and fixed for 1.4.0 (2026-12-03/04)

> <span style="color:#0A6E85">**&#10004; Resolved 2026-12-04.**</span> Defects that were not in the report but were found and fixed while working on 1.4.0.

* **The data file and the logs did not follow a moved Documents folder.** The paths were written as
  `%USERPROFILE%\Documents\…`, and `%USERPROFILE%` never moves along. They now use the token
  `%MYDOCUMENTS%`, which `Utility.ExpandPath` expands to `Environment.GetFolderPath(MyDocuments)`, and
  log4net uses `%envFolderPath{MyDocuments}`. The first start copies the data files from the old
  folder if the new one is empty. That copy is untested, as no development machine has a moved
  Documents folder without a junction; the release notes say so. Options shows the actual paths and
  has a button that opens the folder.
* **A search could fail with "Collection was modified".** See the note under §5.5.
* **The installer is split in two.** `Setup.iss` is compiled twice (`/DProduct=Plugin|Standalone`)
  into `LyricsFinderPluginSetup.exe` and `LyricsFinderStandaloneSetup.exe`, each with its own AppId
  and its own entry in Installed apps. Both remove an installation made by the old combined
  installer, and the plug-in setup asks the user to close Media Center before installing and
  uninstalling, as MC keeps the plug-in DLLs locked.
* **The stand-alone program could be started more than once.** Two instances overwrote each other's
  `LyricsFinder.xml`. A named mutex (`Local\`) now allows one per user session, and a second start
  brings the open window to the front.
* **The exe had no icon.** `LyricsFinderExe` lacked an `ApplicationIcon`, so Windows showed its
  default icon. `Guitar.ico` is now used for the exe, the window, both setups and Installed apps.
