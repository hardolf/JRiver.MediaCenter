# LyricsFinder - project instructions

Applies to `LyricsFinder\`, `Tests\LyricsFinder.Tests\`, `Tests\LyricServices.LiveTests\`,
`Tests\LyricServices.Tests\` and `LyricsFinder.sln`. The root `CLAUDE.md` still applies;
this file adds what is true only here.

Decisions, plans and the version backlog live in `docs\LyricsFinder-design.md`, the master
since 2026-12-15. Read it before working on LyricsFinder.

## Layout

- `LyricsFinderCore\`, `LyricsFinderExe\`, `LyricsFinderPlugin\`, `LyricServices\` - the
  product. `LyricsFinderCore.dll` is strong-name signed.
- `LyricServices.Old\` - parked dead projects, in no solution. Leave them out of reviews,
  package updates and bulk changes; their stale `packages.config` files are expected.
- `Installation\` - `Setup.iss`, `BuildRelease.cmd`, `BuildSetups.cmd`. The installer packs
  from `Build\Plugin`, `Build\Standalone` and `Build\LyricServices`, filled by per-project
  post-build copies.
- `ReleaseNotes.html` - one line per user-visible change.

## Build and test

- Compile-check: the pre-approved command in the root `CLAUDE.md`, with `LyricsFinder.sln`.
- Build scripts, signing and tests are run by Bent, never by Claude.
- **Tests:**
  - `Tests\LyricsFinder.Tests` is network-free; never reference the lyric services from it.
    Namespaces mirror the production projects.
  - `Tests\LyricServices.LiveTests` holds the live service tests, one class per service. They
    need network and Bent's real data file.
  - Put testable helpers in `SharedComponents\Utility` rather than `LyricsFinderCore`, whose
    internals would need `InternalsVisibleTo` plus a key.
  - MSTest 4 has no `Assert.ThrowsException`: use `Assert.ThrowsExactly<T>` /
    `Assert.ThrowsExactlyAsync<T>`, with a block lambda (`() => { _ = Foo(); }`) when the call
    returns a value.

## Analyzers

- Severities live in the root `.editorconfig`, which reaches every project in the solution,
  `SharedComponents` included. Prefer one reviewed line there over a new `[SuppressMessage]`.
- Only a `Scope = "module"` suppression can move to `.editorconfig` unchanged; a member- or
  type-targeted one would widen the silence to code not yet written.
- `CA2000`, `CA1308`, `IDE0051` and `IDE0052` are "fix, do not silence". Add no severity line
  for a rule that is already silent.

## Lyric services

- Before proposing or building a new service, read its own documentation or source (README,
  terms): where the data comes from, limits and terms, checked against the principles in the
  design document. Probing the API is only a supplement - lyrics.ovh was built blind and
  turned out to scrape other sites.
- Never cite `HitCount*`, `RequestCount*` or `DailyQuota` values from `LyricsFinder.xml` as
  evidence. The counters are unreliable, and Bent recreates the file while testing. Reason
  from code, HTTP responses and stack traces; the property names may still be discussed as a
  mechanism.
