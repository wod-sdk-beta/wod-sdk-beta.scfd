# development/

Repository-specific development guidance:

- [Frontend](frontend-guidelines.md): pnpm workspace, Vue app, verification, and host-copy commands.
- [Backend](backend-guidelines.md): .NET guidance.
- [Source categories](source-categories.md): the three category layers, `{Registry}ExternalCategories`, `{Registry}InternalCategories` and `ScfdCategories`.
- [Iterations](iteration-guide.md): planning and acceptance workflow.
- [Rules](rules.md): working rules for agents in this repo.
- [Sources family](sources-family.md): the registry-neutral `WoW2.Sdk.Beta.Be.Scfd.Sources.*` packages and their layer rules.
- [Source catalog](source-catalog.md): which registered sources an instance turns on, the gates, the Available page.
- [Post tags](post-tags.md): AI post tagging (Layer 1): prompt, verbs, rollout.
- [Extraction](extraction.md): AI extraction (Layer 2): use cases, demand, evidence, verbs.
- [Subjects](subjects.md): events, listings, roles, cadence, reads, the change feed, verbs.
- [AI operations](ai-operations.md): model-processing mode per source, re-runs, status, evals, the `api/ai` mount.
- [Subscription selectors](subscription-selectors.md): the `subscriptions` host verb and the shadow procedure.
- [OLX AI](olx-ai.md): OLX rental-terms processing.
- [Repository](#repository): how the repo was created, its GitHub settings and its rollout state.

## Repository

- Created by the hub's `create-library` skill (phase 1), never by hand; `origin` comes from `gh repo clone`.
- Holds the source readers, their tests and `Scfd.Api` since 2026-11-12, when `wow-two-sdk-beta.harvest-adapters`
  merged in (events-integration #63); that repository stays where it is, read-only.
- GitHub settings, per wow-two-ws/conventions/development/repo/structure/domain-structure.md § Repository:
  - public in `wow-two-sdk-beta`;
  - issues, wiki, projects and discussions off;
  - workflow token read-only by default and unable to approve pull requests; a workflow raises permissions per job;
  - `main` under the `main-guard` ruleset (wow-two-ws/scripts/release/main-guard.json): no deletion, no force push,
    no review rule.
- Rollout state: from the hub root run `python3 -I scripts/release/library.py plan wow-two-sdk-beta.scfd --brand Scfd`.
  - It probes every phase (GitHub, scaffold, hub, registries, image, Wheelhouse, consumers) and prints the next
    commands; the `status` subcommand in place of `plan` prints the table only.
  - No probe sees the NuGet policy, Wheelhouse or secrets; once they are checked, add
    `--confirmed nuget-policy,wheelhouse,secrets`.
  - The procedure: wow-two-ws/.claude/skills/create-library/SKILL.md.
- Hand steps left per library, each the developer's (package publishing is paused, developer, 2026-12-11: the
  publish workflow runs only by hand, so the two arming steps below wait until extraction):
  - NuGet trusted-publishing policy for `publish-packages.yml`, packages `WoW2.Sdk.Beta.Be.Scfd.*` and
    `WoW2.Sdk.Beta.Be.Scfd.Sources.*` → unblocks
    arming `PUBLISH_PACKAGES` and the be publish;
  - npm first version of `@wow-two-beta/fe-scfd`, then `npm trust` for `publish-packages.yml` (2FA) → unblocks the
    fe job;
  - Wheelhouse product registration: import, server, sites → dev rollouts of the image;
  - third-party secret values, entered in Wheelhouse → the dev verify check; provider credentials (OLX proxy profile,
    CAPTCHA, Instagram) only once that integration is enabled;
  - public DNS for each public site → the public site; prod promotion stays the owner's.

Rules: wow-two-ws/conventions/development/
