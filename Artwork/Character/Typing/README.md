# Typing

Current supplied sheet: **2×2**, using only cells **1 and 2**. The runtime alternates these poses on each recognised WritingInput notification (letters, numbers and qualifying punctuation). It does not run a Typing frame timer. The generic development preview still uses the configured durations for visual review. Source transparency has been validated and the two processed frames are embedded after rebuilding.

The original suggested defaults below describe a future replacement sheet; the current import.json is authoritative.

Place externally created **sheet.png** here: a square RGBA PNG, initially a **3 × 3** grid with 9 cells read left to right, then top to bottom. Keep the same canvas, subject scale, anchor and desk baseline as every other state. Leave 5–10% transparent safety space within each cell. Do not include captions, borders, frame numbers or a drawn checkerboard.

Default playback: **125 ms per frame**, **Loop**. Default processed canvas: **256 × 256**. Edit import.json for different grids, usable cell order, durations, output size, crops or offsets; see [the artwork guide](../../README.md). Missing source artwork is optional until supplied; required=true makes its absence an error.

For a static image, set grid columns/rows to 1 and frameOrder to [1]. Use **TyperMan: Import Artwork** in VS Code, then **TyperMan: Preview Artwork** to inspect the result. Importing does not launch the app. This directory contains originals; generated frames are managed automatically.

