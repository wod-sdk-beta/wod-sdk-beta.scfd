# SCFD project map

[Architecture review](architecture-analysis-2026-12.md) · 2026-12-17

**The existing dependency direction supports a shared engine with source-specific code.** A registry can implement
a Collection contract. Returning an engine type from the portable OLX package would violate the build rules.

Counts come from local SCFD commit `55c1fdc578e131c06a34b662ba86eb99715f819e`. Code links use the corresponding
lines at the remote snapshot `244e5e791c78fb78f0a774a54d94083620cddd45`. Use the local revision to reproduce
the graph. The earlier remote solution predates the SCFD store move.

## What the solution contains

All 87 tracked C# projects belong to `Scfd.BackendServices.slnx`. Their 185 direct project references form
an acyclic graph. Paths below start at `engineering/codebase/scfd.backend-services/`.
Each reference counts once in the row of the project that declares it.

| Directory | Projects | References | Test projects | Packable | Constituents |
|---|---:|---:|---:|---:|---|
| `packages/` | 8 | 19 | 0 | 8 | Domain, Abstractions, Module, Client, Hosting, Testing and the 2 SourceCollection libraries |
| `delivery/` | 1 | 0 | 0 | 1 | Delivery.Abstractions |
| `sources/` | 24 | 52 | 0 | 4 | 3 Collection libraries, portable OLX, 19 adapter or integration projects and their Module |
| `service/` | 6 | 16 | 0 | 0 | 2 web hosts and SCFD's Domain, Application, Infrastructure and Persistence projects |
| `tests/` | 12 | 49 | 11 | 0 | SCFD, Collection, adapters and source host tests plus the shared test library |
| `to-extract/be/` | 9 | 8 | 5 | 0 | Abstractions, Core, Data.Abstractions, Testing and tests |
| `to-extract/eca/` | 16 | 29 | 4 | 0 | Domain, Abstractions, Testing, 9 SocialMedia contracts and tests |
| `to-extract/countries/`, `omd/`, `ore/`, `platforms/`, `posts/` | 9 | 9 | 3 | 0 | Respectively 2, 1, 3, 2 and 1 projects under `to-extract/` |
| `tools/` | 2 | 3 | 0 | 0 | InterfaceDocumentation analyzer and ListingReplay executable |
| **Total** | **87** | **185** | **23** | **13** | |

- Rider groups projects differently. `Packages` holds 43, `Services` 8, `ToExtract` 34 and `Tools` 2.
  `SourceCollection.Abstractions` sits under `Packages/Scfd`. Only `SourceCollection.Aggregates` sits under
  `Packages/SourceCollection`. Folder placement conveys no additional dependency or approval.
- The 23 test projects comprise 13 unit, 3 architecture, 3 integration, 2 E2E, 1 conformance and 1 migration suite.
  `Scfd.Tests.Shared` supports 6 test projects. Test project counts measure inventory only.

## Who depends on whom

A project reaches a dependency directly or through another project. The counts below exclude the project itself.

| Project | Direct | Reachable | Dependencies that decide the design |
|---|---:|---:|---|
| [`service/Scfd.Api`][api] | 5 | 50 | Joins Hosting, source composition, Application, Infrastructure and Persistence. |
| [`service/Scfd.RealEstate.Api`][estate] | 1 | 25 | Reaches Module through Hosting. It has no dependency on source composition. |
| [`sources/Module`][composition] | 21 | 44 | Joins 19 adapters or integrations, the engine Module and the ECA SocialMedia contract. |
| `packages/Module` | 5 | 23 | Uses Abstractions, SourceCollection.Aggregates, Collection, staged Data.Abstractions and ECA SocialMedia. |
| `packages/Abstractions` | 5 | 9 | Uses Domain, SourceCollection.Abstractions, Collection.Abstractions, Delivery.Abstractions and ECA.Abstractions. |
| `packages/Client` | 1 | 10 | References only Abstractions directly. Changes to that contract reach the HTTP client. |
| `packages/SourceCollection.Aggregates` | 3 | 9 | Uses SourceCollection.Abstractions, staged Core and Data.Abstractions. The Module owns persistence. |
| [`sources/OlxAdapter`][bridge] | 2 | 12 | Bridges portable OLX to SCFD Abstractions. |
| [`sources/Olx`][olx] | 3 | 7 | Uses ECA.Abstractions, Collection.Abstractions and Collection. |
| [`sources/Afisha`][afisha] | 1 | 10 | Combines the registry and SCFD adapter behind a reference to SCFD Abstractions. |

### Consequences for pipelines

1. **Choose the contract by the caller.** The [collection broker][broker] reads a page by source key.
   The [engine adapter][adapter] describes steps using `ContentSourceModel`. A new registry hook that takes
   this model would force portable OLX to import the engine. Keep the hook's input limited to the source's
   request and its output to data, progress and failures. Translate at the adapter boundary.
2. **Keep deployment choices in composition.** [Collection isolation][isolation] prevents engine references.
   [Collection.Abstractions][contract] accepts only ECA.Abstractions as a direct project dependency.
   Putting an engine scheduler in the registry would require changing these rules. Use the existing
   adapter to bind a portable capability to a scheduled stage. Afisha tests whether this also works for a
   source whose code currently shares an assembly with its adapter.
3. **Check access as well as references.** `packages/Abstractions` has 23 direct dependents.
   Module grants [internal access][friend] to the source composition assembly and several hosts.
   Acyclic references alone cannot prevent providers from reaching orchestration internals. Exercise a
   provider against only its portable contract and test its engine binding separately.

## Image and package boundaries

- The frontend workspace under `engineering/codebase/scfd.frontend-services` has 2 members.
  [`@scfd/web`][app] is private and consumes [`@wod-sdk-beta/fe-scfd`][ui] through its workspace dependency.
  The library exports `./contracts`, `./kit` and `./admin`. The [image][image] copies the built console into
  `wwwroot` and starts [`Scfd.Api`][entry]. A pipeline change that affects the wire needs a separate check
  against these TypeScript exports.
- **Release discovery disagrees with the build.** The [build defaults][staged] make every staged project
  non-packable. [The shell list][list] checks only for a literal opt-out in each project file. Running
  `bash engineering/scripts/packable-projects.sh` on the matching manifests listed 14 candidates. The extra
  file is `to-extract/be/packages/Core/WoD.Sdk.Beta.Be.ToExtract.csproj`, which inherits its opt-out.
- **9 of 13 packable projects reference staged projects directly.** They are Abstractions, Module, both
  SourceCollection libraries, Testing, all 3 Collection libraries and OLX. Client and Hosting reach them
  indirectly, bringing the total to 11. The [release check][release] rejects a staged dependency in a package
  manifest. Before resuming publication, compare discovery against evaluated `IsPackable`, inspect the packed
  manifests and restore a consumer from the resulting feed. This review measured references and discovery.
  It did not create or verify NuGet artifacts.

## Reproduce the graph

Run in the SCFD repository root with Python 3.9 or later and the local revision available.
The calculation resolves literal `ProjectReference` paths in project XML and identifies tests through
`Microsoft.NET.Test.Sdk`. It excludes NuGet, framework references, DI registrations and the
[build-only analyzer][analyzer] injected by `Directory.Build.props`. A dependency path establishes which
code a project can reach. Runtime activation depends on host registration.

```python
from graphlib import TopologicalSorter
from posixpath import dirname, join, normpath
from subprocess import check_output
from xml.etree.ElementTree import fromstring

rev = "55c1fdc578e131c06a34b662ba86eb99715f819e"
base = "engineering/codebase/scfd.backend-services/"
def xml(file):
    return fromstring(check_output(["git", "show", f"{rev}:{base}{file}"]))

files = {n.get("Path") for n in xml("Scfd.BackendServices.slnx").iter("Project")}
tree = check_output(["git", "ls-tree", "-r", "--name-only", rev], text=True).splitlines()
assert {base + p for p in files} == {p for p in tree if p.endswith(".csproj")}
graph, tests = {}, set()
for p in files:
    root = xml(p)
    graph[p] = {normpath(join(dirname(p), r.get("Include").replace("\\", "/")))
                for r in root.iter("ProjectReference") if r.get("ReferenceOutputAssembly") != "false"}
    assert graph[p] <= files
    if any(r.get("Include") == "Microsoft.NET.Test.Sdk" for r in root.iter("PackageReference")):
        tests.add(p)
order = list(TopologicalSorter(graph).static_order())
print(len(order), sum(map(len, graph.values())), len(tests))  # 87 185 23
```

An independent count of literal `ProjectReference` lines with `git grep` also returned 185. Append this loop
to print each project's full path, its direct dependencies and total reach.

```python
reach = {}
for p in order:
    reach[p] = graph[p].union(*(reach[q] for q in graph[p]))
    print(p, sorted(graph[p]), len(reach[p]))
```

[api]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/service/Scfd.Api/Scfd.Api.csproj#L13
[estate]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/service/Scfd.RealEstate.Api/Scfd.RealEstate.Api.csproj#L5
[composition]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/WoD.Sdk.Beta.Be.ScfdAdapters.Module.csproj#L32
[bridge]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/OlxAdapter/WoD.Sdk.Beta.Be.ScfdAdapters.Olx.csproj#L7
[olx]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Olx/WoD.Sdk.Beta.Be.Scfd.Sources.Olx.csproj#L19
[afisha]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Afisha/WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.csproj#L11
[broker]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection.Abstractions/Collection/ISourceCollectionBroker.cs#L20
[adapter]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/ISourceAdapter.cs#L20
[isolation]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/Directory.Build.targets#L21
[contract]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/Directory.Build.targets#L94
[friend]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/WoD.Sdk.Beta.Be.Scfd.Module.csproj#L48
[app]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/apps/web/package.json#L24
[ui]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.frontend-services/packages/fe-scfd/package.json#L18
[image]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/deployment/Dockerfile#L68
[entry]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/deployment/Dockerfile#L74
[staged]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/Directory.Build.props#L104
[list]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/scripts/packable-projects.sh#L26
[release]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/scripts/verify-release-packages.sh#L69
[analyzer]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/Directory.Build.props#L138
