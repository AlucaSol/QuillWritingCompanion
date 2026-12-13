# Published book artwork

All PNG files directly in `Artwork/Books/` are imported by the existing artwork tasks. The supplied set is book1.png through book5.png. This directory takes precedence over legacy Book*.png files in Artwork/Library; the old generated book fallback is removed when supplied artwork is available.

Source files are never modified. Outer transparent padding is removed offline; the visible image is uniformly downsampled to at most 512 pixels on its longest side, preserving alpha and proportions. Bookshelf and mushroom processing/coordinates are unchanged. Processed PNGs and their manifest are embedded in TyperMan.exe. No source Artwork directory is needed after publishing.

Artwork identifiers are normalized relative paths such as `books/book1.png`. Generated filenames derive from those identifiers, rather than a variant's position in a sorted list. Adding another image does not rename existing assets. Keep source filenames stable once used in saved games.

Publication chooses one available illustration randomly and stores its identifier in the manuscript's BookArtworkId field. Reopening the library or restarting does not reroll it. Existing published records without an identifier receive a one-time saved assignment. If an assigned source is later removed from a build, the renderer uses a deterministic available substitute while retaining the saved identifier, allowing the original appearance to return when that asset is restored.

Use **Terminal > Run Task > TyperMan: Import Artwork**, then build/run or publish. **TyperMan: Preview Library** remains isolated from real game data. Snapshots are in `.artwork-cache/previews/library/`.
