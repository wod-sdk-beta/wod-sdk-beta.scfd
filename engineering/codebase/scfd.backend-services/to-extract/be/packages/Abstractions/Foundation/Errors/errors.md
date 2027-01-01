# Error texts

*Last updated: 2027-01-01*

> One declaration holds an error's stable key and its default text; the error is built from it.

`ErrorText` belongs in the kernel's `src/Abstractions/Foundation/Errors/`, beside `AppError`.

```csharp
public static readonly ErrorText TeaLimit = new("tea.limit", "Take at most {max} cups of {kind}.");

return TeaLimit.ToError(AppErrorType.Conflict, [("max", 3), ("kind", GreenTea)]);
```

| Piece | Target | What it does |
|---|---|---|
| `ErrorText` | `src/Abstractions/Foundation/Errors/` | the declaration; `ToError` builds the `AppError`, `ToText` the sentence alone |
| `ErrorTextExtensions` | the same folder | `error.MessageKey()`; `error.WithMessageKey(key, arguments)` for a client that read them from a body; `assembly.DeclaredErrorTexts()`, the texts of its static fields |
| `WithText(text)` | `src/Foundation/Validation/` | a rule's code and message from a declared text |
| `AddFieldProblems()` | `src/Web/ExceptionHandling/` | one shape of `errors` for validators and model binding |
| `ErrorTextChecks` | `src/Testing/Errors/` | the key check a package's tests run over its texts |

## The declaration

- the default text takes `{name}` and `{name:format}`; a plural form, a repeated brace or a reserved name (`messageKey`, `params`, `problemExtensions`, `retryAfter`, `wwwAuthenticate`) throws when the text is declared
- an argument is named at the call, in any order; a missing or unknown name throws an `ArgumentException`
- an argument that is a word of its own, such as a kind of work, is an `ErrorText` without arguments: the sentence shows its text, the problem body its key
- the error's metadata is `messageKey`, the arguments by name and `problemExtensions`, which puts the key and the arguments into the problem body

## The problem body

```json
{ "code": "Conflict", "messageKey": "tea.limit", "params": { "max": 3, "kind": "tea.green" }, "detail": "Take at most 3 cups of green tea." }
```

- `params` is there when the text takes arguments. A number and a truth value stay what they are, a word of its own is its key, any other value
  is the text the sentence shows
- a client puts both back with `WithMessageKey` and turns a word's key into its `ErrorText`, which it finds in the assembly that declares it. The error
  then reads like the one the service built, and a host's own problem body repeats the key and the arguments
- a name that the body or its headers reserve is dropped on the way back, so a foreign answer cannot set a header

## A sentence without an error

A place that keeps no error, such as a stored row, takes the sentence alone:

```csharp
row.Text = TeaLimit.ToText([("max", 3), ("kind", GreenTea)]);   // "Take at most 3 cups of green tea."
```

## Cost

- the default text becomes a `CompositeFormat` once, when it is declared; an error adds its message, one array of values and one small entry view
- an error without arguments shares its metadata and allocates what `AppErrorFactory` does (88 bytes)
- a sentence without arguments is the declared string itself
- with arguments an error allocates about 100 bytes more than an interpolated string (one id: 232 to 344 bytes; three strings: 296 to 392)

## Why the default text is not filled by the template mapper

`MessageTemplateMapper` is in the runtime package, and contract packages declare errors with the kernel alone. The base library's
composite format reads the same `{name:format}`.

## Field errors

`AddFieldProblems()` replaces the framework's answer to an unreadable request, so both kinds of failure read alike:

```json
{ "code": "Validation", "errors": [{ "property": "schedules[0].timeZone", "code": "request.value_invalid", "message": "…" }] }
```

- `property` is the path in the JSON body in camelCase, or the query name; the whole body is an empty path
- a value the request does not carry is `request.value_missing`, any other `request.value_invalid`; the message is the framework's own sentence
- a member the body leaves out is `request.value_invalid`: the framework tells it from a wrong value only in its sentence
- `detail` is the messages of the fields, each once; a word among a rule's `params` (an `ErrorText`) goes out as its key
- a key in brackets (`steps[Detail].lane`) stays as the caller wrote it
- `AddFieldProblems` goes beside `AddControllers`, in either order

## At the move

- `AddFieldProblems` folds into `AppErrorProblemDetailsFactory` and `AddHttpProblemDetails`; the decorator goes
