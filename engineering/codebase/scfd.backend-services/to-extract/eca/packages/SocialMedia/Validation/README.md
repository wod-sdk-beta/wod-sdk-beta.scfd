# WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation

FluentValidation rule extensions over a platform's own facts, which `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` holds: a post
source's address is exactly its platform's. A validator of any domain takes them and keeps its own refusal message with
`.WithMessage(...)`. It references `SocialMedia.Abstractions` and FluentValidation and holds no SCFD type.

| Class | Extensions |
|---|---|
| `PostSourceAddressValidationExtensions` | `MustBeAPlatformAddress(type)` — the address is exactly the shape `PostSourceTypeConstants.AddressShapes` holds for the type `type` reads from the validated object: the platform's prefix, a handle its pattern accepts, its suffix; a type with no shape, such as a website, passes |

Each extension takes an `IRuleBuilder<T, TProperty>`, adds one rule with a generic message and never sets a cascade mode:
the validator decides it. The check reads `Uri.AbsoluteUri`, so a rule chain starts with `NotNull()` under
`CascadeMode.Stop`.

```csharp
RuleLevelCascadeMode = CascadeMode.Stop;

RuleFor(spec => spec.Url)
    .NotNull()
    .MustBeAPlatformAddress(spec => spec.Type)
    .WithMessage(spec => $"Supply a {spec.Type} source as {PostSourceTypeConstants.AddressShapes[spec.Type].Describe()}.");
```

The package is bound for the social media repo, with its Abstractions. Until that repo exists it lives in the SCFD repository
under `to-extract/eca/packages/SocialMedia/`, is packed and published on SCFD's `be-v*` line, and is read by SCFD (never the other way).

```bash
dotnet add package WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation --prerelease
```
