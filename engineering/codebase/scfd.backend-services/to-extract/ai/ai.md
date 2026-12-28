# AI

*Last updated: 2026-12-29*

> The spend guard and the answer repair bound for the `wod-sdk-beta.ai` repository. They reference the AI contract and the
> staged core, never SCFD; SCFD is their first user.

| Project | Holds | Goes to |
|---|---|---|
| [`WoD.Sdk.Beta.Be.Ai.Abstractions.ToExtract`](packages/Abstractions/README.md) | `Budgets/`: `IProcessingBudget`, `BudgetReading` with `BudgetStatus` and `BudgetUsageModel`, `BudgetReservation` · `Answers/`: `AnswerRepairer`, `AnswerRepairOptions`, `AnswerRepairResult`, `AnswerChoices` | `packages/Abstractions/Budgets/` and `/Answers/` of the existing contract package |
| [`WoD.Sdk.Beta.Be.Ai.Budgets.ToExtract`](packages/Budgets/README.md) | the guard: `ProcessingBudget`, `BudgetCalculator`, `ProcessingBudgetOptions`, `AddProcessingBudget(sectionName)` | a new package `packages/Budgets/` |
| `Ai.Tests.Unit` (`tests/`) | both, over a fake log and a small sample answer | `Budgets/` and `Answers/` of the project of the same name there |

- not packed; the namespaces are already the target's, so the move drops the `.ToExtract` suffix and renames nothing
- isolation: `CheckAiIsolation` and `CheckAiContractReferences` in `Directory.Build.targets`
- `Budgets` also needs `FailureStreak`, `ExceptionNames`, `IUtcClock` and `AddUtcClock`, which wait in [`to-extract/be`](../be/be.md):
  core ships them first
- the guard's log ids 1201 to 1207 move with it, into the AI repository's own table

## What stays in SCFD

- `packages/Module/Budget/`: the section `Scfd:Processing:Budget`, the stored reason `budgetExhausted`, the refusal text and
  `AddScfdProcessingBudget()`
- `packages/Module/PostExtraction/AnswerNormalizer.cs`: the flag reasons and the answer's own `flags` list, the 40-character
  cut, the contact check and the minimum-stay rule

## Decisions

- **The target is `wod-sdk-beta.ai`, not core's `src/Ai`.** The inference log, the prices, the runner and the `CheckEnums`
  switch for a caller that repairs an answer itself are there. Core's folder adapts chat clients, vector stores and MCP, and
  keeps no cost.
- **The guard owns no table.** Every attempt is a row with its cost in the inference log before the runner answers, and the
  AI module deletes none. SCFD's `resource_usage` is no AI ledger: the engine writes the requests and bytes of website fetches
  there, so it stays with SCFD.
- **A package of its own for the guard.** It needs the contract only, so it serves a host that runs the AI module and one that
  calls the AI API; the contract package may hold no registration or options binding.
- **A call reserves its cost before it runs.** Without it the limit could be passed by all that ran until the next sum of
  the log (calls of 4 seconds, a sum each minute, the worst of 60 starting points):

  | Parallel calls | Past the limit before | With reservations |
  |---|---|---|
  | 1 | 15 calls | under 1 |
  | 4 | 63 calls | under 1 |
  | 16 (the engine's default slots) | 252 calls | under 1 |

- **A reservation lets the last call cross the limit.** `hard` means spent at or over the limit, so a call may start while the
  spend and the calls in flight are under it. Refusing a call that might not fit would stop the host short of `hard`, with
  queued work claimed and put back.
- **A repair takes its lists from the answer's type** and the options it is read with, so the list, the schema and the read
  never differ. A list known only at run time uses `AnswerChoices` alone.
- **A value with no place** is dropped, rejects the answer or is kept, by `UnplacedValueMethod`; SCFD drops. The caller gets one
  entry per lost value and words its own flags.
- **The names are SCFD's** (`IProcessingBudget`, `ProcessingBudgetOptions`), so its callers and tests stay as they were.

## Limits

- Reservations live in one host's memory. Two hosts that share a provider key and not a log count only their own calls:
  their limits must add up to the credit. Two hosts over one log count each other's calls, but only from their next sum on,
  so together they can pass the limit by what the others spend in one refresh interval.
- A call is expected to cost its use case's dearest average in the window. With no call in the window yet nothing is expected,
  so the first calls of a new window run side by side unheld; their cost counts once they end.
- A call that costs more than expected can pass the limit by the difference, once per call in flight.
- A cancelled call counts as free, though the provider may bill it: the runner logs none.
- Evals run inside the AI module without the guard; their cost counts at the next sum.
