# flows/

Product flows; a flow that grows past a few steps gets its own `{flow-slug}.md`, indexed here. Technical flows:
`engineering/architecture/flows/flows.md`.

## Operator: provision and run sources

1. Exchange the operator's service credential for a scoped SCFD token (or use the local operator key).
2. Review the Ocharo registry (`GET /api/ocharo/content-sources/registry`), the stored sources (`GET /api/content-sources`)
   and their capability metadata (`GET /api/content-sources/{id}/capabilities`).
3. Provision Ocharo's channels with `ocharo setup --publisher <id>` or `POST /api/ocharo/content-sources/setup`; schedules stay
   off until asked. OLX's source comes from its content package and its pipelines from the OLX plan, both at startup;
   `marketplace setup --profile <key>` subscribes the profile's saved category or search URLs. No API call creates a source.
4. Run a pipeline explicitly and inspect its counts, evidence and refusals; confirm bounded runs and tenant isolation
   before enabling schedules.

## Consumer: pull a subscription

1. Exchange the consumer's own client credential for a token bound to its SCFD tenant.
2. Pull `GET /api/subscriptions/{id}/events` from the stored cursor and apply each post's highest revision.
3. Events takes Ocharo's `wod.event.v1` candidates into Ocharo's private catalog. Haven Supply owns intake and triage
   of OLX listings (`wod.post.v1`). Each judges relevance from the tags and its own filters; SCFD delivers no verdict.
