# Jelly Cover Swapper Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Jellyfin 12+ plugin whose scheduled task replaces each library's cover image with the next image from a configurable source every N minutes.

**Architecture:** `BasePlugin<PluginConfiguration>` plus an `IScheduledTask`. Pure logic (image picking, state) sits behind interfaces and is unit-tested. Jellyfin-facing code (`CoverApplier`) is thin. Image sources implement `ICoverSource`.

**Tech Stack:** C#, net10.0, Jellyfin.Controller / Jellyfin.Model 12.x NuGet packages, xUnit, the official `jellyfin-plugin-template` layout.

**Spec:** `docs/superpowers/specs/2026-12-17-jelly-cover-swapper-design.md`

## Global Constraints

- Target `net10.0`, `targetAbi` `12.0.0.0`. Verify exact package versions on NuGet before pinning.
- Default interval: 30 minutes, adjustable via Dashboard > Scheduled Tasks triggers.
- Order: sequential by default, random optional (never repeating the current image when more than one candidate exists).
- Original library cover must be backed up and restorable. Disabling a library restores it.
- Never write inside media folders.
- Sources: `ContentArtworkSource` (items' images) and `FolderSource` (user directory of jpg/png/webp).
- Jellyfin 12 changed plugin interfaces (EF Core rework). Confirm every Jellyfin API signature against the 12.x packages. Do not trust memory of 10.x.

## Review Focus

- Library with zero candidate images: skip it, leave the current cover, no error.
- Library with exactly one candidate: apply it once, no infinite re-pick.
- Candidate file deleted between listing and applying: skip to next, task continues.
- FolderSource path missing, unreadable, or containing non-image files: ignore them, log a warning.
- Library removed from Jellyfin while state exists for it: stale state ignored or pruned, no crash.
- Restore with no backup stored: no-op with a clear message.

## File Structure

```
Jellyfin.Plugin.CoverSwapper/
  Jellyfin.Plugin.CoverSwapper.csproj
  Plugin.cs                          plugin entry, config, web page registration
  PluginServiceRegistrator.cs        DI registration
  Configuration/PluginConfiguration.cs
  Configuration/configPage.html      dashboard settings page
  Selection/ImagePicker.cs           pure next-image logic
  Sources/ICoverSource.cs
  Sources/FolderSource.cs
  Sources/ContentArtworkSource.cs
  Services/CoverApplier.cs           set, back up, restore library cover (Jellyfin APIs)
  Tasks/RotateCoversTask.cs          IScheduledTask
  Api/RestoreController.cs           POST restore-originals
Jellyfin.Plugin.CoverSwapper.Tests/
  ImagePickerTests.cs
  FolderSourceTests.cs
  RotateCoversTaskTests.cs
build.yaml
```

---

### Task 1: Scaffold and configuration

**Files:** project layout above, created from `github.com/jellyfin/jellyfin-plugin-template`.

**Interfaces:**
- Produces:
  - `class PluginConfiguration : BasePluginConfiguration { int IntervalMinutes = 30; List<LibrarySetting> Libraries; }`
  - `class LibrarySetting { Guid LibraryId; bool Enabled; SourceKind Source; string? FolderPath; bool Random; int NextIndex; string? BackupImagePath; }`
  - `enum SourceKind { ContentArtwork, Folder }`

- [ ] **Step 1:** Create the solution, the plugin project (`net10.0`, Jellyfin 12.x packages), the xUnit test project, and the config classes above.
- [ ] **Step 2:** `dotnet build && dotnet test`. Expected: builds, 0 tests, no errors. Commit: `feat: scaffold plugin and config`.

### Task 2: Pure logic: ImagePicker, ICoverSource, FolderSource

**Files:** `Selection/ImagePicker.cs`, `Sources/ICoverSource.cs`, `Sources/FolderSource.cs`; tests `ImagePickerTests.cs`, `FolderSourceTests.cs`.

**Interfaces:**
- Produces:
  - `static (string? Path, int NextIndex) ImagePicker.Pick(IReadOnlyList<string> candidates, int nextIndex, bool random, string? currentPath, Random rng)`
  - `interface ICoverSource { IReadOnlyList<string> GetCandidates(LibrarySetting library); }` (absolute paths, ordinal-sorted)
  - `class FolderSource : ICoverSource`

- [ ] **Step 1:** Write the failing tests:
  - Picker: `Sequential_ReturnsAtIndexAndAdvances` ([a,b,c], 1 gives (b,2)); `Sequential_WrapsAround` (2 gives (c,0)); `IndexBeyondCount_IsWrapped` (7 on 3 gives item 7%3); `Empty_ReturnsNull` (null,0); `Single_ReturnsItAlways` (also in random mode); `Random_NeverReturnsCurrentWhenAlternativesExist` (seeded, 200 runs, current=b).
  - FolderSource (temp dir): `ReturnsOnlyJpgPngWebp_Sorted` (b.png, a.jpg, c.webp, notes.txt, d.gif gives [a.jpg,b.png,c.webp]); `MissingFolder_ReturnsEmpty_DoesNotThrow`; `NullOrEmptyFolderPath_ReturnsEmpty`; `ExtensionMatchIsCaseInsensitive` (X.JPG).
- [ ] **Step 2:** Run `dotnet test`; expect FAIL. Implement both (picker: modulo for sequential, random excludes `currentPath` when more than 1 candidate; FolderSource: catch IO/permission exceptions, log a warning, return empty). Re-run; expect PASS. Commit: `feat: image picker and folder source`.

### Task 3: Jellyfin-facing: ContentArtworkSource and CoverApplier

**Files:** `Sources/ContentArtworkSource.cs`, `Services/CoverApplier.cs`.

**Interfaces:**
- Consumes: `ILibraryManager`, `IProviderManager` (or the 12.x equivalent), `IFileSystem`.
- Produces:
  - `class ContentArtworkSource : ICoverSource`: on-disk Primary/Backdrop image paths for items under the library, existing files only, capped at 200, ordinal-sorted.
  - `interface ICoverApplier { Task<bool> ApplyAsync(Guid libraryId, string imagePath, CancellationToken ct); Task<bool> RestoreAsync(LibrarySetting library, CancellationToken ct); Task BackupIfNeededAsync(LibrarySetting library, CancellationToken ct); }` and `class CoverApplier : ICoverApplier`.

- [ ] **Step 1:** Confirm against the 12.x packages: how to query items under a library (`InternalItemsQuery`, `Recursive = true`), how to read an item's image paths, how to set a library folder's Primary image from a local file, and how to refresh the image tag. Record the confirmed calls in code comments.
- [ ] **Step 2:** Implement `ContentArtworkSource`. Implement `CoverApplier`: `BackupIfNeededAsync` copies the current Primary image to `Plugin.DataFolderPath/backups/{libraryId}.ext` and stores the path (null if the library has none); `ApplyAsync` returns false instead of throwing if the library or file is missing; `RestoreAsync` returns false with no backup, otherwise re-applies the backup and clears `BackupImagePath`.
- [ ] **Step 3:** `dotnet build`; expect success. Commit: `feat: content source and cover applier`. (These need a real server to exercise; Task 5 covers them.)

### Task 4: RotateCoversTask

**Files:** `Tasks/RotateCoversTask.cs`, `PluginServiceRegistrator.cs`; test `RotateCoversTaskTests.cs`.

**Interfaces:**
- Consumes: `ICoverApplier`, sources by `SourceKind`, `ImagePicker`, `PluginConfiguration`.
- Produces: `class RotateCoversTask : IScheduledTask` (name "Rotate library covers", category "Cover Swapper", default `IntervalTrigger` of 30 min) with core logic `Task RotateAsync(PluginConfiguration cfg, CancellationToken ct)`.

- [ ] **Step 1:** Write failing tests with fake applier and sources: `EnabledLibrary_GetsNextImageApplied_AndIndexAdvances`; `DisabledLibrary_IsSkipped_AndRestoredOnceIfBackupExists`; `EmptyCandidates_SkipsWithoutApplying`; `ApplyReturnsFalse_ContinuesToNextLibrary`; `OneLibraryThrowing_DoesNotAbortOthers`.
- [ ] **Step 2:** Run; expect FAIL. Implement `RotateAsync` (per library: back up, get candidates, pick with the current image excluded, apply, store `NextIndex`, save config; each library in its own try/catch with logging). Register everything in DI. Run; expect PASS. Commit: `feat: rotate covers task`.

### Task 5: Settings page, restore endpoint, package, and real-server check

**Files:** `Configuration/configPage.html`, `Api/RestoreController.cs`, `Plugin.cs` (`GetPages`), `build.yaml`, `README.md`.

**Interfaces:**
- Produces: `POST /CoverSwapper/RestoreOriginals` (`[Authorize(Policy = "RequiresElevation")]`) which restores every library with a backup and returns the count.

- [ ] **Step 1:** Build the settings page (libraries via `ApiClient.getVirtualFolders()`; per library: enable, source, folder path, random; plus Save and "Restore originals"), the controller, and the packaging/readme.
- [ ] **Step 2:** `dotnet publish -c Release`, copy the DLL and `meta.json` to a Jellyfin 12 server's `plugins/CoverSwapper_<version>/`, restart. Verify: page loads; ContentArtwork library changes cover on manual task run and again on a second run; a 3-image folder source cycles in order; "Restore originals" brings back the original; a library with no images is unchanged.
- [ ] **Step 3:** Fix anything found. Commit: `feat: settings page, restore, packaging`.

---

## Self-review notes

- Spec coverage: interval, order, both sources, backup/restore, settings page, ABI target are all covered.
- Task 3 starts with an API-verification step because the Jellyfin 12 signatures weren't confirmed during design.
