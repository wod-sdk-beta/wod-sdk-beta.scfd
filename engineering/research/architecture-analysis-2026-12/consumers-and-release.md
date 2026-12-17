# Pipeline consumers and release checks

[Architecture review](architecture-analysis-2026-12.md) · 2026-12-17

**Preserve the subscription's selection and cursor when changing pipeline identity.** Reusing a pipeline ID
for several targets can merge subscriptions before the first run.

This static review covers local commit `55c1fdc5`. Code links pin the same cited lines at `244e5e79`
in the remote-tracking history. Test names describe assertions. No deployment, test run or live data is implied.

## 1. Who controls shared collection

A consumer reads the pull feed through [`IDeliveryBroker`][broker]. The [HTTP client][api] sends the
subscription ID and cursor. The [request handler][check] checks [tenant ownership][owner] before reading.
A tenant's subscription and the infrastructure collecting its posts have different owners.

| Operation | Current HTTP boundary | Proposed v0.4 boundary |
|---|---|---|
| Declare pipelines | [Creation][declare] requires the operator policy. | Registries supply definitions in code. Retire HTTP creation once startup can supply the same definitions. |
| Edit stages or pause | [Stage saves][save] and [pause][manage] use `PipelinesManage`. [Tenant scopes][scopes] include this grant. | Retire stage writes at cutover. Restrict shared pause and resume to operators. |
| Start or cancel | [Start][run] and [cancel][cancel] use `PipelinesRun`. The [handler][guard] checks a resolved caller and an existing pipeline. | Limit these actions on shared pipelines to operators. Enforce the rule on the server even when clients hide controls. |
| Subscribe and read | Subscription ownership constrains pulls. | Retain tenant-managed subscriptions and test denial for a different tenant. |

The [API test][auth] expects a tenant manager to change a batch size. The [stage card test][card]
expects the same edit. Change both when the policy changes. Keep existing restrictions on pacing and limits.

## 2. Which posts belong to a consumer

**OLX example.** Haven requests [apartment, house and daily rentals][olx]. Setup finds pipelines by
[source and search URL][byurl]. For one tenant it [reuses an active subscription][reuse] by pipeline,
filter, schema and catalog. It [stores the search key][context] but omits it from that comparison.
If all 3 searches resolve to one pipeline, setup could return the first subscription for all 3.
The [listing filter][listing] checks the post type alone.

| Path | Decision in the current code | Consequence for a shared pipeline |
|---|---|---|
| Live channel | [Candidates][live] come from the producing run's pipeline, or a source link for writes lacking a run, plus prior holders. [Path and filter rules][filter] follow. | A run can cover several targets. Keep the target that produced the observation and retain prior-holder lifecycle events. |
| Channel backfill | [Candidates][backfill] come from live posts linked to the pipeline's source. [Scope and filter][sub] narrow that set. | [`HasUrl`][scope] accepts every URL when path restriction is off. Search parameters cannot distinguish two targets here. |
| Selector | A pipeline reference [loads its current scope][section] and [matches source and path][selectors]. | Changing a scope in place can change an existing selector's meaning. Map prior section references explicitly. |
| Stored events | [New event inserts][off] check whether [all remaining links belong to disabled catalog entries][post]. A [cursor][cursor] belongs to a subscription. Reads use [transaction and event row order][snapshot]. | Pausing collection must leave stored posts usable. Preserve subscription IDs, cursor replay and existing event payloads. |

**Proposed rule.** Give each selectable target a stable key. Record all matching targets when a post overlaps
searches. Resolve channel membership for both live delivery and backfill from that evidence. Preserve broader
publisher and source selectors. If old rows lack enough evidence, keep the old targets separate until the
mapping is explicit. A category alone cannot distinguish the same rental category in 2 cities.

## 3. What the console expects

The [`fe-scfd` package][frontend] exports contracts, client code and administration components.
[`apps/web`][app] passes pipeline and stage identifiers into the shared panel.
The [typed model][contract] and [decoder][decode] expect one scope and a schedules array.
[`CreateScfdClient`][client] still sends declaration, update, pause and run requests, including a
[separate stage write][clientstage]. Changing those endpoints affects the package and the console together.

Keep the console able to explain why a target cannot run. Display package absence, operator pause and temporary
collection failure separately. Test an actual API response through the TypeScript decoder and shared panel.

## 4. What to verify before cutover

1. **Delivery.** Run [the shared selector cases][conformance] through Module, Client and the fake. Cover 2
   targets on one source, 1 overlapping post, an update without a run and a post that stops matching.
   Compare live delivery with backfill. Reverse setup order on a fresh store and compare tenant and target
   membership, event kinds, logical item identity and event counts per item. Each new [subscription][new-sub]
   and [event][new-event] gets a fresh ID. On the same seeded store, repeat setup and rehearse migration.
   Require unchanged subscription IDs and historical event IDs. Resume an old cursor and [replay an event][replay].
2. **Access and fixtures.** Check operator, tenant manager, tenant runner and another tenant against the HTTP
   routes. Replace [in-process pipeline declarations][seed] and the [golden event test's HTTP setup][golden]
   with registered fixtures before removing declaration APIs. Keep expected event pages independent of setup.
3. **Image.** The [image workflow][ci] lists both end-to-end suites. Its [frontend checks][paths] have a
   frontend path filter. Exercise the API-to-console contract on backend changes too. The [Dockerfile][image]
   bundles the web app into `Scfd.Api`. [Deployment checks][endpoint] probe health and status.
4. **Files and image conformance.** The [image fixture][instance] supplies the database and operator key.
   It omits the [Files base address][files] used to register the [required upload broker][require].
   Verify startup with isolated Files and both registries, then a separate failed Files lookup.
   Execute a pull against registered data. The workflow [selects 5 client suites][imageTests] and
   [cases needing in-process seeding can skip][skip]. Record actual passes and skips.
5. **Package consumers.** The package workflow uses [manual dispatch][dispatch] and a [main branch flag][gate].
   Exercise the [NuGet consumer][consumer] and [packed npm client][npm] locally before changing the public
   contracts. Keep publication and a wider redesign of selectors or tenant access separate from v0.4 acceptance.

[broker]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/IDeliveryBroker.cs#L16
[api]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ApiDeliveryBroker.cs#L22
[check]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Delivery/Handlers/SubscriptionsRequestHandler.cs#L55
[owner]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Delivery/Handlers/SubscriptionsRequestHandler.cs#L97
[declare]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L28
[save]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L103
[manage]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L123
[scopes]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ScfdScopeConstants.cs#L42
[run]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L27
[cancel]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L110
[guard]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Runs/Handlers/RunsRequestHandler.cs#L118
[auth]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/EngineAccessTests.cs#L77
[card]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/packages/fe-scfd/tests/PipelineStageAccess.test.ts#L242
[olx]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProfiles.cs#L27
[byurl]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L111
[reuse]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L135
[context]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L144
[listing]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceListingFilter.cs#L17
[live]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryEventWriter.cs#L33
[filter]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryEventWriter.cs#L49
[backfill]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/PostgresSubscriptionRepository.cs#L94
[sub]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L63
[scope]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Abstractions/Pipelines/PipelineScope.cs#L18
[section]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/PostgresSelectorRepository.cs#L108
[selectors]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionSelectorMatcher.cs#L129
[off]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryEventWriter.cs#L144
[post]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Catalog/CatalogGate.cs#L19
[cursor]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L100
[snapshot]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/PostgresSubscriptionRepository.cs#L131
[frontend]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/packages/fe-scfd/package.json#L18
[app]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/apps/web/src/presentation/console/pages/PipelinePage.vue#L9
[contract]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/PipelineModel.ts#L61
[decode]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateRegistryClient.ts#L52
[client]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L593
[clientstage]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L558
[conformance]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Delivery/SelectorDeliveryConformanceTests.cs#L54
[new-sub]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L54
[new-event]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryEventWriter.cs#L183
[replay]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Testing/Delivery/PostDeliveryBrokerConformance.cs#L76
[seed]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Testing/Delivery/PostDeliveryBrokerConformance.cs#L229
[golden]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/Contract/EventContractPagesTests.cs#L70
[ci]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/publish-docker-image.yml#L68
[paths]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/publish-docker-image.yml#L86
[image]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/deployment/Dockerfile#L68
[endpoint]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/deployment/deploy.yml#L32
[instance]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/conformance.yml#L79
[files]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.Extensions.cs#L76
[require]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/ScfdStoreStartupExtensions.cs#L69
[imageTests]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/conformance.yml#L98
[skip]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Registration/ServiceFixture.cs#L39
[dispatch]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/publish-packages.yml#L27
[gate]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/publish-packages.yml#L48
[consumer]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/publish-packages.yml#L144
[npm]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/.github/workflows/publish-packages.yml#L248
