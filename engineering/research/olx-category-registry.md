# OLX.uz category registry

*Last updated: 2026-12-09*

The 2026-11-29 read of OLX.uz's category list (917 categories at depths 1-4) seeded
[`OlxCategories.External.cs`](../codebase/scfd.backend-services/sources/Olx/OlxCategories.External.cs) and
[`OlxExternalCategoryType.cs`](../codebase/scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs), which are now the
source of truth: an OLX change is a hand edit of both, matched by route. The code keeps each category's route and its
Russian label (the member's summary); the OLX ids and uz labels below are the read's record, not code. This page records
that read and its checks.

## Source

- read: `window.__PRERENDERED_STATE__.categories.list` of `https://www.olx.uz/oz/adding/` (uz) and
  `https://www.olx.uz/adding/` (ru), 2026-11-29.
- key: our English kebab-case path from the meaning, `real-estate/apartments` (the enum member is this path in PascalCase,
  `RealEstateApartments`); each segment matches
  `[a-z0-9]+(-[a-z0-9]+)*`, and parent and depth follow from it. A repeated sibling segment gets `-{code}` appended,
  underscores as hyphens.
- route: OLX's own `normalizedName` codes along the path, `/nedvizhimost/kvartiry/`, stored per node.
- OLX id: the category's native id; it survives a rename of the code.
- labels: OLX's uz and ru names, runs of whitespace collapsed.
- picker: `no` marks a category hidden in the post-ad picker (`isAdding=false`); it still has a route and ads.

## Cross-checks against the picker UI, 2026-11-29

| Parent | UI items | Data items (in picker) | Names, order and leaf/chevron match |
|---|---|---|---|
| Elektr jihozlari | 13 | 13 | yes |
| Ko'chmas mulk | 6 | 6 | yes |
| Xizmatlar | 23 | 23 | yes |
| Telefonlar | 6 | 6 | yes |

## Links

- route: `/` + OLX's code path + `/`, stored per node, not derived from the key; full URL = `https://www.olx.uz` +
  route. The category list holds no URL field; each checked page's `<link rel=canonical>` equals the derived path,
  underscore codes (`walkie_talkies`, `desktop_pc`) included.
- city: OLX appends the location code as one more segment after the category path:
  `/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/` (adapter, depth 3),
  `/nedvizhimost/posutochno_pochasovo/tashkent/` (adapter, depth 2),
  `/oz/elektronika/kompyutery/nastolnye/desktop_pc/tashkent/` (checked, depth 4, heading `Sistemali blok Toshkent`).
  `tashkent` is the city; the region is `toshkent-oblast` (breadcrumb). Depth 1 + city was not loaded.
- `/oz/`: a prefix before the whole path that switches the page to Uzbek (Latin), same category and ads. Pages declare
  `hreflang` ru-UZ = no prefix, uz-UZ = `/oz/` + the same path. Routes here are the Russian (no-prefix) form.

### Browser checks, 2026-11-29

Pass = no 404, no redirect (final path and canonical equal the link), heading names the category, ad cards listed.

| Link | Depth | Heading | Result |
|---|---|---|---|
| `/elektronika/` | 1 | Бытовая техника (SEO heading; category Электроника) | pass |
| `/nedvizhimost/` | 1 | Недвижимость в Узбекистане | pass |
| `/transport/` | 1 | Продажа транспорта | pass |
| `/dom-i-sad/` | 1 | Товары для дома и сада | pass |
| `/uslugi/` | 1 | Оказание услуг | pass |
| `/detskiy-mir/` | 1 | Продажа детских товаров | pass |
| `/zhivotnye/` | 1 | Продажа животных | pass |
| `/rabota/` | 1 | Работа в Узбекистане | pass |
| `/moda-i-stil/` | 1 | Мода и стиль | pass |
| `/hobbi-otdyh-i-sport/` | 1 | Хобби, отдых и спорт | pass |
| `/nedvizhimost/kvartiry/` | 2 | Квартиры в Узбекистане | pass |
| `/elektronika/telefony/walkie_talkies/` | 3 | Рации | pass |
| `/elektronika/kompyutery/nastolnye/desktop_pc/` | 4 | Системный блок | pass |
| `/elektronika/kompyutery/nastolnye/all_in_one_pc/` | 4 | Моноблок | pass |
| `/dom-i-sad/predmety-interera/dekor-okon/curtains/` | 4 | Шторы, тюли, портьеры | pass |
