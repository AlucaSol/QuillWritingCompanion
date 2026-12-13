# Quill application icon

`Quill.ico` contains 16, 32, 48, 64, 128 and 256 pixel PNG-compressed RGBA images. It is both the project's native ApplicationIcon and an embedded WPF Resource. Every existing application window references its pack URI. Existing taskbar visibility, Alt+Tab behaviour and pin settings are unchanged; there is no system-tray feature to configure.

`Quill.png` is the transparent master, derived from `Artwork/Character/Idle/sheet.png` with the built-in imagegen tool. It is retained for development, not embedded separately or required alongside the EXE. Original gameplay artwork is unchanged.

Repackage the six ICO resolutions with `powershell -NoProfile -ExecutionPolicy Bypass -File tools/build-icon.ps1`, then build/publish normally. The packaging script uses native WPF imaging and preserves alpha.

Validation: the `--icon-smoke` test checks all six embedded sizes, alpha transparency and the icon on all five WPF windows. Native Windows resource inspection of the published EXE confirmed its six icon sizes. The initial exact-255 alpha assertion was adjusted to permit high-quality WPF resampling's 254 alpha rounding at smaller resolutions.

## Generation prompt

Edit the supplied TyperMan character sprite sheet into ONE application icon master image. Isolate Quill Bramblewick's head and mushroom cap ONLY, facing forward. Match the exact existing cosy illustration style, dark warm brown mushroom cap, three large cream spots, cream round face, two simple vertical brown eyes, soft subtle texture and bold clean silhouette. No body, arms, furniture, desk, laptop, chair, plants, text, badges or surrounding objects. Close the bottom of the cream face naturally with a rounded outline. Keep head and cap large and centred on a square canvas with a small transparent safety margin, recognisable at 16 pixels. Actual transparent background, no opaque rectangle, no checkerboard.
