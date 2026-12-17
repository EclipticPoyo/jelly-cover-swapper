# Cover Templates Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Figurehead exports one template file; the Jellyfin plugin uploads it once and, for each library with Apply ticked, composites backdrop + template art + the library's own name as the cover.

**Architecture:** Figurehead pre-renders everything except the title into two transparent PNGs and writes the title's style to `template.json`, zipped as `*.coverswap`. The plugin stores the template, and a `CoverCompositor` (SkiaSharp) draws backdrop, below.png, the title, above.png. Only the title is drawn by the plugin.

**Tech Stack:** Plugin: C#, net10.0, Jellyfin 12.x, SkiaSharp (host copy if loadable), xUnit. Figurehead: plain JavaScript, Fabric.js, its headless-Edge test runner.

**Spec:** `docs/superpowers/specs/2026-12-17-overlay-covers-design.md`

## Global Constraints

- Plugin: `net10.0`, `targetAbi` `12.0.0.0`; follow the existing project layout (`Jellyfin.Plugin.CoverSwapper/`, tests in `Jellyfin.Plugin.CoverSwapper.Tests/`).
- Figurehead (clone `https://github.com/EclipticPoyo/figurehead`): work on branch `template-export`; **never push to or merge into `main` without the owner's go-ahead** (it publishes the live site). Classic scripts on the `FH` global, no build step, no installs, no inline scripts in `editor.html`. Tests: `node --experimental-websocket tests/run.js`. Do not add any server connection.
- Template zip entries: `template.json`, `below.png`, `above.png`. Extension `.coverswap`.
- Upload limits: zip at most 20 MB; width and height each 320 to 4096; both PNGs decodable and equal to the template's width and height.
- Template applies only when a library's source is `ContentArtwork` and `UseTemplate` is true. Otherwise plain artwork as before.
- Not supported in v1: curved title text, non-normal blend on the title, picture layer not full-bleed. Figurehead refuses the export; the plugin rejects unknown fonts at upload.
- Fonts: bundle the TTFs of the `FH.FONTS` families (in `src/model.js`) as embedded resources, with their licence texts.
- `template.json` schema (both repos must match exactly):

```json
{ "v": 1, "width": 1920, "height": 1080,
  "title": { "font": "Anton", "weight": 400, "size": 160, "x": 960, "y": 540, "angle": 0,
    "align": "center", "spacing": 0, "upper": false, "room": 1700,
    "fill": { "c1": "#ffffff", "c2": null, "angle": 90, "stops": [] },
    "outline": { "width": 0, "color": "#000000" },
    "shadow": { "on": false, "blur": 12, "dx": 0, "dy": 6, "color": "#000000" },
    "glow": { "blur": 0, "color": "#7c6cff" } } }
```
  Field meanings follow Figurehead's text layer (`FH` model.js `DEFAULTS.text`): `x`,`y` are the layer anchor (centre, or left edge when `align` is `left`); `size` px; `spacing` letter spacing as in Figurehead; `fill.stops` is `[{at,color}]` when more than two colours; `room` is the widest the title may be (`FH.sets.room`); `upper` is true when the design's placeholder title is all capitals (`shown()` rule).

## Review Focus

- Library name much longer than the design's room: shrinks to fit, never overflows or clips.
- Empty or whitespace-only library name: draws nothing for the title, still composites; no crash.
- Name in a script the font lacks (for example Japanese): falls back, no exception, no tofu-only crash.
- Backdrop smaller than or a different aspect ratio from the template: centre-cropped and scaled, no distortion.
- Upload of a non-zip, a zip missing an entry, mismatched PNG sizes, an unknown font, or an oversized file: rejected with a message, nothing stored, existing template kept.
- Template removed or file missing on disk while libraries have Apply ticked: plain artwork, a warning in the log, no failed task.
- Library renamed in Jellyfin: next rotation uses the new name.

## File Structure

```
Plugin (Jellyfin.Plugin.CoverSwapper/)
  Templates/TemplateSpec.cs         template.json model (TemplateSpec, TitleSpec, FillSpec ...)
  Templates/TemplateFile.cs         TemplateFile(Spec, Below, Above) + TemplateException
  Templates/TemplateParser.cs       Parse(Stream) -> TemplateFile, validates all rules
  Templates/TemplateStore.cs        save/load/delete in <data>/template/
  Fonts/FontCatalog.cs              TryGet(family, weight) -> SKTypeface?, embedded TTFs
  Fonts/*.ttf, Fonts/LICENSES.txt   embedded resources
  Rendering/TitleDrawer.cs          draws the title with Skia
  Rendering/CoverCompositor.cs      ICoverCompositor.Compose(...)
  Api/TemplateController.cs         POST/GET preview/DELETE
  Configuration/*                   UseTemplate on LibrarySetting; page changes
Figurehead (src/)
  template.js                       FH.template.check / build / files; Export template button wiring in app.js/setedit.js
  tests/tests.html                  new template tests
```

---

### Task 1: Spike: can the plugin draw a title like Figurehead?

**Files:** throwaway console project in the scratchpad, not committed (keeps `.superpowers/` style notes only).

- [ ] **Step 1:** In a scratch console app referencing the same Jellyfin 12.4 packages, confirm the host's SkiaSharp is what a plugin would load: find which SkiaSharp version Jellyfin 12 ships (`Jellyfin.Drawing.Skia` dependency) and whether `SKTypeface`, `SKCanvas`, `SKShader` and `SKImageFilter` are usable from a plugin. Write findings down.
- [ ] **Step 2:** Draw the title "Anime" in Anton 160 px with a white-to-blue gradient, 4 px outline, shadow and glow onto 1920×1080, and save a PNG. Render the same title in Figurehead (headless Edge via its `--shot` helper) and save that PNG.
- [ ] **Step 3:** **Stop and show the owner both images side by side** and the answer on whether the plugin can load the host's SkiaSharp. If it cannot, propose the packaging alternative and wait. If the look is unacceptably different, say what differs and wait. Record the outcome as a ruling in the ledger.

### Task 2: Template model, parser and store

**Files:** `Templates/TemplateSpec.cs`, `Templates/TemplateFile.cs`, `Templates/TemplateParser.cs`, `Templates/TemplateStore.cs`; tests `TemplateParserTests.cs`.

**Interfaces:**
- Produces:
  - `record TemplateFile(TemplateSpec Spec, byte[] Below, byte[] Above)`; `class TemplateException : Exception` (message is user-facing).
  - `static TemplateFile TemplateParser.Parse(Stream zip, Func<string,int,bool> fontExists)`; throws `TemplateException`.
  - `class TemplateStore { TemplateStore(string dataFolder); void Save(TemplateFile f, Stream originalZip); TemplateFile? Load(); void Delete(); bool Exists { get; } }`; parse errors never touch the stored template.

- [ ] **Step 1:** Write failing tests building zips in memory: `Valid_Parses_ToExpectedSpec`; `NotAZip_Throws`; `MissingEntry_Throws` (each of the 3); `PngSizeMismatch_Throws`; `DimensionsOutOfRange_Throws` (319 and 4097); `UnknownFont_Throws` (via the `fontExists` callback returning false); `OversizeZip_Throws` (over 20 MB); `UnsupportedVersion_Throws` (`v` is 2); `Store_FailedParse_KeepsExistingTemplate`; `Store_SaveThenLoad_RoundTrips`; `Store_Delete_RemovesIt`.
- [ ] **Step 2:** Run `dotnet test`; expect FAIL. Implement per the Interfaces and the schema above (System.Text.Json; PNG dimensions via Skia `SKCodec`, from Task 1's findings). Re-run; expect PASS. Commit: `feat: template model, parser and store`.

### Task 3: Bundled fonts

**Files:** `Fonts/FontCatalog.cs`, `Fonts/*.ttf`, `Fonts/LICENSES.txt`; test `FontCatalogTests.cs`; csproj `EmbeddedResource`.

**Interfaces:**
- Produces: `static class FontCatalog { static SKTypeface? TryGet(string family, int weight); static bool Exists(string family, int weight); static SKTypeface Fallback(string text); }`

- [ ] **Step 1:** Write failing tests: `EveryFigureheadFamily_Resolves` (loop over the family names and weights copied from `FH.FONTS` in `src/model.js`); `Unknown_ReturnsNull`; `Fallback_HasGlyphsForJapanese` (returned typeface `ContainsGlyph` for 'あ', or the test records best-effort and asserts only no exception).
- [ ] **Step 2:** Run; expect FAIL. Download each family's TTF from the `google/fonts` repository (OFL/Apache; record each licence in `LICENSES.txt`), embed them, implement the catalog (load typefaces from embedded streams, cache). If a family cannot be obtained under an open licence, drop it, tell the owner, and list it in the ledger as a ruling. Re-run; expect PASS. Commit: `feat: bundled fonts`.

### Task 4: TitleDrawer

**Files:** `Rendering/TitleDrawer.cs`; test `TitleDrawerTests.cs`.

**Interfaces:**
- Consumes: `TitleSpec` (Task 2), `FontCatalog` (Task 3).
- Produces: `static class TitleDrawer { static void Draw(SKCanvas canvas, TitleSpec title, string libraryName); }` Draws on a canvas already sized to the template. Follow Figurehead's `render.js` for outline, shadow, glow, spacing, and gradient geometry (`FH.gradientLine`).

- [ ] **Step 1:** Write failing tests rendering to an `SKBitmap` and inspecting pixels: `DrawsInk_NearAnchor` (alpha > 0 around x,y for "Anime"); `Empty_DrawsNothing` (blank and whitespace names); `LongName_StaysInsideRoom` (a 120-character name has no ink beyond `room` plus a 2 px tolerance around the anchor); `Upper_UppercasesName` (compare against drawing the uppercase string); `LeftAlign_StartsAtX`; `Gradient_TopAndBottomDiffer` (sample two pixels in a stroke with a vertical gradient); `Shadow_AddsInkBelowGlyph`; `UnicodeName_DoesNotThrow` ("アニメ").
- [ ] **Step 2:** Run; expect FAIL. Implement. Shrink-to-fit: reduce size until the measured width (including spacing) is at most `room`, never below 8 px. Re-run; expect PASS. Commit: `feat: title drawer`.

### Task 5: Compositor and rotation wiring

**Files:** `Rendering/CoverCompositor.cs`, modify `Services/CoverRotator.cs`, `Configuration/PluginConfiguration.cs`, `PluginServiceRegistrator.cs`; tests `CoverCompositorTests.cs`, additions to `RotateCoversTaskTests.cs`.

**Interfaces:**
- Consumes: `TemplateStore`, `TitleDrawer`.
- Produces:
  - `LibrarySetting.UseTemplate` (bool, default false).
  - `interface ICoverCompositor { void Compose(string backdropPath, TemplateFile template, string libraryName, string outPath); }`; `class CoverCompositor : ICoverCompositor`. Centre-crop and scale the backdrop to `width`×`height`, draw `Below`, the title, `Above`, write PNG to `outPath`.
  - `CoverRotator` gains constructor parameters `ICoverCompositor compositor, Func<TemplateFile?> template, Func<Guid, string?> libraryName, string compositeDir`. For a library with `UseTemplate`, source `ContentArtwork`, and a template present: compose to `compositeDir/{libraryId}.png`, apply that path, record the **source** path as `LastImagePath`. No template or no name: apply the plain artwork and log a warning.

- [ ] **Step 1:** Write failing tests: compositor: `Output_HasTemplateSize`; `WideAndTallBackdrops_AreCentreCropped` (a half-red, half-blue backdrop keeps its centre); `AboveDrawnOverTitle`; rotator (fakes): `UseTemplate_AppliesComposite_AndRecordsSourceAsLast`; `UseTemplateButNoTemplate_AppliesPlainArtwork`; `FolderSource_IgnoresTemplate`; `RenamedLibrary_UsesNewNameNextRun`; `ComposeThrows_FallsBackToPlain_AndContinues`.
- [ ] **Step 2:** Run; expect FAIL. Implement and register. Re-run; expect PASS. Commit: `feat: composite cover with template and library name`.

### Task 6: Upload endpoints and settings page

**Files:** `Api/TemplateController.cs`; modify `Configuration/configPage.html`; test `TemplateControllerTests.cs` for the pure parts (logic in `TemplateService`, controller thin).

**Interfaces:**
- Produces (admin-only, `[Authorize(Policy = "RequiresElevation")]`, route `CoverSwapper/Template`): `POST` (zip body, returns 204 or 400 with the `TemplateException` message), `GET Preview` (PNG: the template drawn over grey with the name "Library Name"; 404 when none), `DELETE`.

- [ ] **Step 1:** Write failing tests on a `TemplateService` class (parse+store+preview): `Upload_Valid_StoresAndPreviewIsPng`; `Upload_Invalid_KeepsPrevious_ReturnsMessage`; `Delete_ThenPreview_IsNull`.
- [ ] **Step 2:** Implement service and controller. Page: "Upload template" file input (accept `.coverswap,.zip`) posting the raw file via `ApiClient.ajax`, preview image, Remove button, error text from a 400; per-library "Apply template" checkbox saved as `UseTemplate`, disabled with a hint when no template is uploaded or the source is Folder. Re-run tests; expect PASS. Commit: `feat: template upload and settings`.

### Task 7: Figurehead: Export template (separate repo, branch `template-export`)

**Files (in the Figurehead clone):** `src/template.js` (new, add to `editor.html`), `src/app.js` or `src/setedit.js` (button wiring), `README.md`, `tests/tests.html`.

**Interfaces:**
- Consumes: `FH.sets.titleLayer`, `FH.sets.pictureLayer`, `FH.sets.artworkFor`, `FH.sets.room`, `FH.render`, `FH.makeZip`, `FH.saveBlob`.
- Produces: `FH.template.check(set) -> string | null` (a message when export is refused: title `curve` not 0 via `FH.curveOf`, title `blend` not `normal`, picture layer not covering the whole artwork, no title or no picture); `FH.template.build(set, getAsset) -> Promise<{ json: object, below: Blob, above: Blob }>` per the schema in Global Constraints; `FH.template.files(set, getAsset) -> Promise<files for FH.makeZip>` named `template.json`, `below.png`, `above.png`.

- [ ] **Step 1:** Clone Figurehead outside this repo, branch `template-export`. Write failing tests in `tests/tests.html` following its existing pattern: `check` refuses a curved title, a multiply-blend title, a half-size picture, and accepts the default set; `build` returns the schema fields with the title's values and `upper` true for a capitalised placeholder; `below` excludes the picture and title, `above` contains only layers over the title; both PNGs have the set's size and transparent corners.
- [ ] **Step 2:** Run `node --experimental-websocket tests/run.js template`; expect FAIL. Implement `src/template.js` using the one renderer with the minimal option for a transparent export, add the **Export template** button on the set screen (hidden for non-sets), show `check` messages through `FH.ui` dialogs, save as `<set name>.coverswap`. Update the README with a short section on templates. Re-run the whole suite; expect all PASS. Commit on the branch; do not push to `main`.

### Task 8: Release and real-server check

**Files:** `build.yaml`, `Jellyfin.Plugin.CoverSwapper.csproj` (version `0.2.0.0`), `manifest.json`, `README.md`.

- [ ] **Step 1:** Bump the version, run the full test suite, `dotnet publish -c Release`, zip the DLL and `meta.json` (check whether the fonts embed in the DLL, so the zip is one DLL), create the GitHub release, and add the new version at the top of `manifest.json` with its MD5. Push and verify the raw manifest and the download checksum.
- [ ] **Step 2:** Hand the owner a short test list: export a template from a Figurehead set, upload it, tick Apply on Anime, run the task, refresh; check a long name, a renamed library, removing the template, Folder source unaffected. The owner decides when to merge the Figurehead branch.

---

## Self-review notes

- Spec coverage: template file, one upload, per-library Apply, name from library, title-only rendering, rejection rules, bundled fonts, spike, Figurehead refusal rules, branch rule: Tasks 1 to 8.
- Task 1 may change Tasks 3 to 5 (font loading and packaging); its outcome is ledgered before continuing.
