# AI contract additions

`WoD.Sdk.Beta.Be.Ai.Abstractions.ToExtract` stages two additions to `WoD.Sdk.Beta.Be.Ai.Abstractions`. It is BCL-only.

## Spend guard

`IProcessingBudget` reads the spend and holds calls to the limit. The implementation is
[`WoD.Sdk.Beta.Be.Ai.Budgets`](../Budgets/README.md).

```csharp
using var reservation = await budget.ReserveAsync("sort-mail", ct);
if (reservation is null)
    return Refused((await budget.ReadAsync(ct)).SpentUsd);

var run = await runner.RunAsync(request, ct);
if (run is Result<AiRunModel>.Success { Value: { FromCache: false } answer })
    reservation.Settle(answer.CostMicroUsd);
```

- `ReserveAsync` returns null only at the hard limit. While the calls in flight fill what is left it waits for one to end.
- `Settle` counts the cost at once. Disposing without it, as after a failure or a cancellation, gives the hold back.
- An implementation that only reads inherits a `ReserveAsync` that holds nothing and refuses at the hard limit.

## Answer repair

`AnswerRepairer` prepares a model's answer for a strict read. Run the use case with `AiRunRequest.CheckEnums` false, parse the
output to a `JsonObject`, repair it in place, then read it.

```csharp
var repairer = new AnswerRepairer(wire, new AnswerRepairOptions
{
    UnplacedMethod = UnplacedValueMethod.Drop,
    FallbackNames = ["Unknown"],
    Aliases = new Dictionary<Type, IReadOnlyDictionary<string, string>>
    {
        [typeof(Color)] = new Dictionary<string, string> { ["navy"] = "darkBlue" },
    },
});
var result = repairer.Repair(answer, typeof(PaintOrder));
```

- The allowed values are the enum members of the answer's type, named by the options it is read with.
- Letter case, spaces, `-` and `_` do not matter. An alias is another word for a value. Neither leaves an entry.
- A value that matches nothing follows `UnplacedMethod`:

| Method | A single value | A list item |
|---|---|---|
| `Drop` | the fallback, else null where the field takes it, else the answer is rejected | left out |
| `Reject` | the answer is rejected | the answer is rejected |
| `Keep` | stays as written | stays as written |

- A property the type lacks is removed. A repeated list value goes. A member in `OptionalMembers` that is missing becomes null.
- `Status` says `Accepted`, `Repaired` or `Rejected`. `Repairs` names each value outside its list and each unknown property,
  with its path. `Value` is the model's own text: cut and check it before you store or log it.
- A wrong JSON type or a missing required member is not judged. The strict read rejects it.
- `AnswerChoices` matches one text against a list known only at run time.
