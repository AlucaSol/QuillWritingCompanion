# TyperMan artwork workflow

Create artwork externally and place each original at **Character/{State}/sheet.png**. Do not edit generated frames by hand. The app consumes embedded processed resources only; it never reads this folder.

## Source contract

Use full-colour PNG with genuine alpha transparency. Prefer a square 1024, 1536 or 2048 pixel sheet; other sizes up to 8192 pixels per side are supported. Grids are 1×1, 2×2, 3×3 or 4×4. Cells are read left to right, top to bottom using one-based indices. Rounded proportional boundaries cover dimensions such as 1024/3 without gaps.

Supply complete scenes initially: mushroom, desk, chair, writing equipment and decorations. Keep subject scale, canvas placement and desk baseline consistent across all states. Leave approximately 5–10% transparent safety padding inside each cell. Do not include numbers, borders, grid lines, captions or a painted checkerboard. Artwork should be smooth storybook illustration, not pixel art.

The importer preserves aspect ratio and uses one common scale for all selected cell/crop canvases. It never fits or centres individual visible silhouettes. Different poses retain their intended motion. All output frames share a square 256 pixel canvas at 96 DPI. ArtworkStates.DefaultFrameSize defines this centrally; a conflicting per-animation outputFrameSize is rejected. The entire cell, including transparent padding, is uniformly resampled. Odd grid dimensions use rounded proportional boundaries and one common scale, with at most one source pixel of canvas padding difference.

## Tasks

Use the VS Code menu **Terminal → Run Task**, then select the task name; do not type the label (or the word Run) into PowerShell. To update the standalone executable, import first and then run publish.ps1. Import Artwork and Run launches the development build; an older published executable remains unchanged until republished.

The current Typing sheet uses a 2×2 grid and frameOrder [1,2]. Runtime Typing now advances once per recognised writing input, with no continuous frame timer. Each genuine state transition resets the frame cursor. SpeedTyping and SleepingTyping also advance only on writing inputs. Paused tracking and hidden Library views do not advance it. The development preview retains timed playback for inspecting the source poses.

In VS Code select **Terminal → Run Task**:

- **TyperMan: Import Artwork** processes changed inputs and skips verified unchanged outputs. It does not launch the app.
- **TyperMan: Rebuild All Artwork** forces processing of available sources.
- **TyperMan: Validate Artwork** processes into disposable staging and reports problems without changing generated application assets.
- **TyperMan: Preview Artwork** opens a development-only viewer with a state selector and checkerboard background. It uses the same playback code, order and durations as the application.
- **TyperMan: Import Artwork and Run** imports, then builds/runs only if import succeeds.
- **TyperMan: Build / Run** and the Debug launch use previously processed assets without importing.

Terminal equivalent:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/artwork.ps1 -Mode Import
powershell -NoProfile -ExecutionPolicy Bypass -File tools/artwork.ps1 -Mode Rebuild
powershell -NoProfile -ExecutionPolicy Bypass -File tools/artwork.ps1 -Mode Validate
powershell -NoProfile -ExecutionPolicy Bypass -File tools/artwork.ps1 -Mode Preview -Animation Typing
dotnet run --project tools/TyperMan.ArtworkImporter -c Release -- --root . --validate
```

Scripts use the workspace SDK when present. Debugging requires the VS Code C# debugger. After importing, rebuild or run publish.ps1 to embed new assets. An existing executable keeps its old artwork until republished.

## Initial settings

| State | Grid | Frame duration | Mode |
|---|---|---|---|
| Idle | 2×2 | 250 ms | Loop |
| Typing | 2×2 | 125 ms | Loop |
| SpeedTyping | 2×2 | 83 ms | Loop |
| Sleeping | 2×2 | 500 ms | Loop |
| SleepingTyping | 2×2 | 200 ms | Loop |
| Resting | 2×2 | 350 ms | Loop |
| Celebration | 2×2 | 125 ms | Once |

Each directory includes its own specification and import.json. Missing sources are optional in these starter configurations, produce warnings and retain working assets/fallbacks. Set required=true to treat a missing source as an error.

## Configuration

All properties use ordinary JSON. Unknown animation names, invalid grids and invalid frame references are errors.

- schemaVersion: 1.
- animation: exact state name matching the containing folder.
- sourceFile: PNG filename inside that folder, normally sheet.png.
- grid.columns / rows: equal integers from 1 through 4.
- grid.marginLeft / marginTop / marginRight / marginBottom: nonnegative source pixels inside sourceCrop.
- grid.spacingX / spacingY: nonnegative source pixels between cells.
- grid.offsetX / offsetY: signed source-pixel grid shifts.
- sourceCrop: optional {x,y,width,height} rectangle in absolute source-image pixels.
- outputFrameSize: must equal the central ArtworkStates.DefaultFrameSize (currently 256); per-state mismatches fail validation.
- frameDurationMs: 16–60000 milliseconds.
- frameOrder: one-based cell references, with omissions and repeats allowed; at most 256 playback entries.
- loopMode: Loop, PingPong, Once or HoldLastFrame.
- alignment.offsetX / offsetY: signed processed-output pixels, right/down positive.
- frameOverrides: entries with frame, optional crop, offsetX, offsetY and durationMs. Crop rectangles use absolute original-image pixels. Frame offsets add to animation offsets.

Example correction:

```json
"frameOrder": [1, 2, 3, 5, 3, 2],
"frameOverrides": [
  { "frame": 3, "offsetX": -2, "offsetY": 4 },
  { "frame": 5, "durationMs": 250, "crop": { "x": 341, "y": 341, "width": 342, "height": 342 } }
]
```

For a static image, use grid columns=1, rows=1 and frameOrder=[1]. No playback timer runs for one entry. To change 2×2 to 3×3, change both grid values to 3 and replace frameOrder with the desired indices from 1 through 9.

Loop repeats the explicit order. PingPong traverses that order forward and backward without repeating endpoints: [1,2,3] becomes [1,2,3,2]. Repeated indices within the configured order remain intentional. Once plays the sequence once, returns to its first pose and stops. HoldLastFrame plays once and stops on the last pose. These are import/preview settings. At runtime, CharacterAnimationConfig sets Idle and Celebration to 2 FPS, all three typing states to keypress-driven looping, and Celebration to hold its final frame until the two-second state deadline. Sleeping and Resting retain their imported settings. The character controller governs state changes; the manifest and processed artwork are unchanged.

One sheet per state is supported in this version. The runtime manifest already represents independent frame resources, leaving room for later multi-sheet input without changing playback. Furniture and Library folders are reserved; this importer does not process those layers yet.

## Outputs and review

Processed PNGs and animations.json live in src/TyperMan/Assets/Generated. The manifest contains playback metadata, not crop instructions or player state. Track these generated resources in source control. Source images are never altered.

Repository-local .artwork-cache contains fingerprints, import-report.json, validation-report.json and previews/{State}.png contact sheets. Reports identify frame counts, skips, missing artwork and warnings. These files and the preview utility are excluded from the app. Contact sheets show explicit playback order with source cell labels.

Fingerprints include source/configuration bytes and the processing version. Cached output hashes detect missing or changed generated files. Processing happens in staging; any validation failure prevents the entire asset update. Successful imports replace the generated tree, removing obsolete frames only for changed states and preserving unrelated resources. A previous snapshot permits recovery after an interrupted directory swap on the next import. Avoid concurrent builds during import; import processes use an exclusive lock.

## Errors and warnings

- Missing required PNG / unreadable PNG: check filename and export format.
- No alpha: re-export genuine transparency externally. A checkerboard drawn into pixels is opaque. No colour-key or automatic background removal is performed.
- Empty selected frame: omit it from frameOrder or correct the crop.
- Invalid crop or index: use original image coordinates and one-based cell indices.
- Boundary warning: inspect clipping and provide safety padding.
- Size/position warning: inspect visible bounds; adjust offsets or regenerate the artwork.
- Duplicate warning: exact processed duplicates are detected. Similar-but-not-identical poses still need visual review.

Warnings do not reinterpret the illustration. Cap shapes, faces, colours, extra limbs and changing furniture require external correction. Automatic subject alignment is intentionally absent.

## Runtime and fallback

The application reads embedded PNGs and the manifest. Frames are decoded lazily, frozen, cached per process and reused. At most 16 unique frames per animation are supported. A 256 pixel frame is approximately 256 KiB before WPF overhead; use higher resolutions selectively.

Missing Typing falls back to Idle; SpeedTyping to Typing; SleepingTyping to Sleeping; Resting and Celebration to Idle. Missing Idle and Sleeping retain the pre-existing artwork, preserving the sleeping distinction. Imported states take precedence. Celebration keeps its existing overlay. Hidden Library scenes stop sprite advancement.

All states share the home image rectangle, bottom anchor and smooth HighQuality scaling. Future furniture layers can be placed around that image beneath the existing particles; no scene layers are required now.

Player saves remain in LOCALAPPDATA/TyperMan. Factory reset does not touch source artwork, generated resources, import metadata or the executable.


## Alignment verification

After Import or Rebuild, open .artwork-cache/previews/alignment.png. Every source cell appears, including unselected Typing cells 3 and 4, on a checkerboard with square bounds, centre guides and an 80% baseline. Guide lines never enter runtime assets. Diagnostic cell PNGs live under .artwork-cache/previews/alignment; only playback-selected frames are embedded. All current sheets use 2x2 grids, no margins, spacing, crop overrides or alignment offsets. Other grid sizes and explicit manual corrections remain available for future artwork.
