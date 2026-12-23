# Budget/

The AI spend guard: one reading of what the host's model calls cost in the current window, so the passes slow down and then
stop before a provider credit runs out (`engineering/development/ai-operations.md` § Spend guard).

| Implements | Over |
|---|---|
| `IProcessingBudget` (`ReadAsync` → `BudgetReading`) · `ProcessingBudgetOptions` (`Scfd:Processing:Budget`) | the shared AI contract's inference log (`IInferencesBroker.TotalsAsync`); no table of its own |

- Owns no table and no migration: the spend is the sum of `CostMicroUsd` over every use case and data scope the AI module's log
  holds for the window, evals included.
- Window (`BudgetCalculator.Window`): the month that started on the latest `CycleStartDay` (1 to 28) at 00:00 UTC, or
  `[SinceUtc, now)` when `SinceUtc` is set, which never resets. The log is read up to `now + 1 s`.
- State (`BudgetCalculator.Classify`): `off` without a `LimitUsd` (or with no AI runner or log composed), `hard` at spent ≥
  limit, `soft` at spent ≥ `limit × SoftShare`, else `open`. The projection is spent ÷ elapsed × the window's length,
  monthly windows only.
  A reading's amounts are micro-USD with the same figures in USD (four places) beside them; `HasReadFailed` marks a
  guard that failed closed with no earlier reading, so the spend is unknown, not zero.
- A model with no price in effect is priced at zero by the runner, so it never moves the spend: `BudgetCalculator.Unpriced`
  counts its attempts into `BudgetReading.UnpricedCalls` (null without a readable price list), and `ProcessingBudget` warns
  once per model and process. The state is not changed by it. A price that starts inside the window leaves the calls made
  before it in the count until the window ends, as they stay in the spend at cost 0; a price dated before those calls hides them.
- `ProcessingBudget` is a singleton: it reads the scoped log in a scope of its own, keeps a reading for `RefreshInterval`
  (one refresh at a time; callers that arrive meanwhile wait for it and take its reading), keeps the last good reading when a read fails, and with none fails closed at `hard`
  (`HasReadFailed`) when a limit is set. It never throws into a worker and logs each change of state once. A failed
  read is one warning at the start of a streak, with a limit or without one, then one line when a read succeeds again (`FailureStreak`).
- Who gates on it: `PostTagsBroker` and `PostExtractionBroker` (`ProcessDueAsync` claims nothing at `hard`; a call takes
  `BudgetReading.Routes` — the last route only at `soft`; an operator `RunAsync` is refused with `Conflict` at `hard`),
  `RentalTermsV2Processor` in `sources/Module` (no model call at `hard`), `SubjectMatchLookup` (no advice at `hard`) and
  `PostReprocessingBroker` (a dry run carries the reading). The host reads it through `processing budget` and
  `GET api/processing/budget`.
- `AddScfdProcessingBudget()` is called by the tags, extraction, re-run and subject registrations; the host binds the
  section once and validation registers on the first call: `SoftShare` above zero and up to one, `CycleStartDay` 1 to 28.
  The guard is off without a limit, an AI runner or an inference log; `RefreshInterval` keeps the workers' polling from
  summing the log per claim.
- `BudgetReading.Routes` returns every route in order until the soft threshold, then only the last, the cheapest by the
  host's own ordering; it returns the given routes themselves with one route or when not soft.
- A gated pass stores, or a stage reports, the camelCase reason `ProcessingBudgetConstants.ExhaustedReason`
  (`budgetExhausted`) in place of a model call at `hard`; it is the text of the AI failure reason `BudgetExhausted`.
- One host has one inference log: hosts that share a provider key each count only their own, so their limits must add up
  to the credit.
