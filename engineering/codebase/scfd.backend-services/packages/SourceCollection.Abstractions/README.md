# WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions

The SCFD contracts for reading registered publishers, sources and collection policies.
`WoD.Sdk.Beta.Be.Scfd.Abstractions` references this package. The public namespaces stay the same.

| Namespace under `WoD.Sdk.Beta.Be.Scfd` | Types |
|---|---|
| `ContentPublishers.Models` | `ContentPublisherDto` |
| `Sources` | `ContentSourceModel`, `ContentSourceStatus`, `ModelProcessingModeType` |
| `Sources` | `CapabilityPolicy`, `StepCapabilityPolicy` |

The registration broker and the HTTP API share `ContentPublisherDto`. Its key is a string and its logo
is a Files identifier. The publisher's source collection stays in the store.

ECA defines the source read method. The Platforms contract defines the platform type, and the Collection
contract supplies the robots policy. The models expose the source's current state and operational settings.
