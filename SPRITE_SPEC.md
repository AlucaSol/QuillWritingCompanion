# TyperMan sprite-generation specification

Generate a cosy, minimalistic storybook illustration of a mushroom writer at a desk. Use rounded expressive forms, muted warm earthy colours, restrained shading and a clear small-scale silhouette. This is smooth full-colour artwork, not pixel art.

Deliver one square PNG named **sheet.png** for the requested animation state. Prefer 1536×1536 pixels; 1024×1024 and 2048×2048 are also suitable. Use genuine alpha transparency, never a painted checkerboard or solid-colour background.

Arrange equally sized square cells in the requested 1×1, 2×2, 3×3 or 4×4 grid. Frames read left to right, then top to bottom. Do not draw grid lines, borders, numbers, captions or labels.

Include the complete scene in each cell: mushroom, chair, desk, typewriter/laptop and any agreed decorations. Keep stationary furniture identical, the desk baseline fixed, and the character's overall scale and placement consistent across frames and states. Leave 5–10% transparent safety space around all visible artwork inside every cell. Never clip the character or furniture at a cell edge.

Create distinct useful poses with subtle movement and a natural loop. Do not change cap shape, face, proportions, colour palette or stationary objects between frames. Sleeping should read clearly as asleep. Celebration should be gentle and brief.

Current layouts: all seven states use 2×2 grids with four complete square scene canvases. A static illustration may use 1×1. State-specific requests may override these defaults.

Keep the original image transparent and unannotated. The developer will select usable frames and apply minor crop/timing/alignment corrections during import; the importer cannot repair artistic inconsistencies.
