# LyricsFinder / JRiver.MediaCenter — arkitektur- og onboarding-rapport

Status: gennemgang pr. 2026-08-25 på branch `master`, statusopdateret 2026-12-04.
§5.1, §5.3, §5.4, §5.6, §5.7, §5.8 og §5.9 er rettet og testet; resten står i [afsnit 9](#9-udestående).

> Dansk udgave. Den engelske oversættelse ligger i [`solution-overview.en.md`](solution-overview.en.md).

---

## Indholdsfortegnelse

- [1. Hvad er det her?](#1-hvad-er-det-her)
  - [1.1 Solutions](#11-solutions)
- [2. Projekter og afhængigheder](#2-projekter-og-afhængigheder)
  - [2.1 Ikke-kode-projekter](#21-ikke-kode-projekter)
  - [2.2 Vigtig arkitekturdetalje: lyric-services indlæses dynamisk](#22-vigtig-arkitekturdetalje-lyric-services-indlæses-dynamisk)
- [3. Target frameworks, pakker og central konfiguration](#3-target-frameworks-pakker-og-central-konfiguration)
  - [3.1 Runtime-pakker](#31-runtime-pakker)
  - [3.2 Central konfiguration](#32-central-konfiguration)
- [4. Arkitektur og dataflow](#4-arkitektur-og-dataflow)
  - [4.1 Opstart](#41-opstart)
  - [4.2 Forbindelse til Media Center](#42-forbindelse-til-media-center)
  - [4.3 Søgeforløbet](#43-søgeforløbet)
  - [4.4 Persistering](#44-persistering)
- [5. Tekniske risici, code smells og sikkerhed](#5-tekniske-risici-code-smells-og-sikkerhed)
  - [5.1 `XmlSerializer` med `knownTypes` → assembly-læk (høj)](#51-xmlserializer-med-knowntypes--assembly-læk-høj) <span style="color:#0A6E85">**&#10004; Løst 2026-08-26**</span>
  - [5.2 Tællere gemmes muligvis aldrig (høj)](#52-tællere-gemmes-muligvis-aldrig-høj) <span style="color:#0A6E85">**&#10004; Løst 2026-11-30**</span>
  - [5.3 HttpClient genskabes ved hvert autentificeret kald (høj)](#53-httpclient-genskabes-ved-hvert-autentificeret-kald-høj) <span style="color:#0A6E85">**&#10004; Løst 2026-11-29**</span>
  - [5.4 Ingen URL-encoding i MCWS-kald (høj)](#54-ingen-url-encoding-i-mcws-kald-høj) <span style="color:#0A6E85">**&#10004; Løst 2026-08-26**</span>
  - [5.5 Trådmodellen holder kun ved et tilfælde (medium-høj)](#55-trådmodellen-holder-kun-ved-et-tilfælde-medium-høj) <span style="color:#0A6E85">**&#10004; Løst 2026-12-19**</span>
  - [5.6 `WhenAny(predicate)` sluger ikke undtagelser som forventet (medium)](#56-whenanypredicate-sluger-ikke-undtagelser-som-forventet-medium) <span style="color:#0A6E85">**&#10004; Løst 2026-08-28**</span>
  - [5.7 CancellationToken når aldrig HTTP-laget (medium)](#57-cancellationtoken-når-aldrig-http-laget-medium) <span style="color:#0A6E85">**&#10004; Løst 2026-11-29**</span>
  - [5.8 CR+LF overlever ikke konfigurationsfilen (medium)](#58-crlf-overlever-ikke-konfigurationsfilen-medium) <span style="color:#0A6E85">**&#10004; Løst 2026-08-26**</span>
  - [5.9 To uens serialiseringsstier (medium, bør verificeres)](#59-to-uens-serialiseringsstier-medium-bør-verificeres) <span style="color:#0A6E85">**&#10004; Løst 2026-08-26**</span>
  - [5.10 Sikkerhed](#510-sikkerhed)
  - [5.11 Byggeopsætning](#511-byggeopsætning)
  - [5.12 Øvrige code smells](#512-øvrige-code-smells)
- [6. Testhuller](#6-testhuller)
  - [6.1 Helt utestet](#61-helt-utestet)
  - [6.2 Et udbygget test-regime](#62-et-udbygget-test-regime)
- [7. Build-, test- og køre-kommandoer](#7-build--test--og-køre-kommandoer)
  - [7.1 Forudsætninger](#71-forudsætninger)
  - [7.2 Restore og build](#72-restore-og-build)
  - [7.3 Tests](#73-tests)
  - [7.4 Kørsel](#74-kørsel)
  - [7.5 Logs og data](#75-logs-og-data)
- [8. Hvis jeg skulle prioritere](#8-hvis-jeg-skulle-prioritere)
- [9. Udestående](#9-udestående)
  - [9.1 Tællerne vedligeholdes skævt i `LyricSearch` (medium, ny)](#91-tællerne-vedligeholdes-skævt-i-lyricsearch-medium-ny) <span style="color:#0A6E85">**&#10004; Løst 2026-11-30**</span>
  - [9.2 Tre uafhængige regler for daglig nulstilling (lav, ny)](#92-tre-uafhængige-regler-for-daglig-nulstilling-lav-ny)
  - [9.3 `DailyQuota` seedes aldrig fra `App.config` (lav, ny)](#93-dailyquota-seedes-aldrig-fra-appconfig-lav-ny)
  - [9.4 `IsConfigurationFileUsed` er `static` (lav, ny)](#94-isconfigurationfileused-er-static-lav-ny) <span style="color:#0A6E85">**&#10004; Løst 2026-12-01**</span>
  - [9.5 Rå interpolation lever stadig i lyric-tjenesterne (medium)](#95-rå-interpolation-lever-stadig-i-lyric-tjenesterne-medium) <span style="color:#0A6E85">**&#10004; Løst 2026-12-02**</span>
  - [9.6 Stadig åbne fra afsnit 5 og 6](#96-stadig-åbne-fra-afsnit-5-og-6)
  - [9.7 STANDS4 ligger bag en AWS WAF-challenge — appen får 202 og tom body (høj, ny)](#97-stands4-ligger-bag-en-aws-waf-challenge--appen-får-202-og-tom-body-høj-ny)
  - [9.8 Fundet og rettet under røgtesten af §5.3 og §5.7 (2026-11-29)](#98-fundet-og-rettet-under-røgtesten-af-53-og-57-2026-11-29) <span style="color:#0A6E85">**&#10004; Løst 2026-11-29**</span>
  - [9.9 En fraslået tjeneste er slået til igen efter genstart (lav, ny)](#99-en-fraslået-tjeneste-er-slået-til-igen-efter-genstart-lav-ny) <span style="color:#0A6E85">**&#10004; Løst 2026-11-30**</span>
  - [9.10 Fundet og rettet til 1.4.0 (2026-12-03/04)](#910-fundet-og-rettet-til-140-2026-12-0304) <span style="color:#0A6E85">**&#10004; Løst 2026-12-04**</span>

---

## 1. Hvad er det her?

Repoet indeholder udvidelser til **JRiver Media Center** (MC). Langt hovedparten er
**LyricsFinder**: et værktøj der henter sangtekster fra online lyric-tjenester og skriver dem
tilbage i MC's mediebibliotek.

Samme kode udgives i to skikkelser:

| Udgave | Assembly | Vært |
|---|---|---|
| Stand-alone | `LyricsFinderExe.exe` | Windows Forms-app |
| MC plug-in | `LyricsFinderPlugin.dll` | COM-objekt indlejret i Media Center |

Begge er tynde skaller omkring `LyricsFinderCore`, en `UserControl` der indeholder hele UI'et
og al logik. `LyricsFinderPlugin` **arver** direkte fra `LyricsFinderCore`, og `MainForm` i
exe'en hoster den samme kontrol. Konstruktørflaget `base(isStandAlone, entryAssembly)`
er den eneste reelle forskel (bl.a. hvilken log4net-konfiguration der læses).

### 1.1 Solutions

| Fil | Indhold |
|---|---|
| `LyricsFinder.sln` | **Den aktive solution.** 16 projekter inklusive `LyricsFinder.Tests`. |
| `Visualizations.sln` | Indeholder kun `Visualizations`-projektet. |

Øvrige `.sln`-filer under `Lib/` og `C# Plugin Template/` er tredjeparts SDK-eksempler og
skabeloner — ikke en del af produktet.

---

## 2. Projekter og afhængigheder

Alle projekter er **klassiske (non-SDK) csproj'er**, `net48`, `AnyCPU`, med `packages.config`
til NuGet. `Directory.Build.props` sætter kun én ting globalt: `LangVersion 13.0`
(C# 13 mod .NET Framework 4.8 — understøttet, men uden runtime-features).

```
                    ┌──────────────────┐        ┌────────────────────┐
                    │ LyricsFinderExe  │        │ LyricsFinderPlugin │
                    │   (WinExe)       │        │  (COM, arver Core) │
                    └────────┬─────────┘        └─────────┬──────────┘
                             │                            │
                             └────────────┬───────────────┘
                                          ▼
                              ┌────────────────────────┐
                              │   LyricsFinderCore     │  ← UI + orkestrering + datamodel
                              │  (Library, COM-synlig) │
                              └───┬───────────┬────────┘
                                  │           │
                    ┌─────────────┘           └──────────────┐
                    ▼                                        ▼
          ┌──────────────────┐                    ┌────────────────────┐
          │    McWsProxy     │                    │ MessageInspection  │
          │ (MCWS REST-klient)│                   │  (WCF-tracing)     │
          └────────┬─────────┘                    └─────────┬──────────┘
                   │                                        │
                   └──────────────┬─────────────────────────┘
                                  ▼
                        ┌──────────────────┐
                        │     Utility      │  ← strenge, HTTP, async/UI-helpers, XML
                        └──────────────────┘
                                  ▲
   ┌──────────────────────────────┴──────────────────────────────┐
   │  6 lyric-service-plugins (hver: Library + MSTest i samme dll)│
   │  AZLyrics · CajunLyrics · ChartLyrics · Lololyrics ·         │
   │  MusiXmatch · Stands4                                        │
   │  → refererer Core + McWsProxy + Utility                      │
   └──────────────────────────────────────────────────────────────┘
```

### 2.1 Ikke-kode-projekter

| Projekt | Rolle |
|---|---|
| `Installation` | Console-exe der **pakker release-zips**. Ejer også `SharedAssemblyInfo.cs` (delt version for alle assemblies) og `Setup.iss` (Inno Setup). |
| `Documentation` | Tom `Main()`. Findes kun for at kopiere HTML-dokumentation til `Build/`. |
| `MjpCreator` | Genererer MC `.mjp`-pakkefiler. **Ikke længere brugt** (kaldet er udkommenteret i `Installation/Program.cs` siden v1.3.1 — MC bruger RegSvr32, ikke RegAsm). |
| `Visualizations` | ASP.NET-baseret; kun i `Visualizations.sln`. Uafhængig af LyricsFinder. |

### 2.2 Vigtig arkitekturdetalje: lyric-services indlæses dynamisk

`LyricsFinderCore` refererer **ikke** service-projekterne. I stedet scanner
`InitLyricServicesAsync()` (`LyricsFinderCore.Private.cs:524`) programmappen, kalder
`Assembly.LoadFrom()` på **hver `*.dll`**, og instantierer alle typer der nedarver fra
`AbstractLyricService`. Service-projekterne har derimod compile-time-reference *til* Core
(for at kunne arve). Afhængigheden er altså vendt om ved runtime — deraf `ProjectDependencies`
i .sln-filen og de mange `xcopy`-post-build-events.

---

## 3. Target frameworks, pakker og central konfiguration

* **TFM** (Target Framework Moniker): `net48` overalt. `LangVersion 13.0`.
* **Signering:** `LyricsFinderCore`, `LyricsFinderPlugin`, `McWsProxy`, `Utility`,
  `MessageInspection` er strong-named. `.snk`-filerne ligger i repoet.
* **COM:** `LyricsFinderCore` og `LyricsFinderPlugin` er `ComVisible` med `ProgId`.
  De registreres i registry af plug-in-setup'en (RegAsm), ikke af buildet; `RegisterForComInterop` blev
  fjernet fra Debug 2026-11-29, så Visual Studio skal ikke længere køre som administrator. `LyricsFinderPlugin` har en `COMReference` til MC's type-library
  (GUID `{03457D73-…}`), som kun kan resolves hvis Media Center er installeret.

### 3.1 Runtime-pakker

*Udviklings- og analyzer-pakker er udeladt.*

| Pakke | Version | Bruges af |
|---|---|---|
| `log4net` | 3.5.0 | Core |
| `Newtonsoft.Json` | 13.0.4 | Core, MusiXmatch |
| `HtmlAgilityPack` | 1.13.1 | AZLyrics, Lololyrics |
| `Microsoft.CodeAnalysis.NetAnalyzers` | 10.0.403 | alle |
| MSTest 4.5.2 + `Microsoft.NET.Test.Sdk` 18.11.0 | | de 6 service-projekter og `LyricsFinder.Tests` |

Service-projekterne og `LyricsFinder.Tests` trækker desuden omkring 20 transitive pakker ind via
testpakkerne. `Microsoft.ApplicationInsights` er låst til 2.x i `packages.config` og
`.github/dependabot.yml`, fordi 3.x trækker Azure, OpenTelemetry og `Microsoft.Extensions.*` med,
omkring 38 ubrugte pakker mere pr. projekt. Testpakkerne følger af at unit-tests bor i **samme
assembly** som produktionskoden — se §6.2.

### 3.2 Central konfiguration

| Fil | Betydning |
|---|---|
| `LyricsFinderCore/App.config` → `LyricsFinderCore.dll.config` | `localAppDataFile` = `%MYDOCUMENTS%\LyricsFinder\LyricsFinder.xml` (udvides af `Utility.ExpandPath` til den rigtige Documents-mappe, se §9.10) |
| `LyricsFinderCore/Log4net.Standalone.xml` / `Log4net.Plugin.xml` | log4net-appenders, logfiler i samme mappe |
| `LyricServices/*/App.config` | Kun **initiel** seeding af `ServiceName`, `CreditUrl`, `Comment` osv. Efter første start læses alt fra XML-datafilen. |
| `Installation/Properties/SharedAssemblyInfo.cs` | `AssemblyVersion 1.3.7.0` (linket ind i Core, Exe og Plugin) |

---

## 4. Arkitektur og dataflow

### 4.1 Opstart

```
Program.Main / Plugin.Init
  → LyricsFinderCore.InitCoreAsync()
      1. InitLoggingAsync()          – vælger Standalone- eller Plugin-log4net-config
      2. LyricsFinderCoreConfigurationSectionHandler.Init()
      3. InitLocalDataAsync()
           a. sikrer/tester skriveadgang til datamappen
           b. InitLyricServicesAsync()  → Assembly.LoadFrom på alle *.dll
           c. LyricsFinderDataType.Load(xml)  → deserialiser tidligere gemte services
           d. flet nye services ind + RefreshServiceSettingsAsync() pr. service
      4. hvis MCWS-opsætning mangler → OptionForm
      5. McRestService.Init(accessKey, url, user, password)   ← statiske felter
      6. ReloadPlaylistAsync(isReconnect: true)
```

### 4.2 Forbindelse til Media Center

`McWsProxy` er en **statisk** klasse over MC's REST-API (MCWS, default
`http://localhost:52199/MCWS/v1`).

```
ConnectAsync()
  → GET /Alive             (retry op til MaxMcWsConnectAttempts, 500 ms pause)
  → sammenlign AccessKey med den konfigurerede
  → GET /Authenticate      (Basic auth, bruger/password)  → McWsToken gemmes statisk
  → alle øvrige kald sender ?Token=<McWsToken> i query-strengen
```

### 4.3 Søgeforløbet

```
SearchAllProcessAsync
  ├─ opretter MaxQueueLength (default 10) "workers" over én delt Queue<int>
  └─ hver worker:
       row = MainGridView.Rows[i]
       LyricSearch.SearchAsync(data, mcItem, …)
         ├─ for hver aktiv service: service.Clone()   ← klon pr. søgning, undgår delt state
         │     → clone.ProcessAsyncWrapper(mcItem, ct, isGetAll)
         │          → ProcessAsync (service-specifik: HTTP/HTML-scrape/SOAP/JSON)
         │          → hvis intet fundet: prøv igen uden parentes-tekst i artist/album/titel
         │          → AddFoundLyric() → FoundLyricList + hit-tællere
         ├─ isGetAll        : Task.WhenAll (alle services parallelt)
         ├─ serielt-flag    : await hver task i rækkefølge, stop ved første hit
         └─ ellers          : AsyncUtility.WhenAny(predicate) – første service med hit vinder
       finally: genindlæs XML-datafil, læg klonernes tællere tilbage, gem XML igen
  └─ resultat skrives i DataGridView-cellen (endnu ikke i Media Center)
```

Bemærk: søgeresultatet lander **kun i gridet**. Først når brugeren gemmer, kaldes
`McRestService.SetInfoAsync(key, "Lyrics", lyrics)` (`LyricsFinderCore.Private.cs:879`)
som skriver teksten tilbage til MC.

### 4.4 Persistering

Al brugerdata — MCWS-URL/bruger/password, vinduespositioner, gridkolonner, og **hele
service-listen med tokens og tællere** — ligger i én XML-fil,
`LyricsFinder.xml` i brugerens Documents-mappe, serialiseret med `XmlSerializer`
via `SharedComponents.Serialize`. `LyricsFinderDataType.IsChanged` afgør "dirty" ved at
**serialisere hele objektet til en streng og sammenligne med en gemt baseline-streng**.

---

## 5. Tekniske risici, code smells og sikkerhed

Sorteret efter hvor meget de betyder i praksis.

### 5.1 `XmlSerializer` med `knownTypes` → assembly-læk (høj)

> <span style="color:#0A6E85">**&#10004; Løst 2026-08-26.**</span> Alle fire konstruktionssteder i `SharedComponents/Utility/Serialize.cs` går nu
> gennem en privat `GetSerializer(Type, Type[])` med en statisk
> `ConcurrentDictionary<string, XmlSerializer>`, nøglet på `AssemblyQualifiedName`. Fordi den
> cachede instans er delt, til- og afmelder `XmlDeserializeFromString` nu `UnknownElement`
> under `lock (serializer)` med en `finally`. Kommentaren “Not used in this solution version”
> øverst i filen er fjernet.
>
> Præcisering: lækket ramte også `Stands4Service`. Fordi `knownTypes` er `params`, rammer selv
> et *tomt* array den ikke-cachende overload — rettelsen ruter derfor en tom liste til
> `XmlSerializer(Type)`. Det per-sang `Load` i `LyricSearch`'s `finally` er fjernet
> 2026-11-30; se §9.1.

`Serialize.ToXmlWithNewlines` og `XmlDeserializeFromString` kalder
`new XmlSerializer(type, knownTypes)`. **Kun** overloads `XmlSerializer(Type)` og
`XmlSerializer(Type, string)` cacher den genererede serialiserings-assembly; alle andre
overloads genererer en ny dynamisk assembly pr. kald, som aldrig kan unloades.

Kaldsstien gør det alvorligt: `IsChanged` serialiserer hele datamodellen ved **hvert opslag**,
`SaveAsync` gør det igen, og `LyricSearch.SearchAsync` kører `Load` + `SaveAsync` i sin
`finally` for **hver eneste sang**. En søgning over en playliste på 1000 numre giver derfor
i størrelsesordenen tusindvis af dynamiske assemblies plus lige så mange fulde
læse/skrive-runder på XML-filen. Forventet symptom: voksende hukommelsesforbrug og
stigende langsommelighed jo længere en "Search all" kører.

### 5.2 Tællere gemmes muligvis aldrig (høj)

> <span style="color:#0A6E85">**&#10004; Løst 2026-11-30.**</span> Rettet sammen med §9.1: `LyricSearch` indlæser ikke længere datafilen pr. sang, men lægger klonernes tællere på Core'ens levende tjenester og gemmer den levende model. Røgtestet 2026-11-30.
>
> Præcisering: tællerne gik ikke tabt — de blev siddende i den levende model og blev skrevet af andre gemninger. Det var gemningen pr. sang der aldrig skrev noget, se §9.1.

I `LyricSearch.SearchAsync` (`LyricSearch.cs:128`) **overskrives parameteren**
`lyricsFinderData` med et frisk objekt fra disk. Derefter lægges klonernes tællere tilbage på
`service`-objekterne, som stammer fra den **oprindelige** (nu overskrevne) instans — men
`SaveAsync()` kaldes på den **nyindlæste** instans. Forøgelserne af `RequestCountTotal` /
`HitCountTotal` skrives altså til objekter der ikke gemmes. Dette bør verificeres mod
faktisk observeret adfærd, men koden læser som en fejl.

### 5.3 HttpClient genskabes ved hvert autentificeret kald (høj)

> <span style="color:#0A6E85">**&#10004; Løst 2026-11-29.**</span> `Utility` har nu én statisk anonym
> `HttpClient`, som aldrig genskabes, og én klient med credentials, som kun oprettes på ny når
> brugernavn eller password skifter. Den gamle klient disposes ikke, så et kald der er i gang kan
> gøre sig færdigt, og `PreAuthenticate` sparer 401-runden på hvert kald efter det første. Alle kald
> går gennem `SendAsync`, og timeout sættes pr. kald med en linked `CancellationTokenSource` og
> `CancelAfter`, så `TimeSpan`-overløbet er væk. Røgtestet mod MC 36 2026-11-29.
>
> Tre præciseringer til teksten nedenfor: Racet er mest teoretisk, fordi `SetInfoAsync` kører
> sekventielt. `timeoutMilliSeconds` havde reelt ingen effekt for lyric-tjenesterne, fordi de bruger
> den anonyme klient, som aldrig fik sat en timeout; 0 eller negativ betyder nu 100 sekunder,
> `HttpClient`'s egen standard. Og `LyricServices\PostBuild.cmd` er fjernet i samme omgang, se §5.11.

`SharedComponents.Utility.CreateHttpClient` bliver kaldt fra `HttpGetStringAsync` /
`HttpGetImageAsync` **hver gang** der sendes brugernavn/password. Den `Dispose()`'r den
eksisterende statiske `HttpClient` og laver en ny. To problemer:

* **Socket exhaustion / TIME_WAIT** — det klassiske HttpClient-antimønster.
* **Race** — feltet `_httpClientWithCredentials` er statisk og muterbart. Kører to
  autentificerede kald samtidig (fx `SetInfoAsync` på flere rækker), kan det ene kald
  disposere den klient det andet er ved at bruge → `ObjectDisposedException`.

Bemærk også at `timeoutMilliSeconds` kun har effekt for den *credentialed* klient og kun
når den lige er blevet genskabt; `TimeSpan(ms * 10000)` overløber desuden ved
værdier over ca. 214 sekunder.

### 5.4 Ingen URL-encoding i MCWS-kald (høj)

> <span style="color:#0A6E85">**&#10004; Løst 2026-08-26.**</span> En ny `UrlEncoded()`-extension i
> `SharedComponents/Utility/Utility.cs` anvendes nu på hver interpoleret strengværdi i
> `McRestService.CreateRequestUrl` — `McWsToken` samt `field`/`value` i `SetInfo` og
> `GetInfo`/`GetInfoFull`. Det ubrugte `using System.Web` er fjernet. Verificeret mod en
> kørende Media Center-proces.
>
> To præciseringer til teksten nedenfor: `Uri`/`UriBuilder` escapede allerede mellemrum, CR+LF
> og ikke-ASCII, så det var reelt kun `&`, `#`, `+` og bogstavelige `%XX`-sekvenser der var i
> stykker. Og `HttpUtility` var aldrig et muligt valg — `McWsProxy.csproj` har ingen
> `System.Web`-reference. Samme rå interpolation findes stadig i lyric-tjenesterne
> (`CajunLyricsService`, `LololyricsService`, `MusiXmatchService`, `Stands4Service`) — bevidst
> uden for §5.4's scope.

`McRestService.CreateRequestUrl` bygger query-strenge med ren strenginterpolation. Der findes
**ikke ét eneste** kald til `Uri.EscapeDataString` / `HttpUtility.UrlEncode` i hele
kodebasen. Værst i:

```csharp
case McCommandEnum.SetInfo:
    sb.Append($"…&Field={field}&Value={value}");   // value = hele sangteksten
```

En sangtekst med `&`, `#`, `+` eller `%` bliver enten afkortet eller fejltolket, og fler-KB
tekster risikerer at overskride serverens URL-længdegrænse. `System.Web` er `using`'et i
filen, men `HttpUtility` bruges aldrig. Skrivning af lyrics burde være POST med body.

### 5.5 Trådmodellen holder kun ved et tilfælde (medium-høj)

`SearchAllProcessWorkerAsync` gør tre ting der normalt er ulovlige:

* `Queue<int>.Dequeue()` fra 10 samtidige workers uden lås (`Queue<T>` er ikke trådsikker).
* Direkte adgang til `MainGridView.Rows[…]` og celleværdier fra async-workers.
* `IsDataChanged`-**getteren** har sideeffekter — den sætter `FileSaveMenuItem.Enabled` og
  `DataChangedTextBox.Visible`.

Det virker i praksis, fordi ingen af de awaits der ligger på vejen tilbage til workeren
bruger `ConfigureAwait(false)`, så alle continuations postes tilbage til UI-tråden og
serialiseres dermed. Men det er en usynlig kontrakt: **ét enkelt `ConfigureAwait(false)`
tilføjet et vilkårligt sted i `LyricSearch` eller `AbstractLyricService`-kæden vil ødelægge
både køen og grid-adgangen.** Brug `ConcurrentQueue<int>.TryDequeue` og eksplicit
UI-marshalling i stedet for at stole på synkroniseringskonteksten.

> <span style="color:#0A6E85">**&#10004; Bekræftet og delvist rettet 2026-12-04.**</span> Risikoen viste sig i `AbstractLyricService.ExtractAllLyricTextsAsync`: den henter alle hits parallelt med `ConfigureAwait(false)`, så to fund kunne nå `AddFoundLyric` samtidig og fejle med "Collection was modified". Rettet med en lås pr. instans om listen over fundne tekster. Køen og grid-adgangen ovenfor er uændrede.

> <span style="color:#0A6E85">**&#10004; Løst 2026-12-19 (1.4.1).**</span> Køen er nu en `ConcurrentQueue<int>`, og workerne læser og skriver kun griddet i to blokke pr. sang, som kører på UI-tråden (`RunOnUiThread`). Getteren for `IsDataChanged` har ikke længere bivirkninger. En rettelse til teksten ovenfor: en `ConfigureAwait(false)` i `LyricSearch` eller en tjeneste påvirker ikke workerens egne `await`; den reelle risiko var en manglende WinForms synchronization context, som plug-in'et mistede efter det første modale vindue indtil 2026-12-18.

### 5.6 `WhenAny(predicate)` sluger ikke undtagelser som forventet (medium)

> <span style="color:#0A6E85">**&#10004; Løst 2026-08-28.**</span> `AsyncUtility.WhenAny` anvender nu kun prædikatet på tasks med status `RanToCompletion`, så `.Result` ikke længere kan kaste `AggregateException`. Fejlede og annullerede tasks springes over, og `CollectExceptions` i `finally`-blokken i `LyricSearch` samler fejlene med deres oprindelige typer, både i den parallelle og den serielle sti. Dækket af hermetiske tests i `Tests/LyricsFinder.Tests`, som kørte grønt 2026-11-08.

`AsyncUtility.WhenAny` (`AsyncUtility.cs:378`) kalder `condition(task)`, og prædikatet i
`LyricSearch` er `t => t.Result.LyricResult == …`. På en fejlet task kaster `.Result` en
**`AggregateException`**, ikke den oprindelige `LyricServiceBaseException`. Derfor rammer
`catch (LyricServiceBaseException)` i `LyricSearch.cs:112` ikke, og en kvoteoverskridelse
i den parallelle sti propagerer som en uventet undtagelsestype. Samme mønster i den serielle
sti (`LyricSearch.cs:102`, `task.Result` efter `await`).

### 5.7 CancellationToken når aldrig HTTP-laget (medium)

> <span style="color:#0A6E85">**&#10004; Løst 2026-11-29.**</span> Token'et når nu helt ned:
> `AbstractLyricService.HttpGetStringAsync` og `Utility.HttpGetStringAsync`/`HttpGetImageAsync` tager
> en `CancellationToken`, og `AsyncUtility.RandomizedDelayAsync` bruger `Task.Delay(int,
> CancellationToken)`. En annulleret søgning rapporteres ikke længere som en tjenestefejl, og de
> berørte rækker vises som "Canceled". Dækket af hermetiske tests (`HttpCancellationTests`,
> `AsyncUtilityTests`) og røgtestet 2026-11-29: Stop under "Search all" bider inden for få sekunder
> og uden fejldialog. `McWsProxy` har stadig ingen token; dens kald går til den lokale Media Center.
>
> Præcisering: under testen 2026-11-08 viste det sig, at Stop ikke bare var langsom som beskrevet
> nedenfor — den fejlede også før rettelsen.

Token'et trædes pænt gennem hele det øverste lag og stopper så brat.

Kæden er intakt hele vejen ned:
`SearchAllProcessWorkerAsync` → `LyricSearch.SearchAsync(…, cancellationToken, …)` →
`ProcessAsyncWrapper` → `ProcessAsync` → `ExtractAllLyricTextsAsync` →
`ExtractOneLyricTextAsync(uri, cancellationToken)`.

Bruddet sker i `AbstractLyricService.HttpGetStringAsync(Uri requestUri)`
(`AbstractLyricService.cs:441`), som ikke tager et token og kalder videre til
`SharedComponents.Utility.HttpGetStringAsync(requestUri, timeoutMilliSeconds: TimeoutMilliSeconds)`.
Hverken den eller `HttpGetImageAsync` har en `CancellationToken`-parameter, og `McWsProxy`
indeholder **nul** forekomster af typen overhovedet.

**Konsekvensen er brugersynlig:** Stop under en "Search all" afbryder ikke en igangværende
forespørgsel — den forhindrer kun at næste emne påbegyndes.
`AsyncUtility.RandomizedDelayAsync` forværrer det: dens `Task.Delay(delay)` tager heller intet
token, så med en høj `DelayMilliSecondsBetweenSearches` kan Stop tage flere sekunder pr. worker
før den bider.

**Implementeringsdetalje der bider med det samme:** på .NET Framework 4.8 har
`HttpClient.GetStringAsync` **ingen** CancellationToken-overload — den kom først i .NET 5.
Rettelsen kræver derfor `SendAsync(HttpRequestMessage, cancellationToken)` efterfulgt af
`ReadAsStringAsync()`. Det er nøjagtig den ombygning §5.3 allerede foreslår for at slippe af med
den genskabte `HttpClient`, så de to bør laves i samme ombæring.
`Task.Delay(int, CancellationToken)` findes derimod på net48 og er en ren tilføjelse.

`CLAUDE.md` foreskriver "Use CancellationToken in I/O, database, and HTTP calls where
appropriate", så dette er et hul i forhold til projektets egne regler og ikke blot en
forbedring.

### 5.8 CR+LF overlever ikke konfigurationsfilen (medium)

> <span style="color:#0A6E85">**&#10004; Løst 2026-08-26.**</span> `AbstractLyricService` har fået `ReadServiceSettings(Assembly)`, en
> `ServiceSettings`-dictionary og en etarguments `ServiceSettingsValue(key)`. Konfigurationen
> læses nu direkte som XML, og **begge former understøttes**: attributformen med `&#xD;&#xA;`
> og en `lyricService`-sektion med ét child-element pr. indstilling. Ved sammenstød vinder
> elementformen. Det gamle `Settings`-par er bevaret for kompatibilitet.
>
> Begge former blev først afprøvet mod en kørende Media Center — Stands4 på elementformen, de
> øvrige fem entitiserede. Derefter er **alle seks tjenester lagt om til elementformen**.
> Attributformen læses stadig, men ingen konfigurationsfil bruger den længere; kun MusiXmatch
> har en `appSettings` tilbage, med den ene `ClientSettingsProvider.ServiceUri` der hører til
> .NET's eget maskineri. Hver eneste værdi er verificeret byte-identisk med den attributversion
> den erstattede.
>
> Rettelse til teksten nedenfor: et dobbelt mellemrum er *ikke* signaturen på CR+LF. XML
> normaliserer CR+LF til ét LF (§2.11) *før* attributnormaliseringen (§3.3.3), så ét linjeskift
> giver ét mellemrum. De dobbelte mellemrum stammer fra et overskydende mellemrum før
> linjeskiftet.

Flerlinjede værdier mister deres linjeskift. Det rammer både når `LyricsFinder.xml` oprettes
første gang, og ved efterfølgende gem.

**Mekanismen** er XML'ens regel om attributnormalisering (XML 1.0 §3.3.3): et *bogstaveligt*
CR, LF eller TAB inde i en **attributværdi** bliver erstattet af ét mellemrum af enhver
konform parser. Linjeskiftet er væk allerede når værdien læses, og kan ikke gendannes bagefter.
Kun tegnreferencerne `&#xD;` / `&#xA;` overlever. Service-indstillingerne bor netop i
attributter — `<add key="Comment" value="…" />` — og er derfor eksponeret.

**Beviset ligger i repoet.** MusiXmatch skriver sin `Comment` med entiteter og klarer sig
helt igennem til datafilen:

```xml
<!-- MusiXmatchService/App.config -->
value="No user ID required.&#xD;&#xA;Token required, may be obtained from:&#xD;&#xA;…"
```
```xml
<!-- LyricsFinder.xml, linje 118-121 -->
<Comment>No user ID required.&#xD;
Token required, may be obtained from:&#xD;
…</Comment>
```

AZLyrics og Stands4 skriver rå linjeskift i attributten, og deres tekst står nu med
**dobbelte mellemrum** præcis dér hvor linjeskiftene var — signaturen på at CR og LF hver
især er blevet til ét mellemrum:

```
"No user ID or token required.··Use this service for manual lyric searches only,··as automatic…"
```

Det gælder allerede i `HEAD`, ikke kun i arbejdstræet: skaden er sket engang tidligere og er
blevet committet, og de tre `App.config`-filer er dermed selv blevet den korrupte kilde.

#### 5.8.1 Tællingen bekræfter at skrivestien selv er sund

En optælling af den aktuelle datafil
(`%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`, 9257 bytes):

| Måling | Antal |
|---|---|
| `&#xD;`-entiteter | 12 |
| Bogstavelige CR-bytes | 160 |
| Bogstavelige LF-bytes | 172 |

De 160 CR indgår alle i CR+LF-par og stammer fra `Indent = true`, hvis `NewLineChars` som
standard er `"\r\n"` — det er ren pretty-printing mellem elementer. De resterende
`172 − 160 = 12` løse LF matcher **nøjagtigt** de 12 entiteter: hvert indlejret linjeskift i
tekstindhold er skrevet som `&#xD;` plus et bogstaveligt LF, præcis som
`NewLineHandling.Entitize` foreskriver. Ingen af dem er gået tabt.

Konklusionen er derfor entydig: `XmlSerializeToFile` gør det rigtige, og fejlen ligger
udelukkende opstrøms i `App.config`-attributterne. Det er også grunden til at en rettelse i
serialiseringskoden ikke vil hjælpe — kilden skal repareres.

#### 5.8.2 Konsekvens for de to symptomer

* *Ny fil* — `AbstractLyricService.RefreshServiceSettingsAsync` seeder `Comment`,
  `CreditTextFormat` m.fl. fra `App.config` via `ServiceSettingsValue`. Parseren afleverer
  allerede fladet tekst, så en frisk `LyricsFinder.xml` arver fladningen. Datafilens
  skrivestí er i sig selv korrekt — kilden var ødelagt inden.
* *Gem af ændringer* — så længe værdierne skrives tilbage i en attribut uden entitisering,
  flades de igen ved næste læsning. Runden er tabsgivende hver gang.

Bemærk hvor det gør ondt: `CreditTextFormat` er den blok der føjes til **hver eneste gemt
sangtekst** i mediebiblioteket. Den er intakt i den nuværende datafil (`&#xD;` på linje
125-133), men den ligger i samme attribut-lag og er ét fladningsuheld fra at mangle sine
linjeskift i alt hvad der er gemt.

#### 5.8.3 Retningen på en rettelse

Den hurtige udvej er at bruge `&#xD;&#xA;` i alle
`App.config`-attributter, som MusiXmatch allerede gør. Det virker, men entiteterne skal
vedligeholdes i hånden for evigt — en udvikler der trykker Enter i en attribut ødelægger
værdien uden at opdage det.

Den holdbare rettelse er at flytte de flerlinjede indstillinger ud af attributter og over i
child-elementer. Bemærk at reglen dér er en anden: i **elementindhold** normaliseres CR+LF til
et enkelt LF (XML 1.0 §2.11) — linjeskiftet *overlever* altså, det bliver bare LF i stedet for
CR+LF. Det er den afgørende forskel fra attributter, hvor bruddet forsvinder helt.

*Før — bruddet dør ved læsning:*

```xml
<appSettings>
  <add key="Comment" value="No user ID required.
Token required, may be obtained from:
https://about.musixmatch.com/api-pricing" />
</appSettings>
```

*Efter — bruddet overlever som LF:*

```xml
<lyricService>
  <ServiceName>MusiXmatch</ServiceName>
  <Comment>No user ID required.
Token required, may be obtained from:
https://about.musixmatch.com/api-pricing</Comment>
</lyricService>
```

Læsesiden bliver samtidig enklere. Indstillingerne bruges kun til seeding ved første start, så
hele `ConfigurationManager`-maskineriet kan udgå til fordel for almindelig XML-læsning:

```csharp
// Erstatter ConfigurationManager.OpenExeConfiguration(assy.Location) i RefreshServiceSettingsAsync
private static Dictionary<string, string> ReadServiceSettings(Type serviceType)
{
    var configPath = Assembly.GetAssembly(serviceType).Location + ".config";
    var ret = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    var doc = new XmlDocument { XmlResolver = null };

    using (var reader = XmlReader.Create(configPath, new XmlReaderSettings { XmlResolver = null }))
        doc.Load(reader);

    foreach (XmlNode node in doc.SelectNodes("/configuration/lyricService/*"))
    {
        // Elementindhold kommer tilbage med LF; WinForms vil have CR+LF.
        ret[node.Name] = node.InnerText.LfToCrLf();
    }

    return ret;
}
```

To pointer ved den form: `LfToCrLf()` findes allerede i `SharedComponents.Utility` og gør netop
det sidste skridt, og `XmlResolver = null` holder XXE-linjen fra resten af kodebasen.

Vær opmærksom på at `Utility.DllConfigurationFile()` *ikke* kan bruges her — den kalder
`Assembly.GetExecutingAssembly()` og peger derfor på `Utility.dll`, ikke på den service der
skal læses. `Assembly.GetAssembly(serviceType)` er den rigtige, og er også den form
`RefreshServiceSettingsAsync` allerede bruger.

Uanset hvilken vej der vælges: reparér samtidig de tre committede `App.config`-filer. Deres
linjeskift kan ikke udledes af koden og skal skrives ind igen i hånden.

### 5.9 To uens serialiseringsstier (medium, bør verificeres)

> <span style="color:#0A6E85">**&#10004; Løst 2026-08-26.**</span> En privat `ToXmlWithNewlinesCore(object, Type, Type[])` bærer nu logikken, og
> `XmlSerializeToString` sender `objectInstance.GetType()` i stedet for at lade `T` udlede til
> `object`. Streng- og filstien deler dermed serializer; `ToXmlWithNewlines<T>` er uændret.
>
> Præcisering: den konkrete konsekvens var at `InitialXml` fik rod-elementet `anyType` i stedet
> for `LyricsFinderDataType`. Om den `object`-typede serializer faktisk udelod felter blev
> aldrig verificeret — og behøver det ikke længere.

Beslægtet med ovenstående, og værd at se på i samme omgang. `Serialize` har to skrivestier
der ikke bruger den samme serializer:

* `XmlSerializeToFile` bruger `objectInstance.GetType()` — den konkrete type.
* `XmlSerializeToString` kalder `ToXmlWithNewlines<T>(this T obj, …)` med `objectInstance`
  **statisk typet som `object`**. Typeinferensen binder derfor `T` til `object`, og der
  konstrueres `new XmlSerializer(typeof(object), knownTypes)` — en anden serializer end
  filstien bruger.

Konsekvensen er at `IsChanged`-baselinen (`InitialXml`) produceres af en anden serializer end
den der skriver filen. De to er internt konsistente, så dirty-detektionen fungerer sandsynligvis
— men hvis den `object`-typede serializer udelader felter som den konkrete tager med, vil
ændringer i netop de felter ikke blive opdaget, og `SaveAsync` springer tavst gemningen over
(`if (IsChanged && IsSaveOk)`). Det er en plausibel medvirkende årsag til "ændringer bliver
ikke gemt", men jeg har ikke verificeret hvilke felter der reelt afviger.

### 5.10 Sikkerhed

| Emne | Vurdering |
|---|---|
| **MCWS-password i klartekst** | `MainDataType.McWsPassword` er `[XmlElement]` og gemmes ukrypteret i `LyricsFinder.xml` under `Documents`. Samme gælder Stands4-`Token`/`UserId` og MusiXmatch-token. Overvej DPAPI (`ProtectedData`) eller Windows Credential Manager. |
| **Token i query-streng** | `McWsToken` sendes som `?Token=…` i hver URL. Mod `localhost` er eksponeringen begrænset, men tokens havner i logfiler: `HttpGetStringAsync` indlejrer den fulde URL i sine exception-beskeder, som skrives til `LyricsFinder.*.error.log`. <span style="color:#0A6E85">**&#10004; Løst 2026-12-02.**</span> `Utility.RedactQuery()` erstatter værdien af `apikey`, `token`, `tokenid` og `uid` med `***` i alle fejl- og timeout-beskeder fra HTTP-laget (2026-11-29). De sidste to huller lukket 2026-12-02: en MCWS-URL der ikke kan bygges, og et MCWS-svar der ikke kan læses som XML — det citeres nu med højst 500 tegn og maskeret token. Selve token'et i URL'en er uændret, det kræver MCWS. |
| **`Assembly.LoadFrom` på alle `*.dll`** | Enhver DLL lagt i programmappen bliver indlæst og instantieret. Mappen er `Program Files` (adminrettigheder krævet), så det er ikke en akut sårbarhed, men der er ingen strong-name- eller signaturvalidering af "plugins". |
| **`.snk`-filer i repoet** | Strong-name-nøglerne er committet. Strong naming er ikke en sikkerhedsgrænse, men enhver kan nu signere assemblies med samme identitet. |
| **XXE** | Håndteret korrekt — `XmlResolver = null` er sat konsekvent i `McMplResponse`, `McPlayListsResponse` og `LyricsFinderDataType`. |
| **HTML-scraping** | AZLyrics/Lololyrics parser fremmed HTML med HtmlAgilityPack og lægger resultatet i en `DataGridView`. Ingen HTML-rendering af indholdet, så XSS-risikoen er lav. |

### 5.11 Byggeopsætning

* **Hardkodede Visual Studio-stier.** `BuildRelease.subroutine.cmd:17-18` leder kun i
  `D:\Program Files [(x86)]\Microsoft Visual Studio\{2017,2019,2022,2026}\Community\…`.
  Scriptet virker ikke på en maskine hvor VS ligger på C:, eller med Professional/Enterprise.
  Brug `vswhere.exe`.
* **`del /s /q "$(TargetDir)*.*"` som pre-build** i Core, Exe og Plugin, kombineret med
  post-build-`xcopy`-kæder der kopierer på tværs af projektmapper og ind i
  `Installation\Build\{Plugin,Standalone,LyricServices}`. `LyricsFinderCore` **tømmer**
  `Build\LyricServices` i sin post-build. Det hele afhænger af build-rækkefølgen i
  `.sln`-filens `ProjectDependencies` og er ikke inkrementelt-sikkert eller parallelbygge-sikkert.
* **Binding redirects passer ikke til pakkeversionerne.** `LyricsFinderCore/App.config`
  redirect'er `Newtonsoft.Json` til `12.0.0.0`, mens `packages.config` har 13.0.4
  (assembly-version `13.0.0.0`). Tilsvarende for `System.Buffers` (`4.0.3.0` vs. pakke 4.6.1)
  og `System.Numerics.Vectors`. Kan give `FileLoadException` ved runtime.
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-01.**</span> `Newtonsoft.Json` redirect'er nu til `13.0.0.0`,
  `System.Buffers`/`System.Numerics.Vectors` er fjernet i Core og Exe, og `System.Collections.Immutable`
  er hævet til `11.0.0.0` i testprojektet og service-konfigurationerne. *Præcisering:* "kan give
  `FileLoadException`" var overdrevet — redirects matchede ingen refereret assembly-version og havde
  derfor ingen virkning.
* **Rettet 2026-11-08.** `LyricServices\PostBuild.cmd` får nu buildet til at fejle, når en kildefil mangler eller `xcopy` fejler. `MediaCenter.sln` er erstattet af `Visualizations.sln`. **Afløst 2026-11-29:** `PostBuild.cmd` er fjernet; `LyricsFinderCore`'s post-build-event lægger nu de fælles filer i `Installation\Build\LyricServices`, så hver fil har én skriver.
* **Ingen CI.** `.github/` indeholder kun `ISSUE_TEMPLATE` og `dependabot.yml`. Ingen workflows. Hermetiske tests
  er forudsætningen; planen står i §6.2.
* **Versionsinkonsistens.** `SharedAssemblyInfo.cs` = 1.3.7.0; `Setup.iss` `AppVersion` og
  registry-`Version` = hardkodet 1.0.0; `ReleaseNotes.html` topper ved v1.3.1; seneste commit
  hedder "Starting v1.4.0 changes".
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-02.**</span> Setup læser version og copyright fra den byggede `LyricsFinderCore.dll`, og `ReleaseNotes.html` er ført op til 1.4.0.
* **`Setup.iss`: `IsMc32()` kan aldrig returnere `true`.** `McVersion` sættes til
  `Copy(McInstVersions[Idx], 1, 2)` — kun de to versionscifre, fx `"34"` — men `IsMc32`
  tester `Pos('32-bit', McVersion)`. En 32-bit MC-installation får derfor 64-bit `RegAsm`
  og `HKLM64`-nøgler. Vælger brugeren desuden kun `standalone`-komponenten, springes
  version-siden over, og `NextButtonClick` sætter aldrig `InstallDir`.
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-02.**</span> `IsMc32` bruger nu den valgte installations arkitektur (`McInstIs64`). `InstallDir`-problemet forsvandt 2026-12-03, da plug-in og standalone fik hver sin setup.
* **`BuildAndInstallLyricsFinder.cmd`**: `:wait / if exist %_out_file% goto :wait` løkker
  så længe filen **findes** — logikken ser omvendt ud i forhold til kommentaren
  "Waiting for the build completion".
  *Præcisering 2026-12-04:* logikken er rigtig. `BuildRelease.subroutine.cmd` opretter `BuildRelease.txt` ved start og sletter den, når buildet er færdigt, så løkken skal netop vente, så længe filen findes. Ikke en fejl.

### 5.12 Øvrige code smells

* **`LyricsFinderCore` er en god monolit-kandidat til opdeling**: `LyricsFinderCore.cs` (1369
  linjer) + `.Private.cs` (1296) + `.Process.cs` (486) i én partial klasse, der blander UI,
  MCWS-orkestrering, filsystem og forretningslogik. Det er den primære grund til at der
  ikke findes unit-tests for kernen (§6.2).
* **`StackTrace` i en property-getter.** `LyricsFinderCoreConfigurationSectionHandler.Instance`
  laver `new StackTrace()` og `GetFrame(1).GetMethod().Name` ved **hvert** opslag, for at
  udlede hvem der kalder. Dyrt, og fejlbehæftet så snart JIT'en inliner.
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-01.**</span> Fjernet sammen med `IsUsed` og `CheckUse`:
  den eneste kalder er `LocalAppDataFile`, intet læste `IsUsed`, og `CheckUse` var tom.
* **`Utility.GetLinkerTime`** læser PE-headerens tidsstempel. Med deterministiske builds
  (`<Deterministic>true</Deterministic>` i `McWsProxy`; Roslyn-default) er feltet en hash,
  ikke en dato — funktionen giver meningsløse "build-tidspunkter".
  <span style="color:#0A6E85">**&#10004; Lukket uden ændring 2026-12-04.**</span> *Præcisering:* deterministiske builds er kun standard i projekter i SDK-format. Core og Exe er klassiske csproj'er uden `<Deterministic>`, og deres tidsstempler er kontrolleret som rigtige byggetider. Det bliver først et problem ved en overgang til SDK-format.
* **`RandomizedDelayAsync`** laver `new Random()` pr. kald. På .NET Framework seedes den fra
  systemuret, så samtidige kald inden for samme tick får **identisk** forsinkelse — hvilket
  ophæver formålet (at sprede requests ud for ikke at blive rate-limited).
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-01.**</span> Én delt, låst `Random` via den nye
  `AsyncUtility.GetRandomizedDelay`, dækket af tests. En negativ forsinkelse betyder nu ingen forsinkelse.
* **`AbstractLyricService._semaphoreSlim` er `static`.** Alle tællere for **alle** services
  serialiseres gennem én global semafor, selvom låsen kun beskytter instans-felter.
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-01.**</span> Hver instans har sin egen almindelige `lock`;
  der awaites ikke mens den holdes, og metoderne beholder deres `Task`-signaturer.
* **`AbstractLyricService.ProcessAsyncWrapper`** kalder `ret.LyricResult` uden null-tjek —
  en override der returnerer `null` giver NRE.
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-01.**</span> En vagt kaster nu en `InvalidOperationException`
  der navngiver tjenesten. Ingen nuværende tjeneste returnerer `null`.
* **`InitLocalDataAsync`**: `Path.Combine(DataDirectory, dataFile + ".tmp")` hvor `dataFile`
  allerede er en absolut sti. Det virker (Combine ignorerer første argument når det andet er
  rooted), men det er utilsigtet og forvirrende.
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-01.**</span> Filnavnet bygges nu uden `Path.Combine`; samme fil, samme navn.
* **Dødt kode.** `LyricServices.Old/` (ApiseedsService, LyricWikiService) er ikke i nogen
  solution. `McPlayControlForm.cs` (411 linjer) ligger i Core-mappen men står **ikke** i
  `LyricsFinderCore.csproj` og kompileres derfor ikke. `MjpCreator` er sat ud af drift.
  `Serialize.cs` bærer kommentaren "Not used in this solution version", men er faktisk
  central.
* **Genererede filer i kildetræet.** `MessageInspection.dll/.pdb/.xml`,
  `*.GeneratedMSBuildEditorConfig.editorconfig`, `*.CodeAnalysisLog.xml` ligger side om side
  med kildekoden i hver service-mappe (kopieret dertil af `PostBuild.cmd`, som er fjernet 2026-11-29). De er ikke
  git-trackede, men støjer i mappelistningen.
* **Undtagelsesdisciplin.** ~50 forekomster af `throw new Exception(...)` — svært at
  fange selektivt. Der findes til gengæld et gennemarbejdet
  `LyricServiceExceptions.cs`-hierarki, som bare ikke bruges konsekvent.
* **95 `async void`-metoder.** Næsten alle er WinForms-event-handlere (konventionelt), men
  `LyricsFinderExe/Program.cs` installerer **hverken** `Application.ThreadException` eller
  `AppDomain.UnhandledException`. En undtagelse der slipper ud af en `async void`-handler
  lukker programmet uden log.
  <span style="color:#0A6E85">**&#10004; Rettet 2026-12-01.**</span> *Præcisering:* handlerne fandtes — de blev
  installeret i `LyricsFinderCore`'s konstruktør, ikke i `Program.cs`. Det egentlige problem var at de
  blev tilføjet pr. instans og aldrig fjernet, også i Visual Studio-designeren, og at `ThreadException`
  blokerede UI-tråden på en fejlhandler der selv skulle bruge den, så dialogen først kom efter et
  sekunds timeout. Nu registreres de statisk én gang pr. proces og springes over i designeren;
  `ThreadException` awaiter, `UnhandledException` logger synkront og viser en enkel `MessageBox`, og
  fejlede fire-and-forget-tasks logges via `TaskScheduler.UnobservedTaskException`.

---

## 6. Testhuller

> **Opdatering 2026-11-08.** `Tests/LyricsFinder.Tests` er kommet til med 16 hermetiske tests af dele af `Utility` og `AsyncUtility`. Resten af dette afsnit handler om live-testene i service-projekterne.

Der findes i alt **28 `[TestMethod]`** — alle i de 6 lyric-service-projekter, og alle er
**integrationstests mod live tredjeparts-websites**:

| Projekt | Tests |
|---|---|
| Lololyrics | 10 |
| CajunLyrics | 8 |
| AZLyrics | 4 |
| ChartLyrics / MusiXmatch / Stands4 | 2 hver |

De har tre hårde afhængigheder ud af processen:

1. **Netværk + tredjepartstjenester.** Testene slår hardkodede sange op
   ("Bruce Daigrepont – La Jalouserie") og fejler når en side ændrer markup, er nede, eller
   rate-limiter. AZLyrics-konfigurationen advarer selv om at automatisk søgning kan give
   IP-ban.
2. **Brugerens rigtige datafil.** `[TestInitialize]` kalder
   `LyricsFinderDataType.GetLyricService<T>()`, som læser
   `%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`. Testene kan derfor **ikke** køre
   på en ren maskine eller i CI, og de er afhængige af at brugeren har konfigureret rigtige
   API-tokens (Stands4, MusiXmatch).
3. **Test-kode i produktions-assembly.** MSTest-referencerne ligger i selve
   service-dll'erne, som derfor shipper med hele testinfrastrukturen. Post-build-scriptet
   fjerner `Microsoft.VisualStudio.TestPlatform*` manuelt.

### 6.1 Helt utestet

| Område | Kommentar |
|---|---|
| `SharedComponents.Utility` | ~30 rene strengfunktioner (`ToSentenceCase`, `ToTitleCase`, `RemoveParenthesizedText`, `ToNormalizedLineEndings`, `TrimStringLines`) — trivielle at teste, og der er kendte kanttilfælde (`ToTitleCase` indekserer `lines[i][0]` og `CapitalizeWordTitle` kaster på ord med mellemrum). |
| `Serialize` / `LyricsFinderDataType` | Round-trip, v1.1→v1.2-migreringen (`<Service>` → `<LyricService>`), `IsChanged`-semantik. |
| `McWsProxy` | `CreateRequestUrl` pr. kommando — netop her hvor encoding-fejlen sidder. Kan testes helt uden netværk. |
| `LyricSearch` | Orkestreringen (parallel vs. seriel, first-hit, tællertilbageføring) med fake-services. Ingen netværk nødvendig. |
| `AbstractLyricService` | Kvotehåndtering, retry-uden-parenteser, duplikatfiltrering i `AddFoundLyric`. |
| `LyricsFinderCore` | Ingen — og koden er ikke struktureret til det. |
| `Installation` / `Setup.iss` | Ingen. |

> **Anbefalet rækkefølge** ligger nu i §6.2, sammen med resten af det planlagte testarbejde.

### 6.2 Et udbygget test-regime

*Dette er det ene sted hvor det planlagte testarbejde beskrives. §6.1 registrerer hvad der er
utestet; alt nedenfor er hvad der skal gøres ved det. Øvrige afsnit henviser hertil frem for at
gentage det.*

**Rækkefølgen at bygge det i.** (1) Et separat `*.Tests`-projekt pr. lag, så MSTest ryger ud af
produktions-assemblies — det fjerner samtidig den transitive hale beskrevet i §3.1.
(2) Rene enhedstests af `Utility`, `McRestService.CreateRequestUrl` og `Serialize` — hurtige,
hermetiske, og de dækker to af de mistænkte fejl i §5. (3) `LyricSearch` med in-memory-fakes.
(4) De eksisterende netværkstests gjort passive, se nedenfor. (5) CI, når (1)–(4) er på plads.

**Offline-fixtures.** De tre afhængigheder ud af processen ovenfor stammer alle fra én manglende
brik: intet kan levere en lyric-tjenestes svar undtagen tjenesten selv. Løsningen er en fake
`HttpMessageHandler` injiceret i `AbstractLyricService`, som returnerer gemte
HTML/JSON-fixtures i stedet for at kalde netværket. `HttpMessageHandler` er en BCL-type, så det
kræver ingen ny NuGet-pakke.

Det gør parser-testene hermetiske og hurtige, og det gør "en lyric-side har ændret markup" til
en fejlende *parser*-test i stedet for den nuværende fejl, hvor netværksproblemer og en kodefejl
ikke kan skelnes fra hinanden.

**At optage fixtures er browser-arbejde.** For hver tjeneste: åbn en rigtig resultatside, gem
det præcise response-body i `Tests/Fixtures/<Service>/<artist>-<title>.html`, og notér kilde-URL
og optagelsesdato ved siden af. Filerne rådner, og en forældet fixture, der stille er uenig med
den live side, er værre end slet ingen fixture.

**Brug samme gennemgang til at afgøre den åbne `CA1309`-klynge.** Analysatorerne markerer 31
steder med "use ordinal string comparison", og de deler sig i tre — kun den første gruppe er et
browser-spørgsmål:

| Hvor | Steder | Sådan afgøres det |
|---|---:|---|
| Lyric-service-parsere — `Stands4Service` 6, `AZLyricsService` 2, `LololyricsService` 1 | 9 | Ud fra optaget markup: versalisering, hårde mellemrum, tankestreger og accenttegn i kunstnernavne ændrer alle svaret |
| `McWsProxy`-responsparsning — `McPlayListsResponse` 4, `McResponse`, `McResponseDescendents`, `McMplItem` | 7 | MCWS-feltnavne er maskingenereret ASCII; ordinal er næsten sikkert korrekt |
| `LyricsFinderCore`-interne — `DisplayProperty` 6, `LyricsFinderDataType` 2, `LyricServiceForm` 2, fem øvrige | 15 | Interne nøgler og enum-navne — kan afgøres ved at læse koden, ingen optagelse nødvendig |

Den hardkodede testsang indeholder allerede en tankestreg ("Bruce Daigrepont – La Jalouserie") —
præcis den slags tegn der får en kultur-følsom sammenligning til at afvige fra en ordinal. De ni
parser-steder bør afgøres ud fra rigtige bytes frem for ud fra kaldstederne.

**Gør live-testene passive.** De 28 eksisterende tests bliver — kun de fanger at en lyric-side
ændrer markup, hvilket er netop hvad fixtures ikke kan. Men de skal holde op med at køre ved et
uheld, og de skal startes bevidst fra Visual Studio. Markér dem og udelad dem som standard:

```csharp
[TestClass]
[TestCategory("Live")]          // på klassen, så alle dens tests arver den
public class UnitTest { … }
```

```xml
<!-- LyricsFinder.runsettings — vælges én gang via Test > Konfigurer kørselsindstillinger -->
<RunSettings>
  <RunConfiguration>
    <TestCaseFilter>TestCategory!=Live</TestCaseFilter>
  </RunConfiguration>
</RunSettings>
```

Test Explorers **Kør alle** springer dem så over. At køre dem bliver en bevidst handling:
gruppér efter **Traits**, vælg `Live`, Kør. `vstest.console.exe` tager samme filter som
`/TestCaseFilter:"TestCategory!=Live"`. `[Ignore]` ville også gøre dem grå, men den kan ikke
ophæves uden at rette i koden, så den er forkert værktøj til tests der skal kunne køres efter
behov.

**Afhængighed 2 ovenfor forsvinder i samme ombæring.** `[TestInitialize]` læser brugerens
rigtige `%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`. Peg den mod en indtjekket
fixture-datafil, og testene kræver ikke længere en konfigureret maskine eller rigtige API-tokens.

**CI bliver muligt når ovenstående er på plads.** `.github/` indeholder i dag kun `ISSUE_TEMPLATE` og `dependabot.yml` og ingen workflows (§5.11). En Windows-runner der bygger solutionen ved hvert
push ville stoppe compile-brud allerede ved committet, og den kører på GitHubs maskine, så den
rører aldrig de lokale `Build\`-, `Output\`- eller `Release\`-mapper. Kun de hermetiske tests
hører til dér — `Live`-kategorien forbliver udeladt.


---

## 7. Build-, test- og køre-kommandoer

### 7.1 Forudsætninger

* Windows, Visual Studio 2022 eller nyere med workloaden **.NET desktop development**
  (klassiske csproj'er + WinForms-designer). `dotnet build` alene er **ikke** nok.
* .NET Framework 4.8 Developer Pack.
* JRiver Media Center installeret — `LyricsFinderPlugin` har en `COMReference` til MC's
  type-library og kan ikke bygges uden.
* Administrator er ikke nødvendig for at bygge. Plug-in'et registreres af `LyricsFinderPluginSetup.exe` via `.cmd`-filerne i
  `Installation`.

### 7.2 Restore og build

NuGet-restore skal ske med `nuget.exe`/`msbuild -t:Restore`, ikke `dotnet restore`
(`packages.config`-format):

```powershell
# fra repo-roden
nuget restore LyricsFinder.sln
msbuild LyricsFinder.sln -p:Configuration=Debug   -p:Platform="Any CPU"
msbuild LyricsFinder.sln -p:Configuration=Release -p:Platform="Any CPU"
```

Find `msbuild` uden at hardkode stien:

```powershell
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" `
        -latest -requires Microsoft.Component.MSBuild -property installationPath
& "$vs\MSBuild\Current\Bin\MSBuild.exe" LyricsFinder.sln -p:Configuration=Release
```

Projektets eget script (kræver at VS ligger på `D:\`, se §5.11):

```
LyricsFinder\Installation\BuildRelease.cmd              # elevated clean+release-build
LyricsFinder\Installation\BuildAndInstallLyricsFinder.cmd   # build, derefter de to setups i Output
```

Bemærk at `BuildRelease.subroutine.cmd` kører `-t:Clean,Build` og at flere projekter har
`del /s /q "$(TargetDir)*.*"` som pre-build — build er destruktivt over for output-mapper.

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

Eller via Test Explorer i Visual Studio. Husk forudsætningerne fra §6: netværk, en
eksisterende `%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml`, og gyldige tokens
for Stands4 og MusiXmatch. Tests i CI vil fejle.

Det er live-integrationstestene. §6.2 foreslår at markere dem `[TestCategory("Live")]` og
udelade dem som standard, så de kun kører når de startes bevidst fra Test Explorer.

De hermetiske tests i `LyricsFinder.Tests` kræver hverken netværk eller tokens. Kør dem i Test Explorer ved at højreklikke på noden `LyricsFinder.Tests` og vælge `Run`. `Run All` ville også starte live-testene.

### 7.4 Kørsel

**Stand-alone:**

```
LyricsFinder\LyricsFinderExe\bin\Debug\LyricsFinderExe.exe
```

Første start viser `OptionForm`, hvor MCWS-URL, Access Key, brugernavn og password skal
udfyldes. Access Key findes i Media Center under *Tools → Options → Media Network*.

**Som MC plug-in:** kræver COM-registrering og en registry-nøgle under
`HKLM\SOFTWARE\J. River\Media Center <version>\Plugins\Interface\LyricsFinder` — brug
installeren (`Installation\Output\LyricsFinderPluginSetup.exe`) frem for at gøre det i hånden.

### 7.5 Logs og data

```
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.xml                    # al brugerdata
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.Standalone.log         # info
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.Standalone.error.log   # warn+
%MYDOCUMENTS%\LyricsFinder\LyricsFinder.Plugin[.error].log
```

`%MYDOCUMENTS%` er brugerens rigtige Documents-mappe, også når den er flyttet. Options viser de faktiske stier.

Slet `LyricsFinder.xml` for at nulstille til fabriksindstillinger (services genskabes fra
`App.config`-seeds ved næste start).

---

## 8. Hvis jeg skulle prioritere

1. **URL-encoding i `McRestService`** (§5.4) — lille rettelse, direkte brugersynlig fejl.
   <span style="color:#0A6E85">**&#10004; Løst 2026-08-26.**</span>
2. **Cache `XmlSerializer`-instanserne** (§5.1) og fjern `Load`+`Save` pr. sang fra
   `LyricSearch`'s `finally` — det er både lækagen og det største performance-problem.
   <span style="color:#0A6E85">**&#10004; Løst 2026-08-26.**</span> Cachen er på plads, og `Load` pr. sang er fjernet 2026-11-30, se §9.1.
3. **Verificér tællerlogikken** i `LyricSearch.SearchAsync` (§5.2).
   <span style="color:#0A6E85">**&#10004; Løst 2026-11-30.**</span>
4. **Én statisk `HttpClient`** med `HttpRequestMessage`-baseret auth i stedet for at
   genskabe klienten (§5.3). Før samtidig `CancellationToken` hele vejen ned gennem
   `HttpGetStringAsync` og `McWsProxy` (§5.7) — det er den samme ombygning, fordi
   `GetStringAsync` på net48 ikke har nogen token-overload.
   <span style="color:#0A6E85">**&#10004; Løst 2026-11-29.**</span>
5. **Flyt flerlinjede indstillinger ud af XML-attributter** (§5.8) og reparér de tre
   `App.config`-filer hvis linjeskift allerede er fladet ud.
   <span style="color:#0A6E85">**&#10004; Løst 2026-08-26.**</span> Begge former læses nu; Stands4 kører elementformen. Attributnormalisering er tabsgivende
   ved hver eneste læsning, og `CreditTextFormat` ender i hver gemt sangtekst.
6. **`ConcurrentQueue` + eksplicit UI-marshalling** i søge-workerne (§5.5), så koden ikke
   afhænger af en usynlig kontrakt.
7. **Ryd op i build**: `vswhere` i stedet for `D:\`-stier, ret binding redirects, slet
   `LyricServices.Old` og `McPlayControlForm.cs`.
8. **Byg test-regimet i §6.2** — separate testprojekter, offline-fixtures, live-testene gjort
   passive, derefter CI. En round-trip-test af flerlinjet tekst gennem `App.config` → datafil →
   `App.config` ville have fanget §5.8, og der findes stadig intet sikkerhedsnet at refaktorere
   med.

---

## 9. Udestående

Status pr. 2026-12-02. §5.1, §5.2, §5.3, §5.4, §5.7, §5.8 og §5.9 er rettet og testet mod en kørende Media Center, og §5.6 er rettet og dækket af enhedstests. §9.1, §9.4, §9.5, §9.8 og §9.9 er også løst, kodedelen af §9.7 er på plads, og flere punkter i §5.10–§5.12 er rettet, se §9.6.
Herunder står det der er tilbage, inklusive tre forhold der først dukkede op under rettearbejdet.

### 9.1 Tællerne vedligeholdes skævt i `LyricSearch` (medium, ny)

> <span style="color:#0A6E85">**&#10004; Løst 2026-11-30.**</span> Alle tre punkter. `Load` pr. sang er fjernet, og `SaveAsync()` kaldes nu på den levende model, som er den tællerne lægges på; datafilen er ca. 10 KB, så en gemning pr. sang koster intet. Klonens totaler nulstilles før `ProcessAsyncWrapper` startes, så kapløbet er væk. Røgtestet 2026-11-30.
>
> Præcisering til tredje punkt: klonens `...Today`-værdier ignoreres *ikke* — Stands4's kvotetjek regner på `RequestCountToday` i klonen (`Stands4Service.cs:310`). De bevares derfor med vilje, og en kommentar i koden siger det nu.

Tre selvstændige problemer i det samme stykke kode, alle omkring `RequestCountToday` /
`RequestCountTotal`:

* **Nulstillingen kapløber med det arbejde den skal gå forud for.** `LyricSearch.cs:70-72` starter
  `ProcessAsyncWrapper` og kalder *derefter* `serviceClone.ResetTotalCountersAsync()`. Klonens
  totaler er ment som en delta for netop denne sang, men klonen er allerede i gang.
  `IncrementRequestCountersAsync` ligger i `finally`'en i `HttpGetStringAsync`
  (`AbstractLyricService.cs:471`), og `RandomizedDelayAsync` kører først, så nulstillingen vinder
  næsten altid — men med `DelayMilliSecondsBetweenSearches` på 0 og et hurtigt svar kan en optælling
  blive nulstillet væk. Rettelsen er at nulstille *før* tasken startes, eller at klone med
  nulstillede tællere.
* **Gemningen pr. sang er en garanteret no-op.** Præcisering af §5.2: forøgelserne lander på
  objekter fra den *oprindelige* instans, mens `SaveAsync()` kaldes på den nyindlæste
  (`LyricSearch.cs:128` og `:150`). Den nyindlæste er uændret siden `Load`, så `IsChanged` er falsk
  og `if (IsChanged && IsSaveOk)` springer skrivningen over. Tællerne går *ikke* tabt — de bliver
  siddende i Core'ens levende model og skrives af et af de øvrige `SaveAsync()`-kald — men denne ene
  koster en fuld XML-læsning pr. sang uden nogensinde at skrive noget.
* **Halvt nulstillet klon.** `ResetTotalCountersAsync` nulstiller kun totalerne. Klonens
  `...Today`-værdier kopieres med fra originalen og ignoreres derefter.

### 9.2 Tre uafhængige regler for daglig nulstilling (lav, ny)

| Sted | Betingelse | Hvornår |
|---|---|---|
| `AbstractLyricService.cs:661` | `LastRequest.Date < Now.Date` | kun ved opstart |
| `LyricsFinderCore.cs:897` | `Now.Date > MainData.LastMcStatusCheck.Date` | på MC-status-timeren |
| `Stands4Service.cs:300` | `QuotaResetTime` i UTC | ved hvert kvotetjek |

De kan nulstille i vilkårlig rækkefølge og på forskellige tidspunkter. Vil man kunne stole på
`RequestCountToday`, bør der være én regel.

### 9.3 `DailyQuota` seedes aldrig fra `App.config` (lav, ny)

`Stands4Service.RefreshServiceSettingsAsync` læser `QuotaResetTimeZone` og `QuotaResetTime`, men
ikke `DailyQuota`. Indstillingen når derfor aldrig frem til propertyen. Effekten er lav i dag, fordi
kvoteberegningen er slået fra med vilje (`ret = false;` med kommentar i `Stands4Service.cs:309-312`
— tjenesten får lov at melde selv), men `DailyQuota`-kolonnen i service-formularen viser værdien.

> **Præcisering 2026-08-27.** Konsekvensen er mindre end teksten antyder: propertyen
> XML-serialiseres sammen med tjenesten og står derfor i datafilen, uafhængigt af `App.config`.
> Beregningen i `IsQuotaExceededAsync` har altså en værdi at regne på — det er kun
> `App.config`-vejen der ikke virker. Se §9.7.

### 9.4 `IsConfigurationFileUsed` er `static` (lav, ny)

> <span style="color:#0A6E85">**&#10004; Løst 2026-12-01.**</span> Flaget er nu en instans-property, så hver tjeneste har sit eget. Det er stadig `[XmlIgnore]`, så datafilen er uændret.

`AbstractLyricService.cs:98` erklærer den `public static bool`, men den tildeles pr. instans i
`RefreshServiceSettingsAsync` (`:632`) og læses som instanstilstand på `:639` og i
`Stands4Service.cs:417` efter `base`-kaldet. Alle tjenester deler altså ét flag. Det virker kun
fordi `InitLyricServicesAsync` (`LyricsFinderCore.Private.cs:452-457`) gennemløber dem sekventielt
og hver override læser flaget umiddelbart efter.

### 9.5 Rå interpolation lever stadig i lyric-tjenesterne (medium)

> <span style="color:#0A6E85">**&#10004; Løst 2026-12-02.**</span> Den nye `Utility.BuildRequestUri(baseUrl, (navn, værdi)…)` bygger hele request-URL'en og URL-encoder hvert navn og hver værdi; værdier formateres med `InvariantCulture`, og en `null`-værdi udelades. Alle fem tjenester der selv bygger URL'er bruger den, og doc-kommentaren på `AbstractLyricService.HttpGetStringAsync` peger nye tjenester derhen. Dækket af tests i `UtilityTests`.
>
> Præcisering: det var fem tjenester, ikke fire. `AZLyricsService` satte `ub.Query = $"q={…}"`, og `UriBuilder.Query` escaper hverken `&` eller `#` — "Simon & Garfunkel" blev søgt som "Simon ".

§5.4 rettede `McRestService.CreateRequestUrl`, men de fire tjenester der selv bygger URL'er —
`CajunLyricsService`, `LololyricsService`, `MusiXmatchService` og `Stands4Service` — interpolerer
stadig artist, album og titel direkte ind i query-strengen. `UrlEncoded()` findes nu i
`SharedComponents/Utility/Utility.cs` og kan bruges direkte.

### 9.6 Stadig åbne fra afsnit 5 og 6

| Punkt | Emne | Bemærkning |
|---|---|---|
| §5.5 | Trådmodellen holder ved et tilfælde | Risikoen viste sig i den parallelle søgning og er rettet dér 2026-12-04. Køen og grid-adgangen løst 2026-12-19 |
| §5.10 | Sikkerhed | Tokens i logfiler er løst 2026-12-02. Password og tokens ligger stadig i klartekst i datafilen |
| §5.11 | Byggeopsætning | Testpakkerne og `MediaCenter.sln` ryddet op 2026-11-08, binding redirects rettet 2026-12-01, `Setup.iss`-punkterne rettet 2026-12-02/03. CI og byggescripts står |
| §5.12 | Øvrige code smells | Rettet 2026-12-01: `StackTrace`-getteren, `Random` pr. kald, den statiske semafor, null-tjekket i `ProcessAsyncWrapper`, `Path.Combine` og exception-handlerne; `GetLinkerTime` lukket uden ændring 2026-12-04. Opdeling af Core, dødt kode, genererede filer og undtagelsesdisciplin står |
| §6 | Testhuller | `LyricsFinder.Tests` dækker nu dele af `Utility` og `AsyncUtility`. `Serialize` og `CreateRequestUrl` har stadig intet sikkerhedsnet. Planen er samlet i §6.2 |

### 9.7 STANDS4 ligger bag en AWS WAF-challenge — appen får 202 og tom body (høj, ny)

> <span style="color:#0A6E85">**&#10004; Kodedelen løst 2026-12-02.**</span> `Utility.HttpGetAsync` genkender nu en bot-challenge før statustjekket — headeren `x-amzn-waf-action` (AWS WAF), `cf-mitigated: challenge` (Cloudflare) eller et tomt 202-svar — og kaster den nye `HttpBotChallengeException`. `AbstractLyricService.HttpGetStringAsync` gør den til en `LyricServiceBlockedException` med en læsbar besked og slår klonen fra, så søgningen suspenderer tjenesten for resten af sessionen. Det gælder alle tjenester uden egen kode. Dækket af tests i `HttpCancellationTests`.
>
> Suspensionens årsag er samtidig blevet den inderste lyric-service-fejl i kæden i stedet for tjenesternes "process failed for …"-indpakning — det gælder også kvotefejl.
>
> Selve blokeringen er uændret: den kan kun STANDS4 fjerne. Henvendelsen er sendt, og svaret afventes.

Fundet 2026-08-27 under røgtesten af §5.6, på "Enya — Shepherd Moons — Angeles". Symptomet var
`ArgumentNullException: Value cannot be null. Parameter name: xml` fra `Serialize.cs:232` via
`Stands4Service.cs:356`, og hele "Search all" blev afbrudt.

**Den bagvedliggende årsag er bekræftet ved at kalde appens eget HTTP-lag** (`Utility.dll` kørt via
LPRun, altså samme statiske `HttpClient`, samme headere, samme `AutomaticDecompression`):

```
status = 202
x-amzn-waf-action: challenge
Server: awselb/2.0
Content-Type: text/html; charset=UTF-8
```

Bodyen er en AWS WAF JavaScript-challenge — *"In order to continue, we need to verify that you're
not a robot. This requires JavaScript."* En browser løser den og får en `aws-waf-token`-cookie;
`HttpClient` kan ikke. Uden en `Accept: text/html`-header svarer WAF'en 202 med **tom** body, og det
er den tomme streng der ender i `XmlDeserializeFromString`.

**Det er ikke det jeg først skrev.** Hverken kvoten, belastning, søgeordet, credentials, URL-bygningen
eller compression forklarer det. Målingerne:

| Klient | Resultat |
|---|---|
| Firefox | 200, 11.988 bytes XML — første træffer er netop Enya – Angeles |
| Python `urllib`, appens IE11-User-Agent | 200, `Content-Encoding: gzip`, 1.269 bytes |
| .NET `HttpClient`, appens egen kode | **202**, 0 bytes — to gange i træk |
| .NET `HttpClient`, Firefox-UA, TLS 1.2 pinnet, uden User-Agent, med/uden `Accept-Encoding` | **202**, 0 bytes i alle varianter |
| .NET `HttpClient` + `Accept: text/html,…` | **202**, 1.979 bytes: selve challenge-siden |

Ingen kombination af headere flytter noget. Forskellen ligger under HTTP-laget — sandsynligvis
TLS-fingeraftrykket, hvor .NET Frameworks SChannel adskiller sig fra browserens NSS og Pythons
OpenSSL. WAF-reglen ser desuden ud til at være omdømme- eller rate-baseret, hvilket forklarer at
Python slap igennem tidligere på aftenen fra samme IP.

**Konsekvensen er at tjenesten ikke kan levere noget.** Hver forespørgsel bliver mødt af
challengen, så ingen søgning når frem til API'et. Datafilens tællere ville kunne vise hvor længe det
har stået på, men de indgår ikke som dokumentation her: de er hverken korrekte (§9.1, §9.2) eller
stabile — de nulstilles når datafilen genskabes.

**To fejl i vores egen kode, som challengen blot afslørede:**

* **Et tomt svar væltede hele kørslen.** Rettet 2026-08-27: en vagt i `Stands4Service.ProcessAsync`
  mellem kvotetjekket og deserialiseringen returnerer `this`, så nummeret ender som "Not found".
  `base.ProcessAsync` har allerede sat `LyricResult = NotFound`.
* **Statuskoden kastes væk.** `Utility.HttpGetStringAsync` bruger `HttpClient.GetStringAsync`, som
  kun kaster ved en *fejl*status. **202 er en succes-status**, så et challenge-svar er ikke til at
  skelne fra et tomt, gyldigt svar. Appen kan hverken logge, rapportere eller reagere på det.
  Ombygningen til `SendAsync(HttpRequestMessage, cancellationToken)` som §5.3 og §5.7 alligevel
  kræver ville give adgang til både status og headere — og dermed muligheden for at melde
  "tjenesten er blokeret af en bot-beskyttelse" i stedet for et tavst "Not found".
  *Status 2026-11-29:* ombygningen er lavet, så statuskoden findes nu i `Utility.HttpGetAsync`,
  men den føres endnu ikke op til tjenesterne; 202 passerer stadig som succes.

**Den egentlige løsning ligger uden for koden.** En JavaScript-challenge kan ikke løses fra en
`HttpClient`, og at genbruge en browsers `aws-waf-token` er både skrøbeligt og imod hensigten. En
betalt API-nøgle burde ikke rammes af en bot-regel beregnet på websidetrafik; det rigtige er at
kontakte STANDS4 og bede dem undtage `services/v2/`-endpointet fra WAF-reglen. Indtil da er
tjenesten reelt ude af drift, uanset hvad koden gør.

### 9.8 Fundet og rettet under røgtesten af §5.3 og §5.7 (2026-11-29)

* **Et tomt "No lyrics search filter" satte "Skip existing lyrics" ud af kraft.** `"".Split(',', ';')`
  giver `[""]`, og enhver tekst indeholder den tomme streng, så "Search all" søgte alle sange igen
  og overskrev eksisterende lyrics i grid'en. Fejlen var gammel, men skjult af et filter med indhold;
  den viste sig da datafilen blev genskabt. Rettet med `Utility.SplitToTrimmedList`, og
  `Utility.Contains` ignorerer nu tomme elementer. Listen bygges ved hver "Search all", så en ændring
  i Options virker uden genstart, og feltets hjælpetekst er skrevet om. Dækket af nye tests i
  `UtilityTests`.
* **En Musixmatch-fejlstatus blev til en `RuntimeBinderException`.** API'et svarer HTTP 200 og
  lægger den rigtige status i `message.header.status_code`; ved fejl er `body` et tomt array.
  `MusiXmatchService` læser nu status først: 404 er "ikke fundet", 401/402/403/429 slår tjenesten fra
  med en læsbar `LyricsQuotaExceededException`, og øvrige koder giver en `LyricServiceBaseException`.

### 9.9 En fraslået tjeneste er slået til igen efter genstart (lav, ny)

> <span style="color:#0A6E85">**&#10004; Løst 2026-11-30.**</span> **Opførslen er besluttet som ønsket for alle lyric-tjenester:** en tjeneste der slår sig selv fra, er kun fra i resten af sessionen og er aktiv igen efter genstart.
>
> Præcisering: opførslen holdt kun ved et tilfælde. `LyricSearch` satte `IsActive = false` på Core'ens levende tjeneste, og enhver senere gemning af den levende model — Save, lukning af LyricForm, service-formularen, ændret kolonnebredde — skrev den til filen. Nu sættes i stedet den nye `[XmlIgnore] SuspendedReason` (`IsSuspended` er afledt af den), og `ActiveLyricServices` udelukker suspenderede tjenester; `IsActive` er alene brugerens eget valg. Datafilens skema er uændret.
>
> Service-formularen viser en suspenderet tjeneste uden flueben og med grå tekst, med årsagen som tooltip; et flueben genoptager den med det samme. Røgtestet 2026-11-30.
>
> Tilbage står to småting: tjenesternes egne fejlbeskeder siger stadig "disabled", og en kvoteoverskridelse ved opstart (`RefreshServiceSettingsAsync`) slår stadig `IsActive` permanent fra — i dag uden praktisk betydning, fordi Stands4's kvoteberegning er slået fra.
>
> <span style="color:#0A6E85">**&#10004; Rettet 2026-12-02.**</span> Begge småting. Beskederne siger nu at tjenesten er suspenderet for resten af sessionen og kan genoptages i service-formularen. Kvotetjekket ved opstart er fjernet: det kastede også en undtagelse, der afbrød indlæsningen af de efterfølgende tjenester. Kvoten tjekkes allerede før hver request, så en opbrugt kvote meldes ved første søgning og suspenderer tjenesten dér.

Når en tjeneste slår sig selv fra — AZLyrics' IP-ban-side, Stands4's kvote, Musixmatch' fejlstatus —
sættes `IsActive = false` kun på objektet i hukommelsen. `LyricSearch` indlæser datafilen på ny i en
lokal variabel og gemmer den, så ændringen når aldrig filen; sandsynligvis samme årsag som §9.1.
Bekræftet i røgtesten 2026-11-29. At "Search all" stopper ved første tjenestefejl er derimod
besluttet at beholde.

### 9.10 Fundet og rettet til 1.4.0 (2026-12-03/04)

> <span style="color:#0A6E85">**&#10004; Løst 2026-12-04.**</span> Fejl og mangler der ikke stod i rapporten, men som blev fundet og rettet under arbejdet med 1.4.0.

* **Datafilen og logfilerne fulgte ikke en flyttet Documents-mappe.** Stierne var skrevet som
  `%USERPROFILE%\Documents\…`, og `%USERPROFILE%` flytter sig aldrig med. De bruger nu tokenen
  `%MYDOCUMENTS%`, som `Utility.ExpandPath` udvider til `Environment.GetFolderPath(MyDocuments)`, og
  log4net bruger `%envFolderPath{MyDocuments}`. Første start kopierer datafilerne fra den gamle mappe,
  hvis den nye er tom. Den kopiering er ikke testet, fordi ingen udviklingsmaskine har en flyttet
  Documents-mappe uden junction; release notes siger det. Options viser de faktiske stier og har en
  knap, der åbner mappen.
* **En søgning kunne fejle med "Collection was modified".** Se noten under §5.5.
* **Installeren er delt i to.** `Setup.iss` bygges to gange (`/DProduct=Plugin|Standalone`) til
  `LyricsFinderPluginSetup.exe` og `LyricsFinderStandaloneSetup.exe`, hver med sit eget AppId og sin
  egen post i Installed apps. Begge fjerner en installation fra den gamle samlede installer, og
  plug-in-setup'en beder brugeren lukke Media Center før installation og afinstallation, fordi MC
  holder plug-in-DLL'erne låst.
* **Standalone kunne startes flere gange.** To instanser overskrev hinandens `LyricsFinder.xml`. En
  navngiven mutex (`Local\`) tillader nu én pr. brugersession, og en ny start henter det åbne vindue frem.
* **Exe-filen havde intet ikon.** `LyricsFinderExe` manglede `ApplicationIcon`, så Windows viste sit
  standardikon. `Guitar.ico` bruges nu til exe-filen, vinduet, begge setups og Installed apps.
