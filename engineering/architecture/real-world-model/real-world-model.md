# Real-world model

*Last updated: 2026-12-24*

> The real-world entities SCFD collects from -- organizations, platforms, accounts and posts -- and how SCFD's names map
> onto them. A living doc: it changes as the layers are broken into packages.

![Parties, platforms, accounts and posts](parties-platforms-posts.png)

Source: [parties-platforms-posts.html](parties-platforms-posts.html), rendered to PNG with `render-html.sh`.

---

## Layers

| Layer | Holds | Examples |
|---|---|---|
| Organizations | an organization -- a legal entity, keyed by an `OrganizationKey`, which can own other organizations; a brand, the name the public sees, carried by an organization; a person and a bot, software acting for an organization, wait in `## Later` | a designer; OLX Uzbekistan LLC; OLX; an autoposting bot |
| Platforms | products an organization runs: kind, market (country, language), surfaces, taxonomy | Instagram, Telegram, YouTube, OLX, Afisha, a news site, a party's own site |
| Presence | an account: an identity on one platform, owned by a brand or party, claimed or verified | `@brand` on Instagram, a Telegram channel, an OLX seller shop |
| Content | a post: anything published publicly -- a social post, channel message, article, video, event or listing | an OLX listing, an Afisha event |
| SCFD | follows public surfaces and collects their posts | OLX › Apartments for rent, a channel |

- each layer depends only on the layers above it

---

## Post roles

| Role | Is |
|---|---|
| Platform | where it is published |
| Publisher | the account it appears under |
| Author | a person, a bot, an editorial team or an automation |
| Subject | who or what it is about |

| Post | Platform | Publisher | Author | Subject |
|---|---|---|---|---|
| OLX listing | OLX.uz | a seller's shop | the seller | the apartment |
| Afisha event | Afisha | Afisha's own account | its editors | the organizer and the venue |
| Telegram post | Telegram | a channel | an admin or a bot | what the post announces |

- relations between posts: repost, forward, crosspost, reply, edit
- a private chat message is not a post
- lifecycle: published → edited → sold or expired → deleted
- visibility: public, members-only, private -- SCFD collects public posts only

---

## SCFD mapping

| SCFD | Real world |
|---|---|
| `ContentPublisher` | a brand, under its organization's key |
| `ContentSource` | an account or a website on a platform; a website's catalog sections are its pipelines |
| `PlatformInstanceType` | the platform, by kind (`Other` for a website), on ECA's `ContentSourceSpec` and on SCFD's `ContentSourceModel` |
| `ContentSourceCategory` | the platform's taxonomy |
| `PostAuthor` | the author |

---

## Gaps

Missing from the model:

- things as subjects: an event, an apartment, a product -- the entity layer
- on behalf of: an agency lists an owner's apartment, a bot posts for a company

Where SCFD differs from the model:

- no platform entity: OLX, Afisha and a news site are all `Other`
- `ContentPublisher` has no brand vs legal-entity split, no legal-entity link and no country
- categories hang on a source, but belong to the platform's taxonomy
- a post has an author, but no publisher account; its subjects are events and listings only
  ([subjects](../../development/subjects.md))

Later: places (venues, branches, coordinates), external ids per platform, media as assets, engagement snapshots,
sponsored posts.

---

## Packages

- one repository per layer (developer, 2026-12-10): `wod-sdk-beta.omd`, `wod-sdk-beta.platforms`, `wod-sdk-beta.posts`
- `wod-sdk-beta.countries` holds the countries an organization is registered in -- [countries](../../codebase/scfd.backend-services/to-extract/countries/countries.md)
- the social media vector keeps its own repository, apart from the platforms layer
- until each repository exists, SCFD holds it under `to-extract/` as a class library:
  [OMD](../../codebase/scfd.backend-services/to-extract/omd/omd.md),
  [platforms](../../codebase/scfd.backend-services/to-extract/platforms/platforms.md),
  [posts](../../codebase/scfd.backend-services/to-extract/posts/posts.md)
- each `to-extract` contract carries only what SCFD maps today; the rest waits in its lead doc's `## Later` (developer, 2026-12-11)
- SCFD carves out `IOrganization`, `IBrand`, `IPlatform`, `ITaxonomy` and `IPost`; the rest waits
  in each lead doc's `## Later`

---

## Open

- space -- where a post sits (a channel, a group, a catalog section); a post's URL pinpoints it, and a source's category
  may serve as its space
- a general organization layer beyond the web -- a hospital, a retail chain with stores and warehouses

---

## Points

The open questions, in order; the next chat starts at the first.

Confirmed 2026-12-11 and built in `to-extract/platforms` (`de4ab6c4`):
- `PlatformType` (5), `PlatformInstanceType` (9); `PlatformComponentType` moved to Platforms `## Later` 2026-12-11
- `IHasKey` on `IOrganization` (typed `OrganizationKey`), `IBrand`, `IPlatform` and the coming `ICategory`
- the `IPlatform` members

- [x] Platform records: each named network's to-extract package ships its own record, `InstagramPlatform` first; the other networks follow from `social-media.md` (developer, 2026-12-11); websites keep `PlatformInstanceType.Other` and a string key, never an enum member per site
- [ ] `ContentSource` shape: SCFD's own followed surface with `PlatformKey`, an optional `AccountKey` and an optional `CategoryKey` -- an OLX catalog section is not an account
- [x] Retire `PostSourceType`: a source's platform carries `InstanceType` -- agreed, after the Sources move (developer,
  2026-12-12); ECA's specs and SCFD's content sources take `PlatformInstanceType` (`Website` became `Other`), and
  `PostSourceType` is gone
- [x] `IBrand.OrganizationKey`: the organization behind a brand, non-null; `IPlatform.OrganizationKey`: the organization that runs it -- confirmed and built (developer, 2026-12-12)
- [x] An organization's legal identity moved to OMD `## Later` (developer, 2026-12-11)
- [ ] `ITaxonomy` and `ICategory` members; categories move from the source to the platform's taxonomy
- [ ] `IPost` members: `PlatformKey`, `AccountKey`, `Url` and `PublishedAt?`; author and subject later
- [ ] Name clash: the post role "Publisher" is the account, while SCFD's `ContentPublisher` is the brand
- [ ] Spec validators: required or not
- [ ] Extraction order of the `to-extract` packages
- [ ] The `DbContext` exception to contract-first
- [ ] The name of the extracted repository for SCFD's base layer (publisher, source, category, read brokers), after the platform layer
- parked: post envelope A/B, URL path combiner, space

Beyond the model:
- [x] SCFD's own WoD rename and core re-pin (lane `L5` handed it to SCFD), applied 2026-12-12
  ([v0.4 Iteration 20](../../planning/version-track/v0.4/v0.4.md#iteration-20--wod-rename))
- [ ] The first npm publishes (lane `L2`, `D6`); the registry is GitHub Packages, and publishing is paused
  (developer, 2026-12-11)
- [ ] Wheelhouse migration to `11.0.11-beta`, after SCFD
