# blockers/

*Last updated: 2026-12-04*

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

## History

- Migration `002-drop-escalation` removed the route ladder: a challenge, block or rate limit backs the host off and
  never climbs to another route to get past it.
- Routes are fixed per host (`sources/Integrations/integrations.md`): a configured route that fails returns capability
  unavailable and never falls back to another.
