# wow-two-sdk-beta.scfd — Iteration Guide

*Last updated: 2026-11-30*

> How a slice moves here — repo-specific deltas only. Shape: wow-two-ws/conventions/planning/version-track/version-track.md.

- Plan: an unbuilt item starts as a row in [`backlog.md`](../planning/backlog.md); it moves into the active version
  (the newest `engineering/planning/version-track/v{X.Y}/v{X.Y}.md`) as an "Ability to …" item under a numbered
  iteration.
- Close: tick the item when it ships and delete its backlog row, with any older row it covers.
- Versions: the version track drives the image version only (`v*` tags). The NuGet (`be-v*`) and npm (`fe-v*`)
  packages take their versions from tags in `publish-packages.yml`, never from the track
  ([`scripts.md`](../scripts/scripts.md)). Package publishing is paused (developer, 2026-12-11): the workflow runs
  only by hand, so a push or tag publishes no package.
