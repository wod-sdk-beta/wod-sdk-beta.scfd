# scripts/brand/

The scripts that rebuild SCFD's SVG masters, export the product icons and every raster from them and verify all of
them. The artwork, its sizes and
its usage live in the brand guide, `product/brand/brand.md`. Each script runs from anywhere in the repository.

| Script | Does |
|---|---|
| `build-scfd-svg.py <scfd-master.png> <out-dir>` | builds the three SVG masters, `scfd-symbol.svg`, `scfd-lockup.svg` and `favicon.svg`, into `out-dir`: Relay from its constructed geometry, the lettering outlined from `product/brand/scfd-master.png` |
| `scfd_outline.py` | the lettering outliner the build imports: marching-squares contours and cubic Bezier fitting at native size |
| `export-scfd-brand.sh [out-root]` | exports from the SVG masters the four product icons in `product/brand/icons/` and the rasters: the favicon PNG fallbacks, the iOS touch icon and the review sheet. Without `out-root` it overwrites the committed files; with one it writes the same repository paths under `out-root` |
| `render-scfd-brand.mjs <repo> <out-root>` | the exporter the export calls: each icon as the master's paths with its theme's fills written in and no style block, and one Chromium page per raster, at the file's path, pixel size, palette and background |
| `verify-scfd-brand.sh` | replays the build and the export into a temporary directory and compares them with the repository: SVGs byte for byte, rasters by decoded RGBA pixels; exits non-zero on any difference or missing file |

## Run

```sh
python3 engineering/scripts/brand/build-scfd-svg.py product/brand/scfd-master.png /tmp/scfd-svg   # then copy the SVGs
bash engineering/scripts/brand/export-scfd-brand.sh                                               # rewrite icons, rasters
bash engineering/scripts/brand/verify-scfd-brand.sh                                               # replay and compare
```

After an SVG master changes, run the export, then the verify, and record the new hashes in the brand guide. Icons,
logos and illustrations ship as SVG; a raster is exported only where a platform reads no SVG.

## Runtime dependencies

- Python 3 with Pillow, for the build's lettering outline and the verify's pixel comparison.
- Node with `@playwright/test` from `apps/web`'s `node_modules` (`pnpm install` in `harvest.frontend-services`) and
  Playwright's Chromium (`pnpm exec playwright install chromium` in `apps/web`). The renderer resolves Playwright from
  `apps/web/package.json`.
- A raster is identical only from the same Chromium build: after a Playwright upgrade, the verify can report pixel
  deltas until the export runs again.
