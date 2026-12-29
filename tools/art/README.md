# Art tools

`fit_spritecook_image.py` crops/fits downloaded art to exact project sizes.
`finish_ui_batch.py` belongs to
the deleted 2026-11-12 UI batch (its crops and asset IDs no longer apply); do not run it as is.

## Adventurer-plan tools (2026-11-13)

These make one paid generation cover many files, or make files with no generation at all.
Each image's `method` in `docs/art_regeneration.json` says which tool makes it (see
`docs/ART_REGENERATION.md`, "Methods"). They read local files only and spend no credits.
Run each with `uv run --system-certs --no-project --with pillow python tools/art/<tool>.py --help`.

- `slice_sheet.py`: cuts a 2x2 (4K scene) or 3x3/4x4 (2K sprite) grid sheet into exact-size files. It removes the gutter where cells bleed, keys out the magenta background, trims sprites, and fits with `fit_spritecook_image.fit`. Base plates are flattened to opaque.
- `derive_layers.py`:
  - `lights` makes a strictly 0/255-alpha lights layer from the bright, saturated pixels of a layer.
  - `aftermath` grades an environment layer into its aftermath version, with a repeatable seed for the embers.
  - `drone` places the `vanguard` idle frame inside the deployment drone box.
  - `icon` writes the ICO and SVG favicon from the icon PNG.
- `compose_poses.py <spec.json>`: builds a cutscene pose sheet (512 cells, feet on the pivot) from Phase 1 atlas frames plus trimmed pose images, following a JSON layout spec. An image cell's `"scale": N` forces a whole-number enlargement. Phase 3 uses 4, the Phase 1 sprite density, for crouch and kneel poses, which matching the standing idle height would blow up.
- `snap_pixels.py`: turns a SpriteCook raw 2K image into real pixel art at an exact size.
  - Steps: an optional background key (magenta, including dark fringe, or white flood-filled from the border), a palette quantize, block mode down to a logical grid (for example 480x270), then an exact nearest upscale (4x to 1920x1080).
  - Options: `--offset` shifts the result; `--opaque` flattens base plates.
  - Use it on `raw_url`, because SpriteCook's own pixel snap fails on 2K sheets.
  - `--crop X,Y,W,H` cuts one quadrant or pose cell out of a raw sheet first (Phase 3).
  - `--despill` (with `--key magenta`) also clears bright pink lamp halos that were blended into the key colour. Use it only on layers with no magenta art.
  - The palette is built from foreground pixels only, so a mostly-empty layer keeps its real colours.
  - `--opaque` output stays RGBA (alpha 255 everywhere), because the cutscene validators read only RGBA PNGs.
  - `--defringe N` (with `--key magenta`) clears N rings of magenta-tinted outline cells, dark ones included: the purple edge left where art was blended into the key. Phase 4 props use 2. Leave it off for violet art, whose own outline would be cleared.
- `derive_layers.py drone --sprite DRONE.png`: places a given drone sprite instead of a vanguard frame (used for Phase 2).
- `cut_ui_sheet.py RAW_SHEET .` (2026-11-15; needs Pillow, numpy and scipy): cuts the 2K UI sheet (SpriteCook asset `99c9f6ae…`) into the three `cyber_button_*.png` (nine-slice rebuilt to 800x140, keeping the 70/16 patch margins), `cyber_speech_frame.png` (512x320), `cyber_speech_pointer.png` (128x128, pointing left) and `assets/icons/axiom_force.png` (1254x1254). It snaps the sheet unkeyed to its 200x200 pixel grid and removes magenta only by flood fill from each element's border, so the hover button's magenta stripe stays. Then run `derive_layers.py icon assets/icons/axiom_force.png --ico assets/icons/axiom_force.ico --svg website/public/favicon.svg`.
- `pack_topdown.py`: builds `assets/world/operative_<n>.png` (4x8 frames of 96x128, feet on y=87) from south, north and west walk strips. East is mirrored from west and the diagonals reuse the side views.

Blender was retired on 2026-11-11. The Blender generators that used to live here (character sprites, menu backdrops, the Level 1 map, title logos and their shared render settings) were deleted with the art they made. New art comes from SpriteCook; see `docs/ART_REGENERATION.md` for what to remake and the "Art pipeline" rule in `CLAUDE.md`.

What remains:

- `pack_spritecook_character.py` packs SpriteCook pixel-art animation strips into `assets/characters/rendered/<id>_atlas.png`. The layout is 256x256 cells, eight frames per row, feet on y=224, one whole-number nearest-neighbour scale per character, and each row anchored on its first frame. It can also write the portrait by enlarging the base still. The game's `.frames` files are restored unchanged from `ca92679` and cut that atlas. Run it with `uv run --system-certs --no-project --with pillow python tools/art/pack_spritecook_character.py --help`.
- `capture_menu_backdrops`, `capture_character_renders` and `capture_operative_studies` capture the real menus in the original to `.validation/`.
- The hand-drawn study art, `prepare_campaign_shogun.py` and `capture_shogun_study` were deleted on 2026-11-12. Run them with a real rendering driver; headless mode cannot capture rendered UI. Use them to review SpriteCook art in place.

## Menu backdrop layers

`scripts/ui/animated_menu_backdrop` draws three 1920x1080 layers per menu with aspect-preserving overscan, gentle parallax, breathing illumination, rain and transit lights for the city, and scan arcs and data motes for the command bay. It loads `assets/images/menu_backdrops/<city|command_bay>_<base|structure|lights>.png` by path in `_ready`, skips any layer that is missing, and stops advancing when hidden. Disable the exported `motion_enabled` setting for a still backdrop.
