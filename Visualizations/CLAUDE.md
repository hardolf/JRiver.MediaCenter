# Visualizations - project instructions

Applies to `Visualizations\` and `Visualizations.sln`. The root `CLAUDE.md` still applies;
this file adds what is true only here.

Decisions, plans and observations live in `docs\Visualizations-design.md`. Read it before
working on Visualizations.

## Layout

- `Track info\CoverDetailsLyrics\` - our own Track Info page for the Playing Now view: cover,
  details and lyrics. `Index.html`, `Styles.css`, `JavaScript.js`, `bg.jpg`, and its own
  `ReleaseNotes.html`. The two `Sample*.bmp` pictures are for testing the layout only.
- `Track info\Detailed\` - JRiver's original "Detailed" page, kept for reference only. Do not
  change it.
- `Visualizations.csproj` - an old-style web project that only holds the files for Visual
  Studio; there is no C# to speak of, and the compile-check does not cover it.

## How it works

- `Index.html` is a template. Media Center replaces the `TRACKINFO_INSERT_...` words and writes
  the result to `Generated.html` in the same folder, with the cover as an image file beside
  it. Never edit or commit `Generated.html`; change `Index.html`.
- Installed by copying the files to `Visualizations\Track Info\CoverDetailsLyrics` in Media
  Center's program folder. There is no setup program, and testing is done by Bent in Media
  Center.
- The user manual is the wiki page `Track-Info-Visualizations`. Releases are to go to
  `hardolf/JRiver.MediaCenter-Visualizations`, like the other products.
