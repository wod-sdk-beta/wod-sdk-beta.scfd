# Pipeline targets — what is built and what a merge must keep

*Last updated: 2026-12-24*

What remains of the December architecture review: the target identities a later merge into one pipeline per source and stage
relies on, and the rules that break it today. The plans that exist are in
[content-packages.md](../../../codebase/scfd.backend-services/packages/Module/ContentPackages/content-packages.md#pipeline-plans),
the merge itself is in the [backlog](../../backlog.md#iteration-51--pipeline-merge).

## Built

- One `scfd.pipelines` row per source and target key, declared by the source's adapter as a `PipelinePlanDeclaration`
- A queued run keeps the target selection it was planned with
- A delivered post names the pipelines that found its link (`post_link_pipelines`)

## Identities

One target keeps one key across all its stages, so a detail stays linked to the preview that found it.

| Concept | Identity | What can change |
|---|---|---|
| Pipeline | source key + stage | cadence, limits, selected targets, handler version |
| Target | source key + target key | name and settings; another business selection gets a new key |
| Stage binding | pipeline ID + target ID | membership, limits, explicit overrides |
| Run | one ID per invocation of a stage | nothing: plan, handler version, policy and targets are frozen |
| Target execution | run ID + target ID | counts, attempts, failure and stop reason of that target alone |
| Progress | stage binding + selection revision + route | the cursor, only after the page is stored |
| Discovery | source ID + external item key | the targets that saw the item; each membership stays |

## What a merge breaks today

| Rule in the code | What goes wrong | Proof to write first |
|---|---|---|
| A pipeline is unique by source and scope (`ux_pipelines_identity`, migration 042) | two stages over a whole source collide | stage is part of the identity; existing references survive |
| `SeedCatalogAsync` deletes the pipeline's pages of every other entry URL (`PostgresDiscoveryRepository`) | starting target B drops A's unfinished pages | restart B while A has a cursor; A resumes where it stopped |
| `discovery_scopes` holds one catalog URL per pipeline and discovery | a second target overwrites the first one's match | both matches stay, the item is stored once |
| `SeedDetailsAsync` claims only discoveries of its own pipeline | a separate follow-up pipeline finds nothing; widening it to the source admits unrelated items | one item in A and B, a second only in C; the claim takes the first once and leaves C out |
| An active run is reused by pipeline and kind, work is unique by run, step and URL (`RunPlanner`) | a request for other targets gets a run that does not collect them | reuse only a run with the same targets and revision |
| Subscriptions are reused without comparing the search key | a consumer can receive another target's posts | same target fixtures, same posts, before and after |

## Rules for the merged run

1. Validate one snapshot of the plans, then publish; an invalid plan changes nothing that runs.
2. Freeze targets, routes and handler version. A handler that cannot read an old cursor asks for a new plan.
3. Each target has its own limits under the run's ceiling and gets a turn before the rest is spent. Host cooldown, cancellation
   and the source's safety rules still stop all of them.
4. Claim details through the union of the selected targets, once per item and revision, and record every target that matched.
5. Never move a cursor past a failed write. One failed target makes the run partial and names itself.
6. Check eligibility, pause and cooldown again at every claim; a frozen setting never overrides a later stop.

Keep pipeline IDs, subscription IDs, cursors, events and history until these hold. Where an old row cannot prove which target it
belonged to, keep the old boundary; never guess it from the current URL.
