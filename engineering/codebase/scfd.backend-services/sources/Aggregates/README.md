# WoW2.Sdk.Beta.Be.Scfd.Sources.Aggregates

The registry-neutral Sources entities. They reference no ORM and no SCFD package; a store maps them to its own tables.
The package takes `WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions`, the kernel `WoW2.Sdk.Beta.Be.Abstractions` and
`WoW2.Sdk.Beta.Be.Data.Abstractions`. A consumer that only declares or reads takes `Scfd.Sources.Abstractions` alone.

| Namespace | Holds |
|---|---|
| `PostPublishers.Entities` | `PostPublisherEntity` — a publisher whose channels or branches are its post sources |

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Sources.Aggregates --prerelease
```
