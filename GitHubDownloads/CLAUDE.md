# GitHubDownloads - project instructions

Applies to `GitHubDownloads\`. The root `CLAUDE.md` still applies; this file adds what is true
only here.

Bent's own download statistics: `GitHubDownloads.xlsm` reads the download counts of every
product's release assets from the GitHub API and shows them on the sheet `Downloads`. It is
not a product and is never released.

## Layout

- `GitHubDownloads.xlsm` - the workbook, committed with its data (public download counts).
- `VBA\` - the workbook's VBA as text: `modGitHubDownloads.bas`, `modWindowPosition.bas`,
  `ThisWorkbook.doccls`.

## How it works

- Every public repository named `JRiver.MediaCenter-<Product>` is a product and appears by
  itself. The root repository `JRiver.MediaCenter` holds LyricsFinder's releases from before
  the products got their own; its `v1.0.0` holds Visualizations too.
- Read-only towards GitHub, unauthenticated: no token, nothing written back.
- The code owns only the range named `DataArea` and the cell named `Status`; everything else on
  the sheet is Bent's. All looks inside `DataArea` come from the cell styles made by
  `EnsureStyles`, so formatting set directly on those cells is lost at the next refresh.

## VBA

- Bent edits the code in the workbook; Claude keeps the files in `VBA\` in step with it.
- A change Claude proposes is written in `VBA\` and shown to Bent first. It reaches the
  workbook only when Bent removes the module and imports the file again; `ThisWorkbook` is
  pasted by hand.
- The pre-commit hook rejects VBA that Visual Studio has reformatted as VB.NET, here as
  everywhere in the repository.

## Commits

- A data-only change to `GitHubDownloads.xlsm` may be committed and pushed without asking -
  the standing ok and its exact message live in the root `CLAUDE.md`. A change to the VBA is
  always shown to Bent first.
