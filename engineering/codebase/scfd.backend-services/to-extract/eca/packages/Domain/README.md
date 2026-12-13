# WoD.Sdk.Beta.Be.Eca.Domain.ToExtract

The ECA (External Content Access) domain: the provider-free enums reading content rests on, below the ECA contract
`WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`. It is BCL-only and references no project or package, so a package that must name a
read method without taking ECA's contract can reference it alone -- the Platforms contract does, one way. Lead doc:
[eca.md](../../eca.md).

| Namespace | Holds |
|---|---|
| `ContentSources.Enums` | `ContentSourceReadMethod` -- the way a content source is read (`Page`, `Sitemap`, `Feed`, `Api`) |

- the namespace root is ECA's, `WoD.Sdk.Beta.Be.Eca`, so the enum kept its namespace when it moved out of the contract
- which read methods each platform allows is the platform's own declaration: `[PlatformReadMethods]` on each
  `PlatformInstanceType` member, read through `PlatformReadMethods` (`WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract`)

```bash
dotnet add package WoD.Sdk.Beta.Be.Eca.Domain.ToExtract --prerelease
```
