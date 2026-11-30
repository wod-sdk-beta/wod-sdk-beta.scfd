# WoW2 SCFD

SCFD stands for **Source Collection and Feed Delivery**. It collects from scheduled sources, normalizes records and
delivers updates to connected products. Its source readers and opt-in egress ship in the same image.

## Naming

| Surface | Name |
|---|---|
| Platform catalog, wordmark and standalone demo | SCFD |
| Full product name | WoW2 SCFD |
| Solution | `Scfd.BackendServices.slnx` |
| Deployed host | `Scfd.Api` |
| GitHub checkout | `wow-two-sdk-beta.scfd` |
| SDKs | `WoW2.Sdk.Beta.Be.Scfd.*` · `@wow-two-beta/fe-scfd` |
| Deployment ID | `harvest` (`scfd` after the deployment cut-over) |

The integration vocabulary uses `Scfd` for C# symbols and configuration keys, `SCFD_` for environment variables and
`scfd` for the migration set and database schema; the deployment and Identity IDs keep `harvest` until the cut-over.
The shared Rider project dictionaries accept `scfd` in folder and solution views.

## Artwork

![SCFD](../../engineering/codebase/scfd.frontend-services/apps/web/src/presentation/console/assets/scfd-lockup.svg)

**Relay** is the SCFD symbol. Its offset shapes meet along a diagonal gap to suggest the handoff of collected records
to subscribers. The horizontal logo pairs Relay with the existing uppercase SCFD lettering.

The master is **vector**: the three SVG files below hold editable paths and no embedded bitmap. Relay is constructed,
not traced. Its edges are straight and run on two angles: 66.5° for the outer sides and 57.5° for the diagonal cuts.
The two diagonal gaps are 53.5 units wide. In the 1,024 frame, the visible width `D` is 890. Every angular join has
a `D / 16` (55.6) radius. The two profile curves, top left of the navy shape and bottom right of the green shape, have
a `3D / 16` (166.9) radius. The edge positions were measured from the raster mark. The lettering is the approved
raster lettering, outlined at its native size. Its typeface is not identified, so no editable font lettering exists
yet.

| Composition | Export | Placement |
|---|---|---|
| Symbol | [scfd-symbol.svg](../../engineering/codebase/scfd.frontend-services/apps/web/src/presentation/console/assets/scfd-symbol.svg) | 1,024 square frame, which matches the favicon. The console draws it inline at 28 CSS px |
| Horizontal logo | [scfd-lockup.svg](../../engineering/codebase/scfd.frontend-services/apps/web/src/presentation/console/assets/scfd-lockup.svg) | 718 × 168 frame with `<g id="symbol">` and `<g id="lettering">`. The console draws the lettering inline |
| Favicon | [favicon.svg](../../engineering/codebase/scfd.frontend-services/apps/web/public/favicon.svg) · PNG fallback [Light](../../engineering/codebase/scfd.frontend-services/apps/web/public/favicon.png) · [Dark](../../engineering/codebase/scfd.frontend-services/apps/web/public/favicon-dark.png) | The SVG switches to the dark palette through `prefers-color-scheme`. The 256 × 256 PNGs are exports of `favicon.svg`, linked only for browsers without SVG favicons |
| Product icons | Symbol [Light](icons/short-colored-light.svg) · [Dark](icons/short-colored-dark.svg) · Logo [Light](icons/full-colored-light.svg) · [Dark](icons/full-colored-dark.svg) | The icons Wheelhouse reads, exported from `scfd-symbol.svg` and `scfd-lockup.svg`. Each is self-contained and carries its theme's fills, with no style block, custom property or `prefers-color-scheme` |
| Touch icon | [180 × 180 PNG](../../engineering/codebase/scfd.frontend-services/apps/web/public/apple-touch-icon.png) | Dark-surface mark on an opaque evergreen tile, exported from `scfd-symbol.svg` |

The three SVG masters fill through the classes `ink` and `accent`, which read `--scfd-ink` and `--scfd-accent`. The
light palette is the fallback, so one file serves both themes when the host sets the two properties. The product icons
do not: each theme's file carries its own fills.

`ScfdLogo.vue` draws the logo inline from these files. The symbol is one 28 CSS px element at the same place in the
collapsed rail and the expanded sidebar. The expanded sidebar adds the lettering beside the symbol, at the symbol's
scale and with the lockup's spacing. The connection screen draws the same pair 38 CSS px high.

Keep at least one quarter of the visible mark height around the logo. The light theme uses navy `#23324F` and
deep green `#0D7350`. The dark theme uses off-white `#F5FCF9` and mint `#67E1AB`. The standalone mark keeps both
shapes distinct in the 16 CSS px favicon slot.

![Light and dark review](review/scfd-review.png)

The review is a check sheet, not a shipped asset. It renders the SVG logo at 28 CSS px high and the SVG standalone mark at 16, 20, 24 and 32 CSS px.

## Source and exports

The three SVG files are the only masters, and every raster below is exported from them. The vector master files and
their SHA-256 hashes:

- `scfd-symbol.svg`: `f3b0a25e74be4a4e612c40f7a473115c53699c5d5b730d6d86cd57ed1efd9067`;
- `scfd-lockup.svg`: `8db30db577bc4c9315f760561b555207d0fa74555d7077d5258dd74b950e7d05`;
- `favicon.svg`: `aa4043632a34164d1b7a303c13627323b42bbd415afc0159672f311c738a4457`.

In the lockup, the symbol group maps the 1,024 frame's 900 × 693 crop at 61,166 to 200 × 154 at 0,7. The lettering
group maps the lettering source's 1,264 × 384 crop at 839,191 to 474 × 144 at 244,12. Both mappings match the former
raster logo export.

Icons, logos and illustrations ship as SVG. The product icons in `icons/` are SVG exports of the masters: the master's
paths unchanged, its style block dropped and each `ink` and `accent` class replaced by the theme's fill.

| Icon | Source | Fills | SHA-256 |
|---|---|---|---|
| [short-colored-light.svg](icons/short-colored-light.svg) | `scfd-symbol.svg` | `#23324F` · `#0D7350` | `e3e1217e5f3b5aa3a70ae1f20edd40cebe37ba5c8eab422aeedfe6c5ba59ea21` |
| [short-colored-dark.svg](icons/short-colored-dark.svg) | `scfd-symbol.svg` | `#F5FCF9` · `#67E1AB` | `a8fe8e14edeb64b9dff675f32368812745c739cb81d563da1e4039f7bfca0e9b` |
| [full-colored-light.svg](icons/full-colored-light.svg) | `scfd-lockup.svg` | `#23324F` · `#0D7350` | `983ff40e8b41625e5d73a16fae5e12c5b912c17507bc7a2ba29ac60e790fef4f` |
| [full-colored-dark.svg](icons/full-colored-dark.svg) | `scfd-lockup.svg` | `#F5FCF9` · `#67E1AB` | `d4d9c650f80b11e04aca52cc4b425a000eaba08849c224c8caf605ee34494276` |

A raster ships only where a platform reads no SVG: the iOS touch icon, and the favicon PNGs that `index.html` links
after `favicon.svg` as the fallback for browsers without SVG favicons. The review sheet is a raster check image, not an
asset. Chromium renders each from its SVG master at the file's own pixel size, with no rescaling.

| Raster | Size | Source | Rendering | SHA-256 |
|---|---|---|---|---|
| [favicon.png](../../engineering/codebase/scfd.frontend-services/apps/web/public/favicon.png) | 256 × 256 | `favicon.svg` | light colour scheme, transparent | `52fdc4eadef8526c44afed40b96ceb79f0f69c8ee713be9f9fd8576c90f531cc` |
| [favicon-dark.png](../../engineering/codebase/scfd.frontend-services/apps/web/public/favicon-dark.png) | 256 × 256 | `favicon.svg` | dark colour scheme, transparent | `197929cf2f809bc8abff4b855b4d306caec8f9634678fc0a6d96b17d84715906` |
| [apple-touch-icon.png](../../engineering/codebase/scfd.frontend-services/apps/web/public/apple-touch-icon.png) | 180 × 180 | `scfd-symbol.svg` | dark palette, 144 × 144 at 18,18 on an opaque `#182520` tile | `db34d42ac8a8896eeeabe1cd017bda3103163cbf4a199dce2e59e7d53252a5e2` |
| [scfd-review.png](review/scfd-review.png) | 460 × 120 | `scfd-lockup.svg` · `scfd-symbol.svg` | the review sheet above, on `#FFFFFF` and `#17231E` | `199053b9de0730e0ffd96685e4107b48d9877ea6a35f30668a1930a8e51ba177` |

The [brand scripts](../../engineering/scripts/brand/brand.md) rebuild the SVG masters, export the icons and the rasters
and replay all of them. The export needs Node with `apps/web`'s Playwright and its Chromium; the build and the verify need Python 3 with
Pillow. Without an argument, the export overwrites the files above. The verify rebuilds them into a temporary
directory and compares the SVGs byte for byte and the rasters by decoded pixels:

```sh
bash engineering/scripts/brand/export-scfd-brand.sh
bash engineering/scripts/brand/verify-scfd-brand.sh
```

The raster sources below are the original generation. They drive no export now. The SVG build still outlines the
lettering from the lettering source, and Relay's edge positions were measured from the Relay raster.

The [Relay raster master](scfd-relay-master.png) is the original 1,254 × 1,254 generation.
Its SHA-256 is `f18b0a28ed718d6d677d0e052952954d1671a945cb5c511f8c0938aca5e6d0b6`.
The [lettering source](scfd-master.png) is the original 2,172 × 724 SCFD raster with SHA-256
`ca0f4e542eab78c675957112d16d051c23671bf54d2ce9a8a8687e504b4bfeef`.
