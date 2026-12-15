# WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions

The SCFD models a consumer uses to read registered publishers, sources and collection policies.
`WoD.Sdk.Beta.Be.Scfd.Abstractions` references this package. The public namespaces stay the same.

| Namespace under `WoD.Sdk.Beta.Be.Scfd` | Types |
|---|---|
| `ContentPublishers.Models` | `ContentPublisherModel` |
| `Sources` | `ContentSourceModel`, `ContentSourceStatus`, `ModelProcessingModeType` |
| `Sources` | `CapabilityPolicy`, `StepCapabilityPolicy` |

ECA defines the source read method. The Platforms contract defines the platform type, and the Collection
contract supplies the robots policy. The models expose the source's current state and operational settings.
