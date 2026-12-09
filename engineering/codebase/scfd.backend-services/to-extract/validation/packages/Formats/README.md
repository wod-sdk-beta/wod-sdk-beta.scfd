# WoW2.Sdk.Beta.Be.Validation.Formats

FluentValidation rule extensions for generic formats: trimmed text and the form of an http address. They name no domain
concept, so a validator of any domain takes them and keeps its own refusal message with `.WithMessage(...)`. It references
FluentValidation and holds no SCFD type.

| Class | Extensions |
|---|---|
| `TextValidationExtensions` | `MustBeTrimmed(message)` — no leading or trailing whitespace |
| `UrlValidationExtensions` | `MustBeHttpUrl()` — absolute `http` or `https`; `MustHaveNoUserInfo()`; `MustNotUseIpLiteralHost()` — a DNS host name, never an IPv4 or IPv6 literal; `MustHaveNoFragment()`; `MustBeAbsoluteForm()` — equal to its own `Uri.AbsoluteUri`; `MustFitLength(maxLength)` — the absolute form fits `maxLength` characters |

Each extension takes an `IRuleBuilder<T, TProperty>`, adds one rule with a generic message and never sets a cascade mode:
the validator decides it. An address check reads `Uri.AbsoluteUri`, so a rule chain starts with `NotNull()` and
`MustBeHttpUrl()` under `CascadeMode.Stop`.

```csharp
RuleLevelCascadeMode = CascadeMode.Stop;

RuleFor(spec => spec.Url)
    .NotNull()
    .MustBeHttpUrl()
    .WithMessage("Supply the source URL as an absolute http or https address.")
    .MustNotUseIpLiteralHost()
    .When(spec => spec.IsWeb, ApplyConditionTo.CurrentValidator);
```

The package is bound for the SDK. Until it is extracted it lives in the SCFD repository under `to-extract/validation/`,
is packed and published on SCFD's `be-v*` line, and is read by SCFD (never the other way).

```bash
dotnet add package WoW2.Sdk.Beta.Be.Validation.Formats --prerelease
```
