
The LyricsFinder finds lyrics for the currently playing songs in the "Playing Now" list.

The LyricsFinder can be used as a standalone program and/or as a plug-in for the JRiver Media Center.

Features
--------
- Automatic search for lyrics in several public lyrics services.
- Automatic update of the lyrics tags of the current Media Center playlist songs' files.
- Manual search for lyrics from the lyrics services for a single playlist song at a time.
- Simple Lyrics editor.
- Selection of the public lyrics services to be used and the order in which they are called during search.
- Installation as a JRiver Media Center plugin and/or standalone lyrics finder with connection to a running local or remote Media Center.
- Uses the JRiver Media Center REST Web service (MCWS), thus allowing the LyricsFinder standalone program and the Media Center to be on different machines.


Prerequisites
-------------
JRiver Media Center 23 or newer, with enabled REST Web service (MCWS).
Microsoft .NET 4.6.1 or newer.


Compatibility
-------------
The LyricsFinder is expected to be compatible with future versions of JRiver Media Center, as long as these feature the REST Web service (MCWS).


Current lyrics services
-----------------------
AZLyrics                     : https://www.azlyrics.com (No restrictions, but best suited to manual searches, otherwise risk of temporary IP address banning)
CajunLyrics                  : https://www.cajunlyrics.com/ (No restrictions)
Chart Lyrics                 : http://www.chartlyrics.com (No restrictions)
Lololyrics                   : http://api.lololyrics.com/ (No restrictions)
Musixmatch                   : https://www.musixmatch.com (Account required, max. 2.000 free requests per day for 30% of the lyrics text, paid plans for full lyrics)
STANDS4 Network Lyrics.com   : https://www.lyrics.com (Account required, max. 100 free requests per day)


Installation
------------
1. Download the LyricsFinder : https://github.com/hardolf/JRiver.MediaCenter/releases
2. Unpack the ZIP file       : Setup.<version>.zip
3. Run the setup file(s)     : LyricsFinderPluginSetup.exe (plug-in) and/or LyricsFinderStandaloneSetup.exe (standalone program)


Installation notes
------------------
The plug-in and the standalone program are separate apps with their own setup programs, and can be installed and uninstalled independently.
LyricsFinderPluginSetup.exe automatically finds any installed JRiver Media Center versions and the user can select which one to install the plug-in to.
Only one version of JRiver Media Center can be "plugged-in" on the same machine, as the plug-in is registered via COM.
Each new major version of JRiver Media Center (about once a year) is a separate installation, so run LyricsFinderPluginSetup.exe again and select the new version; otherwise the plug-in does not appear in the new Media Center.
After uninstalling the plug-in, Media Center may report an error during startup because it can no longer find the plug-in. If so, go to Options > Services > Interface Plug-ins in Media Center and remove LyricsFinder.
LyricsFinderStandaloneSetup.exe installs the standalone program into a folder of your choice; it needs no local JRiver Media Center.
The standalone program connects to the JRiver Media Center version matching the URL in the standalone program's configuration (GUI Tools menu > Options).
Versions before 1.4.0 installed both parts with one setup program. The new setup programs remove such an installation first; your settings are kept.


Relevant links
--------------
LyricsFinder Wiki            : https://github.com/hardolf/JRiver.MediaCenter/wiki/LyricsFinder
LyricsFinder bug reports     : https://github.com/hardolf/JRiver.MediaCenter/projects/3
JRiver                       : https://www.jriver.com/
Forum                        : https://yabb.jriver.com/interact/
Wiki                         : https://wiki.jriver.com/
