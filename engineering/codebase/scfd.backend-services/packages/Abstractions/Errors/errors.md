# Errors

*Last updated: 2026-12-29*

> Every error a caller can receive has a stable key and speaks English, Russian and Uzbek. This is the recipe.

The mechanism is generic and staged: [error texts](../../../to-extract/be/packages/Abstractions/Foundation/Errors/errors.md). SCFD adds
`ScfdErrorText.Of`, which takes the three languages as parameters, so a text without one of them does not compile.

## What a caller gets

```json
{ "status": 404, "code": "NotFound", "messageKey": "pipelines.not_found", "params": { "pipelineId": "…" },
  "detail": "Конвейер с идентификатором … не найден." }
```

- `messageKey` is the error's machine-readable code; `code` stays the error type's name
- `params` holds the arguments of the sentence by name, the same for every reader; a sentence without arguments has none. A number stays a number, a word
  of its own (a kind of work) goes out as its key, anything else as the English sentence shows it
- a host that forwards a refusal says it whole: `packages/Client` gives the key and the arguments back on the `AppError`, and those of the `errors` on
  their `FieldError`. The host registers the texts it answers with: `AddErrorTexts(typeof(ScfdErrorText).Assembly)`
- an error with the SDK's own sentence (`AppErrorFactory.Unauthorized()`) has no `messageKey`, and the SDK translates it by its type
- `Accept-Language` picks the language: `en`, `ru`, `uz` and their regions; anything else gets English. `uz-Cyrl` gets the Latin text
- a file not moved yet answers Russian and Uzbek callers with the general sentence of its error type, and English as before
- `Validation:Translation` of the host's configuration has the last word: `Enabled`, or a text under `Messages:ru:<key>`

Logs, verbs, boot refusals and stored rows keep the English text: `AppError.Message` is always English.

## Declare a text

Beside the errors it belongs to, in a static class `{Subject}ErrorTexts`:

```csharp
public static readonly ErrorText TenantSlugTaken = ScfdErrorText.Of("tenants.slug_taken",
    en: "A tenant with the slug '{slug}' exists.",
    ru: "Рабочее пространство с кодом «{slug}» уже есть.",
    uz: "«{slug}» kodli ish maydoni allaqachon bor.");
```

- key: `{resource}.{reason}`, lowercase words joined by `_`; the resource as its route names it (`content_sources`, `api_keys`, `runs`), the reason as a state (`not_found`, `slug_taken`, `inactive`), never as advice
- a key is permanent once released; the sentence may change. `PageTokenInvalid` is older than this form and stays
- one key per cause: two sentences a caller would handle differently are two texts, the same sentence in two files is one
- English stays byte for byte what it was; Russian and Uzbek say the same thing shortly, by meaning. Uzbek is Latin with the plain apostrophe
- after a number Russian takes `{max, plural, one {…} few {…} many {…} other {…}}`; Uzbek takes one form (`{max} ta post`)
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

- `WithText` follows the validator it belongs to. It sets the rule's code to the key and its message to the English text; the translation finds the code
- the text's arguments are the operands the validator publishes, spelled as it spells them: `{MinLength}`, `{MaxLength}`, `{ComparisonValue}`, `{From}`, `{To}`. A value of ours is added in the rule with `context.MessageFormatter.AppendArgument`
- never use `{PropertyValue}` (the SDK strips it) or `{PropertyName}` (an English label): the client shows the message beside the field
- **standard codes need no text of ours**: `NotEmptyValidator`, `NotNullValidator`, `EmptyValidator`, `NullValidator`, `EqualValidator`, `NotEqualValidator`, `GreaterThanValidator`, `GreaterThanOrEqualValidator`, `LessThanValidator`, `LessThanOrEqualValidator`, `InclusiveBetweenValidator`, `ExclusiveBetweenValidator`, `LengthValidator`, `MinimumLengthValidator`, `MaximumLengthValidator`, `ExactLengthValidator`, `EmailValidator`, `CreditCardValidator`, `EnumValidator`, `StringEnumValidator`, `ScalePrecisionValidator`, and the staged `StorableTextValidator`, `MaximumCountValidator`
- `RegularExpressionValidator` and `PredicateValidator` are covered too, but only with "wrong format" and "not allowed": give `Matches` and `Must` a text of ours whenever the caller can act on more
- a rule across fields names the field the caller changes (`OverridePropertyName`) and always has a text of ours

`errors` is one array for validators and model binding: `{ property, code, message, params }`; `detail` repeats their messages. `property` is the wire's camelCase path
(`schedules[0].timeZone`); a validator names members as C# does, and the host writes them so.

## Sentences a run keeps

A run, an attempt and an operation keep how they went as a sentence. The store keeps it in English and, beside it, what says it again:

```csharp
return new StepResult { OutcomeType = FetchOutcomeType.Blocked, Message = RunStepTexts.ClaimedOut.ToText([("count", 3)]) };
```

| Stored | Where |
|---|---|
| the English sentence | `runs.message`, `step_attempts.message`, `message` of an operation in `step_attempts.operations` |
| the text's key | `message_key`, and `messageKey` of an operation |
| the text's arguments by name | `message_args`, and `messageArgs` of an operation |

- `Message` is a `LocalizableText`. `ToText` keeps the key; `LocalizableText.Of(error)` keeps that of an error's text; a plain string is a text from outside and has none
- outside texts are a provider's or a parser's own words, an outcome's or an exception's name and a challenge's evidence code. Every other sentence is declared
- a sentence inside a sentence is an argument and keeps its own key: `PageTexts.UnparsedBecause` takes a `{reason}`, `RunStepTexts.Pair` joins two
- an argument is a value the English sentence already shows, so a row holds nothing new. Arguments longer than 4096 characters together are not kept, and the row has its English sentence alone
- a statement that writes `message` writes both columns beside it, or a new sentence would keep the key of the old one
- a key in a row outlives the code: a key or an argument that a text no longer has leaves the English sentence, never an error

The API says the sentence in the reader's language as it writes the JSON (`AddLocalizableTexts` in `HostConfiguration`), so every model that
carries a `LocalizableText` follows, `PipelineStageModel.ReadinessError` too, and its field stays one string. Nothing stores or caches the
answer. A row without a key, a key the host does not know and any other language give the stored English. The client package reads the
string back without a key. `work_item.last_error` is English only: no contract carries it.

To add a sentence: declare it in the `{Subject}Texts` beside its code, build it with `ToText`, and lower `UnmovedSentences.txt` when it was a string.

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
6. A project that declares its first text registers its assembly where the host composes it: `services.AddErrorTexts(typeof(X).Assembly)`. `Scfd.Abstractions` (it holds the texts of `Scfd.Validation` too), `Scfd.Module`, `Scfd.Hosting`, `Scfd.Infrastructure`, `sources/Module` and the source adapters are registered; a new adapter joins `sources/Module/SourceErrorTextRegistration.cs`.
7. Lower the number in the list, or drop the line at 0, and run `ErrorTextTests` and `ErrorTextRegistrationTests`.

## Add a language

Labels and descriptions follow [localized texts](../Localization/localized-texts.md#add-a-language). For errors, add it to
`ScfdLanguageConstants` and as a parameter of `ScfdErrorText.Of`: the build then lists every text that lacks it. The SDK needs
its error type texts, and the staged `ValidatorTextConstants` and `RequestErrorTexts` need the language too.

## What the tests hold

| Test | Holds |
|---|---|
| `ErrorTextTests` (architecture) | keys unique and well formed, no sentence under two keys, every language, the same arguments, the plural forms, the arguments at each call, no new string error |
| `SentenceTests` (architecture) | no new sentence from a string, the key and the arguments in every statement that writes a message |
| `DemoServerTextTests` (architecture) | the sentences and labels the console's demo repeats (`apps/web/src/application/language/texts/*Demo.ts`), word for word |
| `ErrorTextRegistrationTests` | the host registers the texts of every assembly it references |
| `ErrorAnswerTests` | the answers over HTTP: language, key, field errors, configuration |
| `RequestValidatorTests`, `RequestValidationTests` | the rules of a request body ([request validation](validation.md)) |
| `StoredSentenceTests`, `StoredOperationTests` | what a row keeps, and a row that is older, longer or broken |
| `RunSentenceEndpointTests` | a run's sentences over HTTP in each language, and the English bodies byte for byte |
