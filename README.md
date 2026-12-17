# Jelly Cover Swapper

Jellyfin 12+ plugin that rotates each library's cover image on a timer.

- Sources per library: artwork from the library's own items, or images you upload on the plugin page (jpg/png/webp, one at a time or as a zip).
- Order: sequential or random. Original covers are backed up and can be restored from the plugin page.
- Cover templates: export a `.coverswap` file from a Figurehead set (Export template), upload it on the plugin page, and tick "Apply template" on libraries (artwork mode) to draw each library's own name on its cover in the template's style.
- Interval: Dashboard > Scheduled Tasks > "Rotate library covers" (default 30 min).

## Install (manual)
`dotnet publish Jellyfin.Plugin.CoverSwapper -c Release`, copy `Jellyfin.Plugin.CoverSwapper.dll` into
`<jellyfin data>/plugins/CoverSwapper_0.2.1.0/`, restart Jellyfin.

Clients cache cover images, so some may need a refresh to show a new cover.

## Notes
- Artwork-mode covers are taken from any item in the library without applying parental ratings, so a restricted user can see a cover derived from a title they couldn't open. Use Uploaded images for family servers.
- "Restore original covers" restores and also turns rotation off for those libraries.
- Rotation starts at the first scheduled run (about an hour after install); trigger it manually from Scheduled Tasks to see it immediately.
