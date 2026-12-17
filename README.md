# Cover Swapper

A Jellyfin plugin that rotates each library's cover on a timer, using the library's own artwork or images you upload.

[![Latest release](https://img.shields.io/github/v/release/EclipticPoyo/jelly-cover-swapper)](https://github.com/EclipticPoyo/jelly-cover-swapper/releases/latest) ![Jellyfin 12+](https://img.shields.io/badge/Jellyfin-12%2B-00a4dc)

## Features

- **Two sources per library:** the library's own artwork, or images you upload (one at a time or as a zip).
- **Best titles only:** each title is scored from 0 to 10 (AniList, IMDb, TMDB or Jellyfin's own rating). Set a minimum score or a top percentage, then whitelist or blacklist individual titles.
- **Named covers:** export a template from [Figurehead](https://github.com/EclipticPoyo/figurehead) and the plugin draws each library's name on its cover in that style.
- **Sequential or shuffled** order. Original covers are backed up and one click restores them.
- **Instant updates:** clients are told to refresh after every swap, and all libraries change together.
- **Optional crossfade** for the Jellyfin web client (see below).

## Install

1. In Jellyfin go to **Dashboard > Plugins > Repositories > Add** and enter:
   ```
   https://raw.githubusercontent.com/EclipticPoyo/jelly-cover-swapper/main/manifest.json
   ```
2. Open the **Catalogue**, install **Cover Swapper**, and restart Jellyfin.
3. Open **Cover Swapper** in the dashboard sidebar, enable your libraries and save.

Prefer a manual install? Download the zip from [Releases](https://github.com/EclipticPoyo/jelly-cover-swapper/releases) and unpack it into `<jellyfin data>/plugins/CoverSwapper_<version>/`.

## Usage

- **Timing:** set the interval on the plugin page. Saving rotates covers straight away.
- **Scores:** fetched weekly and at server start by the "Refresh title scores" scheduled task. Add a free OMDb or TMDB key for better ratings.
- **Restore:** "Restore original covers" puts the backups back and turns rotation off.

### Crossfade in the web client

The stock web client already redraws covers on its own. To make it fade between the old and new cover, load this script with JS Injector, File Transformation, or your custom HTML:

```html
<script src="/CoverSwapper/client.js"></script>
```

## Good to know

- Artwork-mode covers can come from any item in the library without applying parental ratings, so a restricted user may see a cover from a title they can't open. Use uploaded images on family servers.
- Some apps cache covers and only show the new one after a restart.

## Build

```
dotnet test -c Release
dotnet publish Jellyfin.Plugin.CoverSwapper -c Release
```
