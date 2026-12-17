# Cover templates: library names on rotating artwork

Spans two repos: **Figurehead** (`EclipticPoyo/figurehead`, browser cover editor) and **Jelly Cover Swapper** (this repo, Jellyfin plugin). Replaces earlier drafts of this file (per-library overlay PNGs; one zip of overlays).

## Intent
Artwork mode swaps in plain backdrops, so a library tile no longer says which library it is. The owner wants every cover to carry its library name in one consistent style, designed once in Figurehead, with the plugin filling in each library's name automatically (new and renamed libraries included).

## Goals
- Figurehead exports **one template file** for a design.
- The owner uploads that file once in the plugin's settings page, and ticks **Apply template** on each library where it should be used.
- Each rotation, the plugin composites the chosen backdrop, the template's artwork, and the library's name, and sets the result as the cover.
- Any library, including ones added or renamed later, gets its own name with no re-export.
- Everything except the title text looks exactly as designed in Figurehead.

## Non-goals
- Re-implementing all of Figurehead's renderer in the plugin. Only the **title text** is drawn by the plugin; everything else is pre-rendered by Figurehead.
- Curved title text, and blend modes on the title layer (v1). Figurehead refuses to export a template with these on the title and says why.
- Designs where the picture does not fill the cover, and poster-shaped covers.
- Applying the template in Folder-source mode (artwork mode only).
- Figurehead connecting to the server. Files move by hand.

## Anti-goals
- Breaking Figurehead's no-server-connection rule or its existing exports.
- Merging into Figurehead's `main` without the owner's go-ahead (pushing `main` publishes the live site). Work on a branch.
- A template that uploads fine and then fails at rotation time. Everything the plugin cannot render is rejected at upload with a plain message.
- A library name drawn badly (overflowing, clipped, wrong case) with no fallback. Long names shrink to fit, like Figurehead's sets.

## Approaches considered
- A. Per-library overlay PNGs rendered by Figurehead (exact looks, but a re-export per library change). Rejected by the owner in favour of automatic names.
- **B. Template file; Figurehead pre-renders everything except the title, the plugin draws the title. Chosen.** Only one text layer needs a second renderer, and the rest stays pixel-exact.
- C. Full renderer in the plugin. Rejected: large, and would drift from the editor.

## Design

### Template file (`*.coverswap`, a zip)
- `template.json`: `{ "v": 1, "width", "height", "title": { font, weight, size, x, y, angle, align, spacing, fill (solid or linear gradient with stops and angle), outline {width,color}, shadow {on,blur,dx,dy,color}, glow {blur,color}, upper (bool), room (max width) }`.
- `below.png`: every layer under the title, with the picture layer removed, transparent background.
- `above.png`: every layer over the title, transparent. May be fully transparent.
- Layers below the picture layer are dropped (a full-bleed picture covers them).

### Figurehead (branch `template-export`)
- A set's design already identifies its title layer and picture layer (`FH.sets.titleLayer` / `pictureLayer`). Add **Export template** for a set: it renders `below.png` and `above.png` through the one renderer (`FH.render`), with the title and picture hidden and a transparent background, and writes `template.json` from the title layer, zipped via the existing `makeZip`.
- Refuse, with a clear message, when the title has a curve or a non-normal blend, or the picture is not full-bleed.
- Use the one renderer; add only the minimal transparent-export option. Keep `editor.html` free of inline scripts; add tests to `tests/`; update the README.

### Plugin
- **Upload:** one **Upload template** control at the top of the settings page (file picker), with a preview (backdrop-less sample using a sample name) and **Remove**. Stored as `template/` in the plugin data folder. One template for the whole server.
- **Apply:** a per-library **Apply template** checkbox (new `LibrarySetting.UseTemplate`, default false). Applies only when the library's source is artwork mode.
- **Endpoints** (admin only, `RequiresElevation`): `POST /CoverSwapper/Template` (zip body), `GET /CoverSwapper/Template/Preview` (PNG), `DELETE /CoverSwapper/Template`. Upload is rejected unless: zip at most 20 MB; `template.json` valid, version 1; both PNGs decodable with matching dimensions of 320 to 4096 px a side; the title font is one of the bundled fonts.
- **Compositor** (`Services/CoverCompositor`, SkiaSharp): centre-crop the backdrop to the template size, draw `below.png`, draw the title with the library's name, draw `above.png`, write `composited/{libraryId}.png`, and apply it with the existing `CoverApplier`. `LastImagePath` records the source image, not the composite. Backup and restore unchanged. The name is the library's display name; uppercase if the design's title text was (Figurehead's `shown()` rule, carried as `upper`).
- **Title drawing:** font and weight, letter spacing, left/centre/right alignment, rotation, a size that shrinks to fit `room`, solid or linear-gradient fill, outline, drop shadow and glow. These match Figurehead's definitions in `render.js`.
- **Fonts:** the plugin bundles the font files of Figurehead's font list (the `FH.FONTS` families, all open-licence Google Fonts) as embedded resources, with their licences. Skia cannot read the browser's woff2 files, so TTF files are bundled. Names in scripts a font lacks fall back to a bundled font that has the glyphs (best effort).
- **Imaging and fonts availability:** SkiaSharp ships with Jellyfin; whether a plugin can load the host's copy is verified in the first task (a spike). The same spike compares a drawn title against Figurehead's render of the same text.

## Constraints
- Jellyfin 12, net10.0, as in the plugin design. Release flow: new version, zip, manifest, GitHub release.
- Figurehead: classic scripts sharing the `FH` global, no build step, no installs; tests run with `node --experimental-websocket tests/run.js`.
- Bundled fonts increase the plugin download (estimated several MB).

## Decided by the owner
- Template file built by the plugin per library name (not overlay images), so names match automatically.
- One template for all libraries.
- Applied per library via an enable checkbox.
- Uploaded through the plugin's settings page.

## My calls (change any)
- Only the title is drawn by the plugin; everything else is pre-rendered. (Keeps the plugin's renderer small and the look exact.)
- A library with no template, or with Apply unticked, gets plain artwork as before.
- Curved titles and title blend modes are unsupported in v1; Figurehead blocks the export.
- Unsupported fonts are rejected at upload, not substituted silently.
- Output is the template's size; no separate resolution setting.

## Left to the builder
- The template zip layout details beyond the fields above, and the JSON field names.
- Exactly how each Figurehead text effect maps to Skia calls, guided by the spike.
- Which fonts are bundled if licensing or size forces a smaller list (tell the owner).
- Fallback font choice for scripts the chosen font lacks.
- Settings page layout.
