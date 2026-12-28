# MCReporting

An Excel workbook that lists the music albums in your JRiver Media Center library, ready to
filter, sort and print. It checks your tags, counts the albums per media, and can show what
they cost second-hand on Discogs and Tradera. It only reads from Media Center and never changes
anything there.

## Requirements

- Windows with .NET Framework 4.8.
- Microsoft Excel for Windows, 32- or 64-bit. Excel for the web, for Mac and for phones cannot
  run MCReporting.
- JRiver Media Center with Media Network turned on.
- For the prices, which are optional: a free account on Discogs, on Tradera, or on both.

## Installing

Download `MCReportingSetup.exe` from the newest release at
https://github.com/hardolf/JRiver.MediaCenter-MCReporting/releases and run it. It needs no
administrator rights, and installs into `Documents\MCReporting\`.

On first start MCReporting creates its settings file, `Documents\MCReporting\MCReporting.ini`,
and opens it in Notepad. **The settings are stored as plain text, your password and keys
included.** Keep the file private.

## Documentation

- Overview: https://github.com/hardolf/JRiver.MediaCenter/wiki/MCReporting
- Installation and settings: https://github.com/hardolf/JRiver.MediaCenter/wiki/MCReporting-Installation
- User manual: https://github.com/hardolf/JRiver.MediaCenter/wiki/MCReporting-User-Manual
- Development: https://github.com/hardolf/JRiver.MediaCenter/wiki/MCReporting-Development

## Notices

This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
"Discogs" is a trademark of Zink Media, LLC. Each price shows when it was fetched, and old prices
are kept unless you set `[Prices] PriceMaxAgeHours`; Discogs' terms ask that prices are not shown
when they are more than 6 hours old, so set it to `6` to follow them to the letter.

The Tradera prices come from Tradera's API: what items sold for on tradera.com in the last 120
days.

The prices and the collection value are price suggestions and earlier sales. They are not a
valuation of your collection.
