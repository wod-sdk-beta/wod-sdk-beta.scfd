# Error texts

*Last updated: 2026-12-29*

> One declaration holds an error's stable key, its default text and its text in other languages; the error is built from it.

`ErrorText` belongs in the kernel's `src/Abstractions/Foundation/Errors/`, beside `AppError`. Translation itself stays the
runtime's `Web/ErrorTranslation`: this adds the declaration and hands its texts to `AddErrorTexts`.

```csharp
public static readonly ErrorText TeaLimit = new("tea.limit", "Take at most {max} cups of {kind}.", new Dictionary<string, string>
{
    ["ru"] = "Возьмите не больше {max, plural, one {# чашки} few {# чашек} many {# чашек} other {# чашки}}, сорт «{kind}».",
    ["uz"] = "{kind}dan ko'pi bilan {max} piyola oling.",
});

return TeaLimit.ToError(AppErrorType.Conflict, [("max", 3), ("kind", GreenTea)]);
```

| Piece | Target | What it does |
|---|---|---|
| `ErrorText` | `src/Abstractions/Foundation/Errors/` | the declaration; `ToError` builds the `AppError` |
| `LocalizableText` | the same folder | a sentence that is kept: its text as written, its key and its arguments; its JSON is the text |
| `ErrorTextExtensions` | the same folder | `error.MessageKey()`; `error.WithMessageKey(key, arguments)` for a client that read them from a body; `assembly.DeclaredErrorTexts()`, the texts of its static fields |
| `AddErrorTexts(assemblies)` | `src/Web/ErrorTranslation/` | registers the declared texts per language, once per assembly |
| `AddSupportedLanguageTranslation()` | `src/Web/ErrorTranslation/` | reads the caller's language by name against the supported ones |
| `AddLocalizableTexts()` | `src/Web/ErrorTranslation/` | writes a `LocalizableText` of a controller's answer in the request's language |
| `AddValidatorTexts()` | `src/Web/ErrorTranslation/` | Russian and Uzbek texts for the standard validator codes, without a field name |
| `WithText(text)` | `src/Foundation/Validation/` | a rule's code and message from a declared text |
| `AddFieldProblems()` | `src/Web/ExceptionHandling/` | one shape of `errors` for validators and model binding |
| `ErrorTextChecks` | `src/Testing/Errors/` | the checks a package's tests run over its texts |

## The declaration

- the default text takes `{name}` and `{name:format}`; a plural form, a repeated brace or a reserved name (`messageKey`, `params`, `problemExtensions`, `retryAfter`, `wwwAuthenticate`) throws when the text is declared
- a translation is a template of `MessageTemplateMapper`: the same arguments in any order, and plural forms where the language needs them
- an argument is named at the call, in any order; a missing or unknown name throws an `ArgumentException`
- an argument that is a word of its own, such as a kind of work, is an `ErrorText` without arguments: it is an `IFormattable`, so each language reads its own word
- the error's metadata is `messageKey`, the arguments by name and `problemExtensions`, which puts the key and the arguments into the problem body

## The problem body

```json
{ "code": "Conflict", "messageKey": "tea.limit", "params": { "max": 3, "kind": "tea.green" }, "detail": "Возьмите не больше 3 чашек, сорт «зелёный чай»." }
```

- `params` is there when the text takes arguments, and never depends on the reader. A number and a truth value stay what they are, a word of its own is its
  key, any other value is the text the default sentence shows
- a client puts both back with `WithMessageKey` and turns a word's key into its `ErrorText`, which it finds in the assembly that declares it. The error then reads
  like the one the service built: translation fills any language, and a host's own problem body repeats the key and the arguments
- a name that the body or its headers reserve is dropped on the way back, so a foreign answer cannot set a header

## A sentence that is kept

A sentence in a row or a message outlives the request that wrote it, so its reader's language is not known yet. `ToText` returns a
`LocalizableText`, which holds the default text and what says it again; `LocalizableText.Of(error)` takes both from an error.

```csharp
LocalizableText note = TeaLimit.ToText([("max", 3), ("kind", GreenTea)]);
row.Text = note.Text;                       // "Take at most 3 cups of green tea."
row.Key = note.Key;                         // "tea.limit"
row.Arguments = note.Arguments;             // max, kind
translation.Translate(httpContext, note);   // in the language of the request
```

- a string converts to a sentence without a key, a text from outside; a sentence never converts to a string by itself, so a lost key does not compile
- an argument may be a sentence itself and is said first. When one inside has no text in the language, the whole sentence stays as written
- `Translate` asks the host's catalog, then the registered texts, and ends in the text as written: an unknown key, a missing argument and an unknown language never fail
- `AddLocalizableTexts` puts a converter into MVC's `JsonOptions`; an entry there goes before the converter on the type. Outside a request, and with every other serializer options, the JSON is the text as written
- a store keeps the three parts in columns of its own; the JSON is for readers and drops the key

## Cost

- the default text becomes a `CompositeFormat` once, when it is declared; an error adds its message, one array of values and one small entry view
- an error without arguments shares its metadata and allocates what `AppErrorFactory` does (88 bytes)
- a sentence without arguments is one instance per declaration
- with arguments an error allocates about 100 bytes more than an interpolated string (one id: 232 to 344 bytes; three strings: 296 to 392)

## Why the default text is not filled by the template mapper

`MessageTemplateMapper` is in the runtime package, and contract packages declare errors with the kernel alone. The base library's
composite format reads the same `{name:format}`, and `ErrorTextChecks.Rendering` compares the two for every declared text. When
the mapper moves into the kernel, `ToError` can call it, and default texts get plural forms.

## Field errors

`AddFieldProblems()` replaces the framework's answer to an unreadable request, so both kinds of failure read alike:

```json
{ "code": "Validation", "errors": [{ "property": "schedules[0].timeZone", "code": "request.value_invalid", "message": "…" }] }
```

- `property` is the path in the JSON body in camelCase, or the query name; the whole body is an empty path
- a value the request does not carry is `request.value_missing`, any other `request.value_invalid`; the English message is the framework's own sentence, another language gets the code's text
- a member the body leaves out is `request.value_invalid`: the framework tells it from a wrong value only in its sentence
- `detail` is the messages of the fields, each once; a word among a rule's `params` (an `ErrorText`) goes out as its key
- a key in brackets (`steps[Detail].lane`) stays as the caller wrote it
- `AddFieldProblems` goes beside `AddControllers`, in either order

## The caller's language

The published service makes a culture of every tag in `Accept-Language`, and .NET keeps each culture for the life of the
process: a header of 3000 invented tags kept 2.5 MB, without a key or a sign-in. `AddSupportedLanguageTranslation()` compares the tags
with the supported languages first and hands the match over as the request's culture feature, so a caller's tag is never made a culture.
With no supported language configured it changes nothing.

## At the move

- the comparison goes into `ErrorTranslationService.Resolve`, and `SupportedLanguageTranslationService` goes
- `ErrorTextChecks` reads the mapper's plural rules, so the test kit gains a reference to the runtime
- `LocalizableText` translation asks as a field error, whose lookup ends in the authored message; with the source at hand it becomes a member of `IErrorTranslationService`
- `AddFieldProblems` folds into `AppErrorProblemDetailsFactory` and `AddHttpProblemDetails`; the decorator goes
- the built-in Uzbek type texts of core write `ʻ`, these write a plain apostrophe: pick one
