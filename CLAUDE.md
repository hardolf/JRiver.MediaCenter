# Project instructions

## Technology
- Language: C#
- Platform: .NET 4.8
- New projects are SDK-style (`Microsoft.NET.Sdk`, `net48`)
- Nullable reference types: disabled
- Asynchronous code: use async/await throughout; avoid .Result and .Wait()
- Dependency injection: use constructor injection where appropriate
- Data access: Internet services, e.g. JSON / REST API
- Testing: MSTest

## Code principles
- Preserve the existing architecture and public APIs unless I explicitly request changes.
- Propose a plan first for changes spanning multiple projects or files.
- Prefer small, reversible changes.
- Use CancellationToken in I/O, database, and HTTP calls where appropriate.
- Do not log secrets, tokens, personal data, or connection strings.
- Do not introduce new NuGet packages without first explaining the need, license, and alternatives.
- Shared components (`SharedComponents\*`) are versioned with SemVer, independently of
  LyricsFinder's `SharedAssemblyInfo`:
  - `AssemblyVersion` is `major.minor.0.0` and changes only when the public API does, so
    callers need no rebinding for a patch. `AssemblyFileVersion` carries the full version.
  - Raise the version once per release, not per commit: major for a breaking API change,
    minor for an addition, patch for a fix.

## Quality
- Do not run a normal build or run tests unless I ask; the pre-build steps delete output folders, and the live tests in `Tests\LyricServices.LiveTests` require network and real API tokens. Bent runs all tests himself in Visual Studio, also the network-free ones.
- Exception - the compile-check below is pre-approved and may be run without asking, to verify that C# edits compile:

  ```
  MSBuild.exe LyricsFinder.sln -nologo -v:m -m -t:Build -p:Configuration=Debug -p:OutputPath=<scratchpad>\compilecheck\ -p:PreBuildEvent= -p:PostBuildEvent= -p:RegisterForComInterop=false
  ```

  The same command with `MCReporting.sln` in place of `LyricsFinder.sln` is pre-approved too
  (added 2026-12-10). Its own projects are SDK-style; the solution name is the only thing to change.

  Every switch is load-bearing, so run it verbatim and change nothing:
  - `OutputPath` into the scratchpad keeps `Build\`, `Output\` and `Release\` untouched, and
    neutralises the `del /s /q "$(TargetDir)*.*"` pre-build events because TargetDir derives from it.
  - Empty `PreBuildEvent`/`PostBuildEvent` also skip the Inno Setup packaging step.
  - `RegisterForComInterop=false` keeps the Windows registry untouched. Note it does not skip
    *un*registration: `MSB3392 - access denied` means a leftover
    `obj\**\*.UnmanagedRegistration.cache` from an earlier Visual Studio build is being cleaned up.
    That is expected, self-healing, and not a compile error; the next VS build restores the cache.
  - Call it `MSBuild.exe`, not `msbuild` - a directory named `MSBuild` sits next to the exe on PATH.
  - `dotnet build` cannot build this solution; the main projects are still old-style csproj.
  - A new SDK-style project needs one NuGet restore before the compile-check can build it.

  It only verifies compilation. Anything beyond it - a real build, packaging or tests - still needs my go-ahead.
- Inno Setup scripts (`*.iss`) may be compile-checked without asking, but only with a
  throw-away output name: `ISCC /O- /F"_compilecheck" /Q <script>.iss`. Plain `/O-` still
  deletes the existing `Output\<OutputBaseFilename>.exe` first, which twice wiped a freshly
  signed MCReporting build.
- Do not modify existing tests to hide a defect without explaining why.
- Add or update tests when behavior changes.
- Clearly report compilation errors, analyzer warnings, and uncertain assumptions.

## Workflow
- Before changing code: explain the reason, affected projects, and expected impact.
- List files that will change before major refactoring.
- Stop and ask before making decisions that affect the database schema, XML data file schema,
  public API contracts, authentication, deployment, or security.

## Subprojects

Each subproject has its own `CLAUDE.md` with its build, test, commit and file rules; read it
before working there, also when the change starts in `SharedComponents\`.

- `MCReporting\CLAUDE.md` - no Media Center data in git, ever; never edit Bent's own INI.
- `LyricsFinder\CLAUDE.md` - `docs\LyricsFinder-design.md` is the master; never quote the
  request/hit counters as evidence.
- `GitHubDownloads\CLAUDE.md` - Bent's download statistics; never released.
  Standing ok: when `GitHubDownloads/GitHubDownloads.xlsm` shows up in `git status` with only
  its data changed, Claude may commit it alone, staged by path with nothing else in the index,
  as `GitHubDownloads.xlsm data updated from GitHub`, and push it with other commits. A change
  to its VBA is always shown to Bent first.
- `Visualizations\CLAUDE.md` - Track Info pages; `Index.html` is a template, never edit
  `Generated.html`.
- `SharedComponents\CLAUDE.md` - McWsProxy is the only way to MCWS; a change here reaches
  every product.

Parked, in no solution: `LyricsFinder\LyricServices.Old\`, `C# Plugin Template\` and
`Lib\CSPlugin_Template\`. Leave them out of reviews, package updates and bulk changes.
