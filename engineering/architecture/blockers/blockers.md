# blockers/

*Last updated: 2026-12-24*

> What can stop collection, and the level each blocker hits.
> Purpose — one map to store, retry and explain blockers against.
> Use case — deciding where a new blocker is recorded, or why a source is not collecting.

![Blocker levels](blocker-levels.png)

Source: [`blocker-levels.html`](blocker-levels.html), rendered by `render-html.sh`.

## Levels

Two trees meet at the source — content and network — and SCFD's own side adds four more levels.

| Level | Side | What it is | Example |
|---|---|---|---|
| Publisher | content | who owns the content | OLX Uz |
| Source | content | one way a publisher's posts reach us | the OLX site, an OLX Telegram channel |
| Category / path | content | a slice of a source | apartments for rent |
| Host | network | a network name a source is fetched from; shared across sources | `olx.uz`, `t.me` |
| Host × egress | network | one host as seen from one egress | `olx.uz` from the server IP |
| Capability | ours | a fetch capability this deployment switched on | proxy, browser renderer, CAPTCHA solver |
| Egress | ours | where a request leaves from | the server IP, a proxy lease, a region |
| Provider account | ours | a credential an API source reads through | the Instagram API app |
| Pipeline | ours | collects one source's categories on a schedule | OLX rentals every 30 minutes |

- source ↔ host is many to many: one site uses several hosts, and `t.me` serves every channel.
- egress × host is its own level: a block seen from one IP says nothing about another.

## Kinds and resolvers

The target, not built yet ([v0.4 Iteration 13](../../planning/version-track/v0.4/v0.4.md#iteration-13--blocker-detection)):
each answer is classified into one blocker kind; that kind's resolvers run in order, and a resolved blocker fetches again.
When no resolver is left, the blocked level pauses and the console says why.

| Kind | Level | Resolvers, in order |
|---|---|---|
| Rate limit: 429, Retry-After | host × egress, or provider account for a confirmed account or API-key quota | wait for Retry-After |
| Network error · timeout · 5xx | host × egress | retry with backoff |
| DNS filtering (the resolver reports `Blocked` or `Filtered`) | host × egress | report the resolver policy |
| Network firewall (confirmed destination or port denial before HTTP) | host × egress | report the firewall decision |
| TLS or client certificate gate (trust, hostname, expiry, protocol, or client certificate error) | host × egress | report the TLS failure |
| Proxy or network sign-in (`407`, `511`, or a captive portal redirect) | egress | report the required network sign-in |
| Cloudflare JS interstitial | host × egress | browser renderer → another egress |
| Turnstile · reCAPTCHA · hCaptcha | host × egress | CAPTCHA solver |
| IP block: 403 by address | host × egress | another egress |
| WAF request rule (an identified path, method, header, payload, or referrer rule) | path or host | report the matched rule |
| Geo block | host × egress | an egress in the right region |
| Legal restriction (`451` or an explicit legal notice) | source or path | report the legal restriction |
| Login wall | source | account session |
| Permission or entitlement (required role, subscription, or valid signed URL) | source or path, or provider account for an account-wide denial | report the missing permission |
| Site interaction gate (required consent or age confirmation) | source or path | report the missing prerequisite |
| JavaScript shell | source or path | browser renderer |
| Browser policy (CORS, CSP, mixed content, frame restrictions, or an extension) | path or capability | report the browser policy |
| Request contract rejection (`405`, `413`, `415`, `428`, or `431`) | path | report the rejected method, size, content type, precondition, or headers |
| Our egress failed: dead proxy, expired lease | egress | another egress |
| Capability missing | capability | none: tell the operator |
| Robots disallow · owner denied | path or source | none: never resolved |

- IP rules can match an address, range, ASN, or network reputation, including hosting or VPN networks.
- Device checks and proof-of-work are challenge forms. Fingerprint or behavior scoring can trigger a challenge or denial.
- A generic `403` or timeout leaves the cause unknown until the response or operator logs identify it.
- every resolver is opt-in per source.
- today the only resolver is waiting: a challenge, refusal, rate limit, HTTP error, network error or timeout pauses the host
  with backoff, at least as long as `Retry-After`; the CAPTCHA solver, proxy routes and account sessions exist in
  `sources/Integrations` but no refusal calls them, and `IBrowserRenderer` has no real implementation.

## History

- Migration `002-drop-escalation` removed the route ladder: a challenge, block or rate limit backs the host off and
  never climbs to another route to get past it.
- Routes are fixed per host (`sources/Integrations/integrations.md`): a configured route that fails returns capability
  unavailable and never falls back to another.
