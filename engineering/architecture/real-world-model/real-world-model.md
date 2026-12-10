# Real-world model

*Last updated: 2026-12-10*

> The real-world entities SCFD collects from -- parties, platforms, accounts and posts -- and how SCFD's names map
> onto them. A living doc: it changes as the layers are broken into packages.

![Parties, platforms, accounts and posts](parties-platforms-posts.png)

Source: [parties-platforms-posts.html](parties-platforms-posts.html), rendered to PNG with `render-html.sh`.

---

## Layers

| Layer | Holds | Examples |
|---|---|---|
| Parties | a person; an organization -- a legal entity with legal name, legal form, country and registration number, which can own other organizations; a brand, the name the public sees, carried by a person or an organization; a bot, software acting for a party | a designer; OLX Uzbekistan LLC; OLX; an autoposting bot |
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
| `PostPublisher` | a brand, linked to a legal entity |
| `PostSource` | an account or a catalog section on a platform |
| `PostSourceType` | the platform, by kind |
| `PostSourceCategory` | the platform's taxonomy |
| `PostAuthor` | the author |

---

## Gaps

Missing from the model:

- things as subjects: an event, an apartment, a product -- the entity layer
- on behalf of: an agency lists an owner's apartment, a bot posts for a company

Where SCFD differs from the model:

- no platform entity: OLX, Afisha and a news site are all `Web`
- `PostPublisher` has no brand vs legal-entity split, no legal-entity link and no country
- categories hang on a source, but belong to the platform's taxonomy
- a post has an author, but no publisher account and no subject

Later: places (venues, branches, coordinates), external ids per platform, media as assets, engagement snapshots,
sponsored posts.

---

## Packages

- one `wod-sdk-beta.world` repository, a package family per layer: Parties, Platforms, Posts (developer, 2026-12-10)
- Presence ships in Platforms: accounts and bots
- facilities and memberships ship in Parties
- until the repository exists: SCFD's [`to-extract/world/`](../../codebase/scfd.backend-services/to-extract/world/world.md)

---

## Open

- space -- where a post sits (a channel, a group, a catalog section); a post's URL pinpoints it, and a source's category
  may serve as its space
- a general organization layer beyond the web -- a hospital, a retail chain with stores and warehouses
