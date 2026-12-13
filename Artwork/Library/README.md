# Library artwork and preview

The supplied `Bookshelf.png` is imported as a complete 1254 x 1254 transparent canvas. It is not trimmed, composited with books or redrawn. Source PNGs remain untouched. Generated assets are embedded under `src/TyperMan/Assets/Generated/Library/` and use 96 DPI. Ordinary application startup only reads embedded assets.

Run **Terminal > Run Task > TyperMan: Import Artwork** after changing library images. The existing Rebuild, Validate and Import Artwork and Run tasks also include the library. Import is incremental and transactional with character artwork; a critical error preserves existing generated resources. Publish afterward to update the standalone executable.

## Replaceable artwork

- `Bookshelf.png`: required to import a new shelf; preserve the complete square canvas, alpha and reference geometry. Current artwork is PNG, so no WebP conversion or additional decoder/runtime was needed.
- `Manuscript.png`: optional transparent loose-paper stack. Takes precedence over the previous vector illustration, now rendered offline to a fallback PNG.
- Published book PNGs now come from Artwork/Books (all five supplied images). Legacy Book*.png files here are used only if Artwork/Books has no PNGs. See ../Books/README.md for persisted random appearances and stable identifiers.

The paper illustration remains a temporary fallback. Supplied book illustrations now replace the old green hardcover fallback. Only outer transparent padding around paper/book assets is trimmed offline so their visible bottoms align with the shelf. The bookshelf canvas and all mushroom assets are never trimmed. Timings and character state settings are untouched.

For future WebP files, supply an exported transparent PNG; the current importer accepts PNG and introduces no new language or runtime dependency. The present supplied asset required no conversion.

## Coordinates

`src/TyperMan.Core/LibraryLayoutConfig.cs` holds all geometry in the complete 1254 x 1254 artwork coordinate space. One WPF Viewbox uniformly scales the shelf, contents and tooltip hit areas together. No visible-bounds coordinates or per-object DPI compensation are used.

| Region | Left | Right | Top | Baseline |
|---|---:|---:|---:|---:|
| Active manuscript | 550 | 960 | 85 | 280 |
| Reserved upper shelf | 330 | 920 | 420 | 550 |
| Middle books | 330 | 920 | 625 | 830 |
| Bottom books | 330 | 920 | 900 | 1065 |

Manuscript centre X=755, maximum size 320 x 170. Book maximum size 86 x 150; each slot has 6 units of horizontal safety padding on each side. Both book rows share the same effective size limits, reduced if the configured slot width or shelf height requires it. The supplied baselines were verified visually; no adjustments were necessary.

There are six books per shelf and two published shelves: 12 visible books. For each local slot, centre X = left + (slot + 0.5) * shelf width / books per shelf. X subtracts half the uniformly fitted book width; Y is shelf baseline minus fitted height. Bottom fills first, then middle. The upper shelf is reserved.

## Saved records and replacement

`PublicationSequenceNumber` is an additive manuscript field stored in the existing gameplay JSON. Missing/duplicate numbers are assigned deterministically by publication date and ID, after any already assigned sequence numbers. Records lacking a date sort first by stable ID. Existing valid assignments and all original dates remain unchanged. New published records receive the next number through view-model observation; there is no publishing gameplay implementation here.

Slot = (sequence - 1) modulo capacity. Only the highest-sequence manuscript in each slot is displayed. Book 13 replaces book 1, 19 replaces 7 and 25 replaces 13. Other slots stay fixed. All records remain saved. AwaitingEditor and legacy Completed records are hidden; only the active WorkInProgress manuscript appears on top.

## Isolated development preview

Run **TyperMan: Preview Library** from VS Code. Select 0, 1, 6, 7, 12, 13, 24 or 25 publications; toggle the active manuscript and placement guides. The preview has its own in-memory fixture and never creates a gameplay view model, save service, keyboard hook or real published records. It is implemented in the test executable and is not included as a normal gameplay menu.

Terminal equivalents:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/library-preview.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/library-preview.ps1 -Snapshots
```

Snapshots are written to `.artwork-cache/previews/library/`. `books-13-guides.png` shows manuscript bounds, reserved shelf, slot boundaries, baselines and maximum book dimensions. The shelf PNG never contains debug labels or guides. The preview uses the same LibraryView and layout formulas as the application.
