# Errors

*Last updated: 2027-01-01*

> Every error a caller can receive has a stable key and an English sentence. This is the recipe.

The mechanism is generic and staged: [error texts](../../../to-extract/be/packages/Abstractions/Foundation/Errors/errors.md).

## What a caller gets

```json
{ "status": 404, "code": "NotFound", "messageKey": "pipelines.not_found", "params": { "pipelineId": "…" },
  "detail": "No pipeline has the id …." }
```

- `messageKey` is the error's machine-readable code; `code` stays the error type's name
- `params` holds the arguments of the sentence by name; a sentence without arguments has none. A number stays a number, a word of its own (a kind of
  work) goes out as its key, anything else as the sentence shows it
- a host that forwards a refusal says it whole: `packages/Client` gives the key and the arguments back on the `AppError`, and those of the `errors` on
  their `FieldError`
- an error with the SDK's own sentence (`AppErrorFactory.Unauthorized()`) has no `messageKey`

## Declare a text

Beside the errors it belongs to, in a static class `{Subject}ErrorTexts`:

```csharp
public static readonly ErrorText TenantSlugTaken = new("tenants.slug_taken", "A tenant with the slug '{slug}' exists.");
```

- key: `{resource}.{reason}`, lowercase words joined by `_`; the resource as its route names it (`content_sources`, `api_keys`, `runs`), the reason as a state (`not_found`, `slug_taken`, `inactive`), never as advice
- a key is permanent once released; the sentence may change. `PageTokenInvalid` is older than this form and stays
- one key per cause: two sentences a caller would handle differently are two texts, the same sentence in two files is one
- no sentence is glued from parts: two endings are two texts, and a word that changes (a stage's name) is a text of its own, passed as an argument
- a word passed as an argument is declared in `Scfd.Abstractions`, or the client knows it by its key alone
- arguments are camelCase (`{contentSourceId}`); a text a validator uses takes the validator's operand names (`{MaxLength}`)

## Build an error

```csharp
public static AppError TenantSlugTaken(string slug) =>
    RegistrationErrorTexts.TenantSlugTaken.ToError(AppErrorType.Conflict, [("slug", slug)]);
```

- an error more than one form returns (module, client, fake) goes through a factory in `*Errors`; one used in one place may call `ToError` there
- pass an error on whole: `error with { Type = AppErrorType.Conflict }`, never `AppErrorFactory.Conflict(error.Message)`, which drops the key

## Give a validation rule a text

Where a validator lives, when it runs and how to move a check into one: [request validation](validation.md).

```csharp
RuleFor(declaration => declaration.Slug)
    .MaximumLength(RegistrationConstants.MaxSlugLength)                  // standard code, no text of ours
    .Matches(SlugPattern).WithText(RegistrationErrorTexts.TenantSlugMalformed);  // our key and sentence
```

- `WithText` follows the validator it belongs to. It sets the rule's code to the key and its message to the text
- the text's arguments are the operands the validator publishes, spelled as it spells them: `{MinLength}`, `{MaxLength}`, `{ComparisonValue}`, `{From}`, `{To}`. A value of ours is added in the rule with `context.MessageFormatter.AppendArgument`
- never use `{PropertyValue}` (the SDK strips it) or `{PropertyName}` (an English label): the client shows the message beside the field
- **standard codes need no text of ours**: `NotEmptyValidator`, `NotNullValidator`, `EmptyValidator`, `NullValidator`, `EqualValidator`, `NotEqualValidator`, `GreaterThanValidator`, `GreaterThanOrEqualValidator`, `LessThanValidator`, `LessThanOrEqualValidator`, `InclusiveBetweenValidator`, `ExclusiveBetweenValidator`, `LengthValidator`, `MinimumLengthValidator`, `MaximumLengthValidator`, `ExactLengthValidator`, `EmailValidator`, `CreditCardValidator`, `EnumValidator`, `StringEnumValidator`, `ScalePrecisionValidator`, and the staged `StorableTextValidator`, `MaximumCountValidator`
- `RegularExpressionValidator` and `PredicateValidator` say only "wrong format" and "not allowed": give `Matches` and `Must` a text of ours whenever the caller can act on more
- a rule across fields names the field the caller changes (`OverridePropertyName`) and always has a text of ours

`errors` is one array for validators and model binding: `{ property, code, message, params }`; `detail` repeats their messages. `property` is the wire's camelCase path
(`schedules[0].timeZone`); a validator names members as C# does, and the host writes them so.

## Sentences a run keeps

A run, an attempt and an operation keep how they went as a sentence, in `runs.message`, `step_attempts.message` and the `message` of an operation
in `step_attempts.operations`:

```csharp
return new StepResult { OutcomeType = FetchOutcomeType.Blocked, Message = RunStepTexts.ClaimedOut.ToText([("count", 3)]) };
```

- a sentence SCFD writes is declared in the `{Subject}Texts` beside its code and built with `ToText`
- outside texts are stored as they are: a provider's or a parser's own words, an outcome's or an exception's name and a challenge's evidence code
- a sentence inside a sentence is an argument: `PageTexts.UnparsedBecause` takes a `{reason}`, `RunStepTexts.Pair` joins two

## Move a file

1. Take the file's line in `tests/Scfd.Tests.Architecture/Errors/UnmovedErrorTexts.txt`: it says how many sites are left.
2. Sort them: a check on the caller's input becomes a [validator rule](validation.md); a state, a missing row or a refusal stays an operation error.
3. Declare the texts, one per cause, and check the sentence against its other sites, the fakes in `packages/Testing` included.
4. Replace the string, and only the string:

   ```csharp
   // before
   return Result<Guid>.Fail(AppErrorFactory.Conflict("The pipeline is not active."));
   // after
   return Result<Guid>.Fail(RunErrors.PipelineInactive());
   ```

5. Remove a helper that takes a message (`Invalid(string message)`) with its last call.
6. Lower the number in the list, or drop the line at 0, and run `ErrorTextTests`.

## What the tests hold

| Test | Holds |
|---|---|
| `ErrorTextTests` (architecture) | keys unique and well formed, no sentence under two keys, the arguments at each call, no new string error |
| `ErrorAnswerTests` | the answers over HTTP: key, arguments, field errors |
| `RequestValidatorTests`, `RequestValidationTests` | the rules of a request body ([request validation](validation.md)) |
| `RunSentenceEndpointTests` | a run's sentences over HTTP, byte for byte |
