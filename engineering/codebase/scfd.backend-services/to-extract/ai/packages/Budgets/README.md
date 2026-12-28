# AI spend guard

`WoD.Sdk.Beta.Be.Ai.Budgets.ToExtract` keeps a host's AI cost under a limit. It sums the inference log through
`IInferencesBroker` and owns no table and no migration.

```csharp
services.AddProcessingBudget("Ai:Budget").BindConfiguration("Ai:Budget").ValidateOnStart();
```

`AddProcessingBudget` may run many times; the rules are added once. The section name only words the validation messages.

- **Window** (`BudgetCalculator.Window`): the month that started on the latest `CycleStartDay` (1 to 28) at 00:00 UTC, or
  `[SinceUtc, now)` when `SinceUtc` is set, which never resets. The log is read up to `now + 1 s`.
- **State** (`Classify`): `off` without a `LimitUsd` (or with no AI runner or log composed), `hard` at spent ≥ limit, `soft` at
  spent ≥ `limit × SoftShare`, else `open`. The projection is spent ÷ elapsed × the window's length, monthly windows only.
- **Spent** is the cost of every use case and data scope in the log for the window, evals included, plus the calls settled
  since the log was last summed. `Rows` holds the log's sums only.
- **Reservations**: a call starts while the spend and the expected cost of the calls in flight are under the limit. The expected
  cost is the use case's dearest average per attempt in the window, else the dearest of any use case, else zero. Each sum of
  the log takes over the calls settled before it began, so none is counted twice for longer than one interval.
- **Refresh**: a reading is kept for `RefreshInterval`, one refresh at a time; callers that arrive meanwhile take its reading.
- **A failed read** keeps the last good reading and goes on counting settled calls. With none it fails closed at `hard`
  (`HasReadFailed`) when a limit is set: the spend is unknown, not zero. It never throws into a worker.
- **A model with no price in effect** is priced at zero by the runner, so it never moves the spend: `Unpriced` counts its
  attempts into `UnpricedCalls` (null without a readable price list), with one warning per model and process. A price that
  starts inside the window leaves the calls made before it in the count until the window ends; a price dated before them hides them.
- **Log**: each change of state once, at the next sum. A failed read is one warning at the start of a streak, then one line when
  a read succeeds again (`FailureStreak`).
- Reservations hold for one host. Hosts that share a provider key need limits that add up to the credit; hosts over one log
  see each other's calls from their next sum on.
