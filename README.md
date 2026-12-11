# JRiver.MediaCenter
## Plug-ins, track info, reports and other extensions for JRiver Media Center

This repository holds the source code of every product. Each product is released from a
repository of its own, with its own release list and release notes.

Development environment: Microsoft Visual Studio, C#, .NET Framework 4.8.


### Products

Product            | Solution             | Folder                                       | Downloads                                                                     | Release notes
-------------------|----------------------|----------------------------------------------|-------------------------------------------------------------------------------|-------------------------------------------------------------------------------
LyricsFinder       | `LyricsFinder.sln`   | [LyricsFinder](LyricsFinder)                 | [JRiver.MediaCenter-LyricsFinder](https://github.com/hardolf/JRiver.MediaCenter-LyricsFinder/releases) | [ReleaseNotes.html](LyricsFinder/ReleaseNotes.html)
MCReporting        | `MCReporting.sln`    | [MCReporting](MCReporting)                   | [JRiver.MediaCenter-MCReporting](https://github.com/hardolf/JRiver.MediaCenter-MCReporting/releases) | [ReleaseNotes.html](MCReporting/ReleaseNotes.html)
CoverDetailsLyrics | `Visualizations.sln` | [Visualizations/Track info/CoverDetailsLyrics](Visualizations/Track%20info/CoverDetailsLyrics) | The folder itself                                                             | [ReleaseNotes.html](Visualizations/Track%20info/CoverDetailsLyrics/ReleaseNotes.html)

- **LyricsFinder** finds lyrics in public lyric services for the songs in Media Center's Playing
  Now list and saves them in the songs' tags. A Media Center plug-in and a stand-alone program.
- **MCReporting** is an Excel workbook that lists the albums in your Media Center library, ready to
  filter, sort and print. It only reads from Media Center.
- **CoverDetailsLyrics** is a track info page for Media Center's Playing Now view, showing cover,
  details and lyrics of the song being played.

LyricsFinder releases up to v1.3.6 are in this repository's
[Releases](https://github.com/hardolf/JRiver.MediaCenter/releases).


### Relevant links
#### JRiver

Name                     | URL
-------------------------|--------------------------------
JRiver web site          | https://www.jriver.com/
Forum                    | https://yabb.jriver.com/interact/
Wiki                     | https://wiki.jriver.com/
DevZone                  | https://wiki.jriver.com/index.php/DevZone
Plug-ins and accessories | https://accessories.jriver.com/mediacenter/accessories.php

#### This site

Name                            | URL
--------------------------------|-----------------------------------------------------------
Wiki on GitHub with user manual | https://github.com/hardolf/JRiver.MediaCenter/wiki
Bug reports and issues          | https://github.com/hardolf/JRiver.MediaCenter/issues
