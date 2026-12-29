# Validation rules

*Last updated: 2026-12-29*

> Generic FluentValidation rules and the helpers around them, bound for the runtime's `src/Foundation/Validation/`.

| Piece | Target | What it does |
|---|---|---|
| `MustBeStorableText()` | `Formats/` | refuses what PostgreSQL cannot hold: a NUL or an unpaired surrogate; the overload takes a value with several texts |
| `MustFitTrimmed(max)` | `Formats/` | the longest trimmed text, under the library's own `MaximumLengthValidator` code |
| `MustBeName(max)` | `Formats/` | not blank, storable, within the limit once trimmed |
| `MustBeKey(max, pattern)` | `Formats/` | a nonempty key within its limit that matches its pattern |
| `MustHaveAtMost(max)` | `Formats/` | the most items of a list; reads no more than one item past the limit |
| `StorableText` | `Formats/` | the same check for code: a text, or a JSON value with its names |
| `WithText(text)` | the folder | a rule's code and message from a declared `ErrorText` |
| `RuleForPayload(member, validator)` | the folder | a command's body under its own validator; the paths start at the body |
| `AddFailure(property, text, arguments)` | the folder | a failure of one item, reported by a rule that reads the whole list |
| `Check(instance)` | the folder | `Validate`, with the fields' sentences as the error's message |
| `ToFieldError(property, arguments)` | the folder | the error of one field that only code beside the stored data can judge |

- `StorableTextValidator` and `MaximumCountValidator` (`{MaxCount}`) are codes of these rules; `AddValidatorTexts()` holds their
  Russian and Uzbek texts
- a rule never calls `Cascade`: the validator that uses it decides

## At the move

- `Check` can become what `IValidator<T>.Validate` does: a `ValidationError` whose message says nothing is of no use to a log
- the published translation lists only the library's codes, so the two new ones go into its tables
