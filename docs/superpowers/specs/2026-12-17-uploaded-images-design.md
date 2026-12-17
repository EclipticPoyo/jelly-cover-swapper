# Uploaded images source (replaces the server folder path)

Approved by the owner 2026-12-17. Ships as v0.3.0.0 together with the template-button alignment fix (already committed on branch `settings-fixes`).

## Intent
The owner wants to supply their own cover images through the plugin page, one at a time or as a zip, instead of typing a server folder path. With one image it just stays as the cover; with two or more it rotates.

## Behaviour
- The "Folder of images" source and its path box are removed; **Uploaded images** replaces it. Keep the enum value `SourceKind.Folder` (= 1) so saved configs still load; only the UI text and behaviour change.
- Per library, images live in `<plugin data>/covers/<libraryId>/`. Stored names are server-generated (`<ticks:D19>-<guid8><ext>`, so name order is upload order). Original names are never used on disk.
- One endpoint accepts a raw body plus `?name=`: a zip (detected by `PK` magic) is unpacked, keeping only decodable jpg/png/webp entries; anything else is treated as a single image. Routes (admin only, `RequiresElevation`): `POST CoverSwapper/Images/{libraryId}`, `GET CoverSwapper/Images/{libraryId}` (list), `GET .../{name}/Thumb` (small JPEG), `DELETE .../{name}`. Requested names are validated against the directory listing.
- Limits: image 20 MB, zip 100 MB and 200 entries, 200 images per library. Every image must decode with SKCodec. Zip entries are never written by their own paths (no traversal).
- Rotation is unchanged: one candidate applies once and stays (existing `Count == 1 && path == LastImagePath` rule); two or more rotate sequentially or random. Apply template stays artwork-mode only.
- Page: for a library on Uploaded images, an "Add images" button (multiple files and `.zip`), thumbnails with delete buttons, error text on rejected uploads.
- Migration: the first time v0.3.0.0 runs, a library with a `FolderPath` has its images copied into its uploads folder and `FolderPath` cleared. An unreadable folder is logged and the library keeps what it has. Never delete the source files.
- `FolderSource` is replaced by an `UploadedSource` that lists the library's directory.

## Non-goals
Reordering images, per-image options, a template on uploaded images, storing images in Jellyfin metadata or the config file.

## Test notes
Zip with non-image entries, nested folders, a `../x.png` entry, over-limit sizes, a corrupt image, a non-zip non-image file, deleting down to zero images (library keeps its last cover, no crash), single image stays put, migration with a good and a missing folder.
