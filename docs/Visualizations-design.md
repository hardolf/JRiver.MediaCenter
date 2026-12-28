# Visualizations - design decisions and plans

Status: first written 2026-12-17. Nothing is in progress; the work starts when the project is extended.

## The project

`Visualizations` holds the Track Info pages for the "Playing Now" view in JRiver Media Center:

- **`Track info\CoverDetailsLyrics`** is our own page with cover, details and lyrics. Version 1.0 is from June 2019.
  - It consists of `Index.html`, `Styles.css`, `JavaScript.js` and `bg.jpg`. The two sample pictures are only for testing
    the layout.
  - `Index.html` is a template. Media Center replaces the `TRACKINFO_INSERT_...` words and writes the result to
    `Generated.html` in the same folder, with the cover as an image file beside it.
  - It is installed by copying the files to `Visualizations\Track Info\CoverDetailsLyrics` in the program folder of
    Media Center. There is no setup program.
- **`Track info\Detailed`** holds the original "Detailed" page from JRiver, kept for reference.

The user manual is the wiki page `Track-Info-Visualizations`.

## Plans

- **Let the page follow the selected skin** (Bent, 2026-12-17), so that the colours etc. match the rest of Media Center.
  - Today they are fixed: the text colour is set in `Styles.css`, and the background is the picture `bg.jpg`.
  - Not examined yet: whether Media Center tells the page which skin is selected, or its colours.
  - Related: the same wish for the LyricsFinder plug-in, see 1.4.2 in `LyricsFinder-design.md`. Examine both together, as
    the answer may be the same.
  - Done when the page reads well in every standard skin that ships with Media Center (Bent, 2026-12-28). Make the list of
    those skins first, and test each of them.

## Observations

- **"File not found" in the Track Info area.** Seen by Bent on 2026-12-17, while songs on the NAS took about 10 seconds to
  start. `Generated.html` was there afterwards. A guess, not verified: the page was shown before Media Center had written
  the file. Look into it only if it happens again without load on the NAS.
