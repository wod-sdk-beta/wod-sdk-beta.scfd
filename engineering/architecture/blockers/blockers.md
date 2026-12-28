# blockers/

*Last updated: 2026-12-29*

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

The kinds are detected as § What a read reports says. The resolvers are the target, not built yet: a kind's resolvers run in
order, a resolved blocker fetches again, and when none is left the blocked level pauses and the console says why.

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
| Waiting room (a queue page) | host × egress | wait |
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
- today the only resolver is waiting; the CAPTCHA solver, proxy routes and account sessions exist in `sources/Integrations`
  but no refusal calls them, and `IBrowserRenderer` has no real implementation.

## What a read reports

Each kind has a sample answer in `tests/Scfd.Collection.Tests.Unit/Blockers/Corpus`, read by `BlockerCorpusTests`, and a run
through the engine in `BlockerChainTests` unless the last column says why not. The samples are written for the tests, not taken
from a site.

| Kind | Outcome · `ChallengeType` | Stops | Not covered by a chain test |
|---|---|---|---|
| Rate limit | `RateLimited` | host | |
| Network error · timeout · 5xx | `NetworkError` · `FetchTimeout` · `HttpError` | host | a silent host: `SlowHostReadTests` |
| DNS filtering · network firewall · TLS or client certificate gate | `NetworkError`, not told apart | host | |
| Proxy or network sign-in | `HttpError` (`407`, `511`), host; `InvalidRedirect` (a portal on another host), that read | host or path | |
| Cloudflare JS interstitial | `Challenge` · `JsInterstitial`, also for a `cf-mitigated: challenge` header alone | host | |
| Turnstile · reCAPTCHA · hCaptcha | `Challenge` · the widget's kind | host | |
| Waiting room | `WaitingRoom` · `WaitingRoom` | host | |
| IP block · WAF request rule · permission or entitlement | `Blocked`, not told apart | host | |
| Geo block | `Blocked` · `GeoBlock`: a `403` or `451` that names the country or region, or a short or titled page that does | host | |
| Legal restriction | `Restricted` · `LegalRestriction`: any other `451` | host | |
| Login wall | `LoginRequired` · `LoginWall`: a wall page, or a redirect within the host to its sign-in page | host | |
| Site interaction gate | `UnexpectedContent`, no kind: a page that is an age or consent gate and nothing else | path | |
| JavaScript shell | the fetch reads a page; its reader says `RenderRequired`, the engine `CapabilityUnavailable` | path | |
| Browser policy | none: a direct fetch is no browser, so these headers stop nothing | nothing | nothing to stop |
| Request contract rejection | `HttpError` with `405`, `413`, `415`, `428` or `431` | path | |
| Our egress failed | `NetworkError` from a dead proxy; `CapabilityUnavailable` when the route or session cannot be had, that read only | host or path | |
| Capability missing | `CapabilityUnavailable` | path | |
| Robots disallow | `RobotsDisallowed`: a rule stops its path; a `robots.txt` that answers `401` or `403` stops the host | path or host | |
| Owner denied | `NotApproved`: the source's own routes leave the address out, nothing is sent | path | a person's decision, no answer to record |

- `HostPauseRules` is the one rule of what pauses a host; the fetch handler and the engine's `WorkCompletion` both ask it, and
  both take the length of a doubled pause from it. A stopped path ends that read alone: the run goes on with its other pages.
- A host pauses in the fetch layer (`scfd.host_state`, 5 minutes doubled for each failure in a row, up to 1 hour) and on the
  engine's lane (`scfd.host_lane`): a refusal 15 minutes doubled up to 16 hours, an HTTP or network error as long as the pause the
  fetch layer names. A longer `Retry-After` wins, and the later of the two pauses ends the wait. A run ends at a refusal or a lost
  connection; after an HTTP error its other pages wait for the end of the pause.
- A `451` or a login wall may close one path or the whole source, which one answer cannot tell, so the host pauses.
- A read that only meets a running pause repeats its outcome and its kind: the host state keeps both, in memory and in
  `scfd.host_state.pause_challenge_type`. A read that succeeds drops the kind with the reason; after an operator's lift it is
  never repeated. The engine keeps the lane's kind and counts no new failure for such a read.
- The console's overview names a lane's pause by the outcome behind its kind: a waiting room, a login wall, a geo block
  (`Blocked`) and a legal refusal (`Restricted`) as themselves, a captcha or an interstitial as `Challenge`.
- A redirect to a sign-in page counts as the wall also when robots or the source's routes keep that page unread. A browser
  render's final address is judged the same way.
- A page is a gate only when all hold: under 2048 characters, or a title that asks an age or a consent on a page read to
  its end; that question or demand in English, Russian or Uzbek; a button or link that answers it; no article, structured
  data, five list items or eight links; under 1500 characters of text. When unsure it stays a page. The gate ends that read
  alone: no pause, and no gate text is stored.
- Craftfair: a whole page that carries Cloudflare's passive script (`/cdn-cgi/challenge-platform/`) reads as a challenge until the
  developer decides its posture; the corpus case `craftfair-passive-script` pins it. An article that quotes a captcha's prompt
  reads as one too (`false-wall-article-quoting-a-captcha`): a page read as a wall only waits.

## History

- Migration `002-drop-escalation` removed the route ladder: a challenge, block or rate limit backs the host off and
  never climbs to another route to get past it.
- Routes are fixed per host (`sources/Integrations/integrations.md`): a configured route that fails returns capability
  unavailable and never falls back to another.
