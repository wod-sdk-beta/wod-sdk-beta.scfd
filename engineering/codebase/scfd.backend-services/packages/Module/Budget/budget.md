# Budget/

SCFD's use of the AI spend guard (`engineering/development/ai-operations.md` § Spend guard): the passes slow down and then stop
before a provider credit runs out. The guard itself is generic and staged in
[`to-extract/ai`](../../../to-extract/ai/packages/Budgets/README.md): the window, the states, the sum of the inference log,
the reservations and what a failed read does.

| Here | Holds |
|---|---|
| `ProcessingBudgetConstants` | the section `Scfd:Processing:Budget` and the stored reason `budgetExhausted` |
| `BudgetReadingExtensions` | the refusal sentence an operator reads at `hard` |
| `ScfdProcessingBudgetServiceCollectionExtensions` | `AddScfdProcessingBudget()`, the guard over that section |

- Who gates on it: `PostTagsBroker` and `PostExtractionBroker` (`ProcessDueAsync` claims nothing at `hard`; a call takes
  `BudgetReading.Routes` — the last route only at `soft`; an operator `RunAsync` is refused with `Conflict` at `hard`),
  `RentalTermsV2Processor` in `sources/Module` (no model call at `hard`), `PostSearchAi` (no ranking or answer at `hard`),
  `SubjectMatchLookup` (no advice at `hard`) and `PostReprocessingBroker` (a dry run carries the reading). The host reads it
  through `processing budget` and `GET api/processing/budget`.
- Who reserves: tags, extraction, `rental-terms@2` and search hold a call's expected cost before they ask, and settle what it
  cost. A `rental-terms@2` reading that waits a third of its step for room goes back to the queue unasked
  (`Engine/engine.md` § Claims and completion).
  The match advisor only reads the state: its broker does not learn a call's cost, which counts at the next sum.
- `AddScfdProcessingBudget()` is called by the tags, extraction, re-run, search and subject registrations; the host binds the
  section once and validation registers on the first call.
- A gated pass stores, or a stage reports, the camelCase reason `ProcessingBudgetConstants.ExhaustedReason`
  (`budgetExhausted`) in place of a model call at `hard`; it is the text of the AI failure reason `BudgetExhausted`.
