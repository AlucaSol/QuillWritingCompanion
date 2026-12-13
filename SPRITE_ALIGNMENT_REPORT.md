# Sprite alignment and rendering consistency

## Findings and corrections

SpeedTyping and Celebration still declared 3x3 grids with nine selected cells, while every supplied sheet is actually 1254x1254 with a 2x2 layout. The incorrect 418px cells cut through the intended 627px scenes and enlarged those fragments. Both configurations now use 2x2 with cells 1,2,3,4. Their timing and loop settings are unchanged. Typing intentionally retains [1,2]; all other states use all four cells.

Every existing configuration had zero grid margins, spacing, offsets and alignment offsets, with no source crop or frame overrides. Those settings were not responsible. No visible-content trimming, silhouette fitting or automatic character centring existed in the importer, and none was added. Alpha bounds remain validation information only.

The persistent HomeView Image previously used a 268x157 rectangle with Uniform stretch. For square frames it already displayed a 157px square, so this rectangle was not itself stretching those frames. It is now explicitly 157x157 device-independent pixels, centrally defined in CharacterRendering.DisplaySize, with fixed centre/bottom alignment, margin, Uniform stretch, Both stretch direction and HighQuality scaling. The 320x280 widget dimensions are unchanged. Windows pixel rounding may produce a fractional actual DIP size at some scaling levels; it is identical for all states.

SpritePlayer already updates only Image.Source through its shared frame event for timed, keypress and one-shot playback. State transitions do not change image geometry or transforms. Celebration translates only separate overlay particles; no character zoom or retained transform was found.

## Processing and resources

All generated runtime frames are 256x256, square, transparent, 96 DPI. ImportConfig rejects output sizes that differ from ArtworkStates.DefaultFrameSize, and rejects nonsquare source canvases. The importer uses actual image dimensions, deterministic proportional boundaries for odd dimensions, and one uniform cell-canvas scale. Full transparent padding is retained. Explicit crop/alignment corrections remain supported.

Processing version advanced to 2-common-canvas, invalidating older fingerprints. All seven sources were forcibly reimported, obsolete runtime frames were removed and the manifest regenerated. Runtime has 26 selected frames; development diagnostics have all 28 cells, including unused Typing cells 3 and 4. Runtime loading verifies common dimensions/DPI, caches decoded resources, and normalizes legacy fallback images to a square canvas once when needed. Normal startup does not run the importer.

Alignment preview: `.artwork-cache/previews/alignment.png`. Each animation is a labelled row with four full cells, checkerboard transparency, frame boundary, centre guides, an 80% horizontal reference and dimensions. Guides and unused cells remain development-only. Diagnostic frames are under `.artwork-cache/previews/alignment/`.

Visual inspection shows small source-art differences in furniture width, especially SpeedTyping versus Idle/Resting, and intended pose differences in sleep height and celebration arms. These are retained rather than automatically scaled or repositioned. All seven original PNG SHA-256 hashes were verified unchanged.

## Verification

Release build: zero warnings/errors. Full suite: 116 passed, zero failed, including Windows desktop smoke tests, fixed image/layout/transform checks across all embedded states and frames, source DPI equivalence (72/96/300), unchanged padding and marker positions despite different silhouette widths, 1024/1536/odd-dimension slicing, shared-size rejection, all-cell preview versus selected runtime frames, importer transactions/incremental caching, gameplay and animation-state regressions.

All seven sources validated without warnings. A subsequent incremental import correctly skipped all seven unchanged assets. The standalone executable is republished at `publish/win-x64/TyperMan.exe`; close older running copies before launching it. Gameplay rules, animation rates, saves, tracking privacy, developer controls and artwork source files were preserved. Mixed-DPI monitor transitions remain a hands-on hardware check.
