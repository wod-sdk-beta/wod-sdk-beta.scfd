# Request validation

*Last updated: 2026-12-29*

> Every input rule is a line in a validator: it names the field, a stable code and its operands. This is the recipe.

[Errors](errors.md) holds the texts and the shape of the answer. The generic rules are staged:
[validation rules](../../../to-extract/be/packages/Core/Foundation/Validation/validation.md).

## Input or operation

| The check reads | It is | Answer |
|---|---|---|
| the body or the query alone: range, length, format, allowed set, required, across fields, repeats inside a list | a validator rule | 400 with `errors` |
| the body and what this host offers: the clock, the registered processors | a validator rule; the validator takes a small contract (`IPipelineCapabilities`) or `IUtcClock` | 400 with `errors` |
| a field against the stored target, such as a cursor of another list | `text.ToFieldError(path, arguments)` in the broker | 400 with `errors` |
| rows: missing, taken, in a wrong state | an operation error with a key | 404, 409 |
| the caller's rights | an operation error with a key | 401, 403 |

## Where a validator lives

- a type of the contract (`packages/Abstractions`): `packages/Validation/{Area}/Validators/`. The module and the fakes of
  `packages/Testing` run the same rules, and the contract stays free of the validation library
- a type only one project knows: `Validators/` beside it, in that project
- the name is the validated type's name and `Validator`: `TenantRegistration` has `TenantRegistrationValidator`; it is `internal sealed`
- a nested object has its own validator, attached with `SetValidator`; the parent names it in a `<seealso>`
- never a validator of a primitive (`string`, a number, a `Guid`): the container would give it to every value of that type
- a validator is a singleton and takes no scoped service (`ValidatorRegistrationTests`)

## When it runs

The **target** is what the route names (`/api/pipelines/{pipelineId}`). An id inside the body is a reference, not a target.

| Request | Who runs the validator |
|---|---|
| without a target | the mediator, before the handler: `{Command}Validator` over the body's validator. The broker checks again, for callers that do not come over HTTP |
| with a target | the broker, after the target is found and access is checked; the handler, when no broker method takes the whole input |

```csharp
// no target: the whole validator of the command
public RegisterTenantCommandValidator(FluentValidation.IValidator<TenantRegistration> registration) =>
    this.RuleForPayload(command => command.Registration, registration);

// every broker method that takes the body, its first lines or right after the target
if (tenantValidator.Check(registration) is { } invalid)
    return Result<TenantModel>.Fail(invalid);
```

- the broker takes the SDK's `IValidator<T>` in its constructor and calls `Check`, never `Validate`: `Check` puts the sentences into the
  error's message, which a verb, a log or a caller in the process reads
- never write a validator of a command or query that carries a target's id: the mediator would answer 400 before 404. Loose query
  values of such a query go into a record of their own (`PipelineDiscoveryPage`), and the handler checks it
- the scan of `AddScfd` registers the validators of `Scfd.Validation` and `Scfd.Module`, the host those of `Scfd.Infrastructure` and
  `sources/Module`. Nothing is registered by hand
- a handler that judges access before the rules reads an unchecked body: a list may still hold a null
- an update is judged by what it changes: the broker takes what is stated again as stored out of the input first (`NewInput` in
  `ModuleRegistrationBroker`), so a row the rules now refuse can still be edited
- code without a container (a boot check, a planner) runs the validator through a static method such as `RegistrationRules.ValidateLimits`

## Write the rules

```csharp
public TenantRegistrationValidator()
{
    RuleLevelCascadeMode = CascadeMode.Stop;

    RuleFor(registration => registration.Slug)
        .NotEmpty()
        .MustFitTrimmed(RegistrationConstants.MaxSlugLength)
        .Must(slug => SlugRegex().IsMatch(TenantSlug.Normalize(slug)))
        .WithText(RegistrationErrorTexts.TenantSlugMalformed);

    RuleFor(registration => registration.Name)
        .MustBeName(RegistrationConstants.MaxNameLength);
}
```

- one `RuleFor` per field, one call per line; the constructor sets `RuleLevelCascadeMode = CascadeMode.Stop`, so a field
  answers its first broken rule and every broken field answers
- a list rule adds `.Cascade(CascadeMode.Continue)` after `RuleForEach`: without it the first broken item hides the others. Its first rule is `.NotNull()`
- a dictionary names its key in the path: `.OverrideIndexer((_, _, step, _) => $"[{step.Key}]")` gives `steps[detail].lane`
- a rule over a whole list that names one item uses `Custom` and `context.AddFailure($"{context.PropertyPath}[{index}].Type", text, arguments)`
- a rule across fields sits on the field the caller changes; a rule of the whole object ends with `.OverridePropertyName(string.Empty)`
- a rule that needs another one to hold goes into its `.DependentRules(...)`, or lets the broken value pass
- a rule for some cases only: `When(...)` around it, or `.When(..., ApplyConditionTo.CurrentValidator)` after one check
- an argument of the text is added in the rule: `context.MessageFormatter.AppendArgument("Step", key)`. A word that differs by language is an
  `ErrorText` without arguments (`WorkTypeTexts.Of(type)`); the answer's `params` carry its key

## Which text

1. The old sentence spoke of one rule: it stays byte for byte, as a declared text, with `.WithText(...)`.
2. The old sentence joined several rules: each part the library says itself (required, longest, shortest, a range, a count) takes the
   standard code without a text; each other part gets a text of its own.
3. A new bound takes the standard code.

Standard here means the list of [errors.md](errors.md#give-a-validation-rule-a-text) and two staged codes: `StorableTextValidator`, `MaximumCountValidator`.

## Bounds and shared rules

- every string and list of a request has a bound that fits its column or its use. A longer value is refused, never cut
- the readers of this host save through the same capture rules, and a refused capture is a lost post: a bound there is what the largest page
  holds or what an index takes (`PostCaptureConstants`), never a guess
- a stored string is `MustBeStorableText()`: PostgreSQL takes no NUL and no half of a surrogate pair, and the caller would get 500. A
  name is `MustBeName(max)`; a text stored trimmed is `MustFitTrimmed(max)`; a list is `MustHaveAtMost(max)`; a key is `MustBeKey(max, pattern)`
- a limit is a constant of the contract (`PipelineConstants.MaxPagesCap`), read by the rule and by everything that repeats it. The console
  still holds copies of its own (`PipelineSchedule.ts`): change both
- a rule set two validators use is an extension in `packages/Validation/{Area}/Extensions/{Concept}ValidationExtensions.cs`; one
  validator's rules stay inline; a rule that names no SCFD concept goes to the staged package, even for one user
- two forms with two verdicts get one: the value the engine really supports. The report names it

## Move a file

1. List its checks and sort them by the first table. Look for the same rule in the fake, in a controller and in a verb.
2. Declare the missing texts beside the concept (`{Subject}ErrorTexts`), by [errors.md](errors.md#declare-a-text).
3. Write the validator, and the command's one when the route names no target.
4. Give the broker `IValidator<T>`, replace the checks with one `Check`, and drop `!`, `??` and trims the rules made needless.
5. Let the fake run the same validator (`FakeRegistrationBroker`: `Adapt(new TenantRegistrationValidator())`) and delete its copy of the rules.
6. Move the file's other errors by [errors.md](errors.md#move-a-file).
7. Tests: the edges of every rule as path and code (`RequestValidatorTests` in `Scfd.Tests.Unit/{Area}`), one HTTP case per field kind in three
   languages (`RequestValidationTests` in `Scfd.Tests.E2E`), and the path and code in the conformance suite when a fake shares the rule.
8. Compare old and new answers over the edges: every verdict that changes stands in the report.
9. Lower the file's number in `UnmovedErrorTexts.txt`.

## What the answer looks like

```json
{
  "status": 400, "code": "Validation",
  "detail": "Интервал должен быть не меньше 5 минут.",
  "errors": [{ "property": "schedules[0].every", "code": "schedules.interval_too_short", "message": "Интервал должен быть не меньше 5 минут.", "params": { "MinMinutes": 5 } }]
}
```

- `detail` repeats the messages, each once, for a caller that reads nothing else
- a body that cannot be read (a wrong JSON type, no body, a missing member) answers the same shape with `request.value_invalid` or `request.value_missing`
- a member the contract does not know is ignored
- `packages/Client` turns `errors` back into a `ValidationError`; its paths are the wire's, in camelCase

## What the tests hold

| Test | Holds |
|---|---|
| `RequestValidatorTests` (architecture) | a body has a validator, unless it holds flags only; something runs it; no message with a target is validated by the mediator |
| `RequestValidatorTests` (unit) | the path and code of every rule at its edges |
| `ValidatorRegistrationTests` (unit) | every host shape registers each validator its services ask for; an unregistered one would be skipped in silence |
| `RequestValidationTests` (E2E) | the answers over HTTP, in three languages |
