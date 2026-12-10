# World

*Last updated: 2026-12-10*

> The real-world entities every WoD product can share -- parties, platforms and posts -- bound for the
> `wod-sdk-beta.world` repository. Until it exists they live here, shaped as that repository will be, and SCFD reads
> them, never the other way.

| Package | Contracts |
|---|---|
| `WoD.Sdk.Beta.Be.World.Parties.Abstractions` | `IParty`, `IPerson`, `IOrganization`, `IBrand`, `IFacility`, `IMembership` |
| `WoD.Sdk.Beta.Be.World.Platforms.Abstractions` | `IPlatform`, `IMarket`, `ISurface`, `ITaxonomy`, `IAccount`, `IBot` |
| `WoD.Sdk.Beta.Be.World.Posts.Abstractions` | `IPost` |

- each family references only the families above it: Platforms reads Parties, Posts reads both
- the contracts carry no members yet; a member lands once its relation is confirmed -- wow-two-ws
  `conventions/development/contract-first.md`
- not packed until the contracts carry members and the release covers `WoD.Sdk.Beta.Be.World.*`
- the model behind them: [real-world model](../../../../architecture/real-world-model/real-world-model.md)
