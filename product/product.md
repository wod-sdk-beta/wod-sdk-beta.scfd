# SCFD

*Last updated: 2026-12-24*

Terms, including the three stage names: [glossary.md](glossary.md).

## Problem

Products need the same source collection, scheduling, capture history, duplicate resolution, deletion checks and
delivery. SCFD owns that state once. A consumer subscribes to a pipeline or a selector and applies each post's highest
revision.
Events is the first consumer: it pulls Ocharo's event subscriptions in the deterministic `wod.event.v1` projection
rather than own a second harvesting engine. OLX listings deliver as `wod.post.v1` for Haven's intake.

Ocharo needs a reviewable stream of events where the brand may exhibit, sell or show its garments: Uzbekistan beyond
Tashkent, regional opportunities and international calls. An event announcement, visitor ticket or accessible web
page does not prove exhibitor, vendor, runway or artisan admission.

## Forms

| Form | Artifact | State |
|---|---|---|
| In-process library | `Scfd.Module` over the consumer's PostgreSQL | implemented locally |
| Self-hosted service | the `harvest` image and `Scfd.Client` | implemented; no self-hosted consumer yet |
| Provided service | `Scfd.Client` or the HTTP API pointed at the WoD instance | the dev SCFD serves Events; harvest-prod serves Haven's listings |

## Model

A tenant owns keys and subscriptions; one shared pool of sources serves every tenant.
A pipeline freezes the source and adapter settings for each run, and schedules capture, discovery, refresh or checks.
Durable work items preserve the frontier when a worker stops. Captures support canonical posts with source links and
field evidence. A subscription owns an immutable event log that consumers read through an opaque cursor.

Generic readers cover sitemaps, JSON-LD events, RSS/Atom, ICS and ordinary pages. Deterministic rules supply dates,
prices, language and normalized contact numbers. A confirmed disappearance changes a link and the post's rolled-up
state; refusals never count as deletion evidence. Reviewed merges can be undone and kept apart.

## Sources

- Afisha is first by the owner's decision. ANONS adds local market announcements, Craftfair/Hunarmand artisan calls
  and regional coverage, Uzexpocentre the venue's fashion and textile trade calendar, CAEx its venue calendar. These are
  complementary high-fit sources, not a measured ranking of publishers by volume. SCFD registers only Afisha and OLX today;
  the other readers stay in the code, unregistered (developer, 2026-12-09).
- OLX supplies marketplace listings from saved category and search URLs, with stable ad IDs.
- Instagram reads allowlisted professional publishers through Meta's official Business Discovery API; opt-in. The deployed
  host does not run it ([Instagram](../engineering/deployment/instagram.md)).
- The reviewed Ocharo registry ranks 125 publishers and 224 channels; only channels with an installed reader can be
  provisioned. [Registry review](../engineering/research/ocharo-source-registry.md)
- Named readers keep source text, explicit event and publication dates, locations, application deadlines, access
  evidence and unknown fees. They never infer a new edition from recurrence or take a registration countdown as the
  event start.
- Ocharo's `ocharo-fashion-v1` delivery filter selects candidates; SCFD never applies, buys, registers or publishes.

## Use

- Collected records and captures serve the subscribing products' internal use only: Ocharo tracks events for
  itself (events-integration #50).
- Every item carries the external link to its source as credit, wherever a product shows it. Page fetches stay paced
  and inside `robots.txt`.
- Events pulls the Ocharo subscriptions into Ocharo's private catalog; its own intake accepts or holds each record from
  the subscription's tags and filter, no person reviews it (events-integration #53), and nothing reaches a public
  surface. SCFD sends no relevance verdict: whether a post is relevant is each subscriber's call.
- Each named source's reading rules (discovery scope, identity, evidence limits) live in its folder's lead doc under
  `engineering/codebase/scfd.backend-services/sources/`.

## Source posture

SCFD fetches directly with an identified user agent, `robots.txt`, one paced connection per host (a pipeline stage may
set its own gap or parallel fetches), conditional requests and `Retry-After`. A challenge, block or rate limit becomes an
outcome and a persistent pause, never deletion evidence. Afisha, ANONS, CAEx, Craftfair and Uzexpocentre are read
directly. Proxy/IP routes, operator-supplied account sessions and the CAPTCHA client ship in the image and stay disabled
until an operator configures them; Instagram ships there too, unregistered. A configured route stays fixed for its source
origin; rotating proxy pools to get past a site's limits stay out
(events-integration #50, #63). Generic fetching never changes routes automatically or submits a challenge; the
service neither creates accounts nor logs in. JavaScript-only pages report the unbound rendering capability. AI passes
(tagging, extraction, rental terms) run only where an operator turns on shared AI (`Scfd:Processing:Ai:Enabled`) and a
source's model processing (`off` · `manual` · `auto`).

## Boundaries

This repository owns the engine, contracts, generic and named readers, provider integrations, the `harvest` image
and the reusable console. Social owns official platform integrations and runs independently of SCFD. Secrets live in
the platform vault.

Runtime requirements are PostgreSQL 19 with UTF-8 and `pg_trgm`, a connection string, and an operator API key
locally or Identity-issued service access on a shared target. No provider account is required until its integration
is enabled. Live scheduling, provider activation and production rollout are separate operator actions. The version
track records the build; the backlog records later work.
