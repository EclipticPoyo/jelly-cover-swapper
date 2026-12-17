# Jelly Cover Swapper: design

## Intent
Library tiles on the Jellyfin home screen (Movies, TV Shows, ...) show one static cover. This plugin makes each library's cover change every N minutes, so the home screen feels alive. It works in every client, because it changes the real cover image on the server.

## Goals
- Every N minutes (configurable), each library gets a new cover image.
- Works in all clients (web, TV, mobile) that display library covers.
- Image source is pluggable: (a) artwork from items inside the library, (b) a user-supplied folder of images. Which ships first is left open; the source is an interface so either can be added.
- Settings page in the Jellyfin dashboard: interval, per-library enable/disable, source, order (sequential or random).

## Non-goals
- Smooth crossfade or animation. Clients just show the new image when they next load it.
- Sub-minute intervals.
- Browser/web-UI injection.

## Anti-goals
- Permanently losing a user's original library cover. The plugin must be able to restore it (a "restore originals" action; disabling a library restores it).
- Writing into media folders or touching media files.
- Hammering the server: image changes are cheap, one write per library per tick.

## Constraints
- Jellyfin 12+: .NET 10, targetAbi 12.0.0.0, built from the official `jellyfin-plugin-template`. Plugin interfaces changed in 12 (EF Core database rework), so exact signatures must be checked against the 12.x packages when building.
- Clients cache covers. The image tag changes with each swap, so clients pick it up on their next fetch or refresh. Some will lag. This is inherent to approach C.

## Approaches considered
- A. Browser-side injection that swaps tile images with a crossfade. Best feel, but web UI only. Not chosen.
- B. Server-side image override of the cover endpoint. Works everywhere in theory, but clients cache so rotation wouldn't show, and it is invasive. Not chosen.
- C. Scheduled task that rewrites each library's cover. **Chosen by the user.** Works in every client, simple, with a slower and coarser cadence.

## Design
1. **Plugin** (C#, `BasePlugin<PluginConfiguration>`, `IHasWebPages`) holds config and serves the settings page.
2. **Scheduled task** (`IScheduledTask`) with a default interval trigger (30 min, user-adjustable in Dashboard > Scheduled Tasks). Each run, for every enabled library:
   - ask the library's `ICoverSource` for its candidate image list,
   - choose the next one (sequential with a persisted index, or random, never repeating the current),
   - set it as the library folder's Primary image through Jellyfin's image/provider APIs, which changes the image tag.
3. **`ICoverSource`**: `ContentArtworkSource` (primary/backdrop images of the library's items) and `FolderSource` (a directory of jpg/png/webp). Either or both can be built first.
4. **State**: per-library index and a saved copy or reference of the original cover so it can be restored.
5. **Settings page**: interval hint, per-library toggle/source/order, "restore originals" button.

## Decided by the user
- Jellyfin 12 or newer.
- Slideshow = library cover changes on a timer.
- Approach C (scheduled task).
- Image source is decided later.

## My calls (change any)
- Default interval 30 minutes.
- Sequential order by default, random as an option.
- Original cover is backed up and restorable.
- Targets .NET 10 / ABI 12.0.0.0 based on the 12.0 release notes.

## Left to the builder
- Exact 12.x APIs for setting a library's image and refreshing its image tag.
- Image selection details (size/aspect filtering, skipping tiny images).
- Packaging and a plugin repository manifest.
