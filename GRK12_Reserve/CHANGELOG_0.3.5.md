# GRK-12 0.3.5

## Shared weapon sprite atlas

- Added the 13-weapon JFIF atlas as a single asset under `content/Weapons`.
- Replaced per-weapon custom icon loading with one shared texture loaded once at bootstrap.
- Created the 13 weapon icon sprites directly from atlas rectangles at runtime; no individual sprite files are generated or required.
- Added row-major atlas mapping: PM, APS, AKS-74U, AK-74, Bizon, RPK-74, AS Val, KS-23, PKM, SVD, VSS, Groza, RPG-6.
- Converted the atlas's near-white JPEG background to transparency at runtime.
- Applied point filtering to preserve the coarse pixel-art edges.
- Kept vanilla donor icons as fallback if the atlas or an individual cell cannot be loaded; retained the previous AKS-74U PNG only as a legacy fallback.
- Existing vanilla weapon prefabs/models, floor visuals and audio remain unchanged. This atlas replaces the inventory/technology UI icon pair only.

## Validation

- Static source review only.
- Not yet built against the local Quasimorph game assemblies or tested in-game.
