# Letters artwork and templates

The supplied mailbox artwork now lives in `Artwork/Mailbox/`: `closed.png` is used when there are no unread letters, and `open.png` when unread letters are present. These files take precedence over the legacy filenames below. Use the ordinary artwork import task after replacing either PNG, then rebuild/publish. Transparency is preserved, and hovering only changes the cursor.

Supply these two transparent PNG files directly in this folder:

- `Mailbox_Empty.png`: closed rural mailbox, lowered red flag, no letters.
- `Mailbox_Mail.png`: open mailbox, raised vertical red flag, visible envelopes.

Use identical canvas dimensions, aspect ratio, mailbox scale and position for both images. Leave transparent safety padding. The importer checks matching canvas sizes and copies the PNGs without cropping or changing their alpha channel. Runtime displays both within the same 130 × 175 WPF rectangle with uniform scaling. Missing states use simple, replaceable WPF drawings; final illustrations have not been supplied.

In VS Code choose **Terminal → Run Task → TyperMan: Import Artwork**, then build or publish. **TyperMan: Import Artwork and Run** imports, builds and launches the development version. To update the standalone EXE, run `powershell -NoProfile -ExecutionPolicy Bypass -File .\publish.ps1` from the repository root. Normal application startup never runs the importer or reads this source directory.

The importer stages changes with the existing artwork transaction. Invalid mailbox canvases or template encoding fail the import without replacing working generated assets. Incremental imports skip unchanged files. As with optional character sources, temporarily removing a source retains its previously imported resource.

## Letter templates

Letter text now lives exclusively in [LetterTemplates](../../LetterTemplates/README.md). The artwork task validates and compiles its modular components into an embedded catalogue. The old empty template scaffold has been retired. Existing received letters retain their saved text.
