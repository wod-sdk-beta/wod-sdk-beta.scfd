# Pipelines/

The `pipelines` host verb (`PipelinesVerb`): a platform job sets a host's reading pace, queues, lists and cancels runs, pauses
and resumes a pipeline, sets a schedule's cadence or switch, sets the auto-off count, reads a pipeline's state and the host
lanes' pauses and lifts a host's pause, from the deployed host with no operator token (`dotnet Scfd.Api.dll pipelines …`).

- the verb forms of `PUT api/content-sources/{id}/reading`, `POST api/runs`, `POST api/runs/{id}/cancel`,
  `POST api/pipelines/{id}/pause`, `PUT api/pipelines/{id}`, `PUT api/pipelines/{id}/stages`, `GET api/pipelines/{id}`
  and `GET api/hosts`
- `PostgresPipelineReportRepository` holds the read SQL of `active`, `hosts` and `show`'s last 24 hours (`scfd.runs`,
  `scfd.work_item`, `scfd.host_state`), each read in one read-only snapshot; `Models/` holds the rows it returns

## Rules

- the sources are one shared pool: no verb takes a tenant; a `key` that matches several sources is refused
- exit codes: `0` done, `1` refused, not found or a store error (the host's `ServiceVerbGuard`), `2` usage
- stderr carries the report; the last stdout line is one JSON object
- the verb needs the internal source host: with `Scfd:Sources:Audience` `public` it exits `1`
- a duration is spelled `15m`, `1h`, `2h30m` (`d` and `s` too) or as a `TimeSpan` such as `01:00:00`; `age` is whole seconds
  (`0s`, `45s`, `3h12m`)
- a host's stored pause reason is printed as its fetch outcome's camelCase wire value (`rateLimited`), read from the
  snake_case text or the member name an older writer left; text that names no outcome stays as stored

## run

- `pipelines run --pipeline <id> [--kind capture|check|refresh|post_preview_capture|post_follow_up_capture]` queues one run
  (`capture` by default)
- refused while the pipeline has a queued or running run of that kind
- a run stored as failed as it is created (no published catalog, no adapter) exits `1` with the run's message
- runs the startup content package sync first, because a fresh process has no eligible sources: a failed sync exits 1 with one
  stderr line and queues nothing, and a source the sync did not accept is refused as a `Conflict`; no other command syncs
- last line: `{"pipelineId","runId","type","status","isWorkerEnabled"}`
- `post_preview_capture` and `post_follow_up_capture` are the pair that walks a whole catalog, where a `capture` run
  restarts at page 1; `sweep` is a usage error
- on a target whose `Scfd:Worker:Enabled` is false (`PipelinesVerb.IsWorkerEnabled`, on by default) the run is queued,
  stderr says it waits for a worker (`WorkerOffWarning`) and `isWorkerEnabled` is false

## cancel

- `pipelines cancel --run <id>` cancels a queued, running or paused run and fences its outstanding work
- a finished or unknown run is refused, as is one that finishes before the cancel lands
- last line: `{"runId","pipelineId","type","status","previousStatus"}`

## pause, resume

- `pipelines pause|resume --pipeline <id>` pauses a pipeline as the operator, or resumes one the operator paused
- a pipeline paused for another reason, or a resume of a pipeline whose source is off, is refused
- last line: `{"pipelineId","status","pauseReasonType"}`

## active

- `pipelines active` writes nothing; it lists every queued, running and paused run, oldest first, in one read-only query
- last line: `{"runs":[{"runId","pipelineId","type","status","triggerType","queuedAtUtc","startedAtUtc","age"}]}`; `age` is
  the time since the run was queued

## hosts

- `pipelines hosts` writes nothing; it lists each host lane the work items use, with the lane's pause and its host's pause
  and Retry-After (read from `host_state` in one read-only snapshot)
- last line:
  `{"hosts":[{"host","lane","isPaused","pausedUntilUtc","consecutiveFailures","lastChallengeType","hostPausedUntilUtc","retryAfterUntilUtc","pauseReasonType","queued","running"}]}`
- `isPaused` is true while the lane's pause is in the future, or the host's pause or Retry-After is and the lane holds work of a
  run kind the host's two hold
- the engine's claim skips the host's two for Post Content Processing runs only, judged by the run's kind, not the lane's
  name: a lane whose work is all Post Content Processing prints the host fields but is not counted paused by them, while a
  capture item in a policy lane named `process` is
- a lane the read found no item for is held, as the claim holds any kind but Post Content Processing
- `pausedUntilUtc` is the lane's own pause; `GET api/hosts` and `marketplace status` show the one in force, the host's too
- `PostgresHostRepository.ReadHeldLanesAsync`, shared with the host list, tells per lane whether any claimable item belongs
  to a run whose kind the host's pause holds (every kind but Post Content Processing, the claim's own test of `runs.kind`);
  only claimable items count, by the claim's own state test (queued, or running past its lease), so finished items hold no
  lane
- stderr names each pause and why; a host whose lanes are all exempt prints no host pause or Retry-After, and a host with some
  exempt lanes names the lanes it holds (`every lane but …`)

## unpause-host

- `pipelines unpause-host <host> [--lane <lane>]` lifts a host's pause as the operator, under the scheduler lock
  (`ScfdEngine.UnpauseHostAsync`)
- it clears the lanes' pause and failures in a row (every lane, or the one `--lane` names) and the host's pause, Retry-After
  and reason (`pauseReasonType` in the camelCase wire value, as in `hosts`)
- last line:
  `{"host","lane","wasPaused","before":{"lanes":[{"lane","pausedUntilUtc","consecutiveFailures","lastChallengeType"}],"hostPausedUntilUtc","retryAfterUntilUtc","pauseReasonType"},"cleared"}`
- `cleared` names each value the write changed; the last challenge type is kept
- a host with no pause in force says so and exits `0`; a host the engine has planned no work for, or a lane it lacks, is refused

## pace

- `pipelines pace --source <id|key> --ms <1000-60000>` sets the least gap between two requests to the source's host, which
  every source on that host shares
- a source is named as `sources processing` names it
- last line: `{"contentSourceId","host","minDelayMs"}`

## schedule

- `pipelines schedule --pipeline <id> --kind capture|check|refresh|post_preview_capture|post_follow_up_capture
  (--every <duration> | --cron '<expr>' [--tz <zone>]) [--off|--on] [--walk full|new|resume] [--batch <1-500>]
  [--gap-ms <0-60000|host>] [--parallel <1-16>]` sets the schedule of that kind
- `--every` makes it an interval schedule (`15m`, `1h`, `2h30m` or `01:00:00`), at least five minutes, and for
  `post_follow_up_capture` at least 15 seconds (`15s`)
- `--cron` makes it a cron schedule (five or six fields, read by Cronos) in `--tz`, an IANA zone this host knows, else in the
  row's stored zone (`Asia/Tashkent` for a new row); a cron or interval row is enabled unless `--off` is given
- `--off` or `--on` alone turns the stored row off or on and keeps its mode, cron, zone, interval and window; a kind with no
  row then is refused
- with neither `--every` nor `--cron` the row keeps its mode, cron, zone, interval and window; every other schedule, the name,
  the scope and the limits stay as stored; a pipeline with no schedule of that kind gets one
- one cadence at most: `--every` and `--cron` exclude each other, `--tz` needs `--cron`, `--off` and `--on` exclude each other
- last line: `{"pipelineId","schedules":[{"type","modeType","every","cron","timeZone","isEnabled","nextDueAtUtc","stage"}]}`
- turning on a row that was off (or manual, or stage-disabled) clears a pipeline's automatic turn-off and starts its
  failed-run count again; the report line says so
- the report line spells the row's cadence (`runs every 1h`, `runs on cron '0 1 * * *' in Asia/Tashkent`, `runs only when
  queued`) and, for a stage row, its tuning (Post Preview Capture: walk and gap; Post FollowUp Capture: batch, gap, parallel)
- a capture, check or refresh row is saved through `IPipelineScheduleService.ChangeAsync`, which writes that row alone under the
  scheduler lock, over the row as it is stored then
- a row left off is recorded as turned off by an operator (`turned_off_at`), also one that was off already or is added off

### Stage rows

- a `post_preview_capture` or `post_follow_up_capture` row is a stage row: it is saved through `PipelineStages.SaveAsync`, as
  `PUT api/pipelines/{id}/stages` saves it, with the stage's stored settings (or the defaults a run would use) and no other
  row touched
- enabling one while the pipeline has an enabled capture schedule is refused and names the
  `pipelines schedule --kind capture --off` that comes first
- a stage with no stored row gets the batch a run of it would use: the pipeline's page limit (10 by default) for Post Preview
  Capture, its item limit (50 by default) for Post FollowUp Capture, at most the Post FollowUp Capture batch's own limit
  (`PipelineConstants.MaxPostFollowUpCaptureBatch`)
- the stage flags tune a stage row, and an omitted flag keeps the stored value:
  - `--walk` (Post Preview Capture only) reads the whole catalog on every run (`full`), reads from the first page until a page
    saves nothing new (`new`) or resumes at the cursor (`resume`, the default)
  - `--batch` (Post FollowUp Capture only) is the items a run takes; `--parallel` (Post FollowUp Capture only) is how many it
    fetches at once
  - `--gap-ms` (Post Preview Capture and Post FollowUp Capture) is the gap between the starts of the stage's own requests to its
    host, which replaces the host's pace for them; `host` clears it
- a flag on another kind, a repeated flag or a non-number is a usage error; a value out of range is refused with nothing saved
- each stage row (Post Preview Capture, Post FollowUp Capture, Post Content Processing) prints a `stage` object
  `{"batch","walkType","gapMs","parallel","isDisabled"}` with `"resume"`, `"host"` and `1` for the unset values, in this form
  and in `show`
- the verb runs as the host's operator, which may set the gap and the parallel fetches

## auto-off

- `pipelines auto-off --pipeline <id> --after <0-1000|default>` sets how many capture, check, refresh, Post Preview Capture or
  Post FollowUp Capture runs in a row may fail before the pipeline's schedules of those kinds turn themselves off
- a pipeline's own value wins over `Scfd:Worker:AutoOffAfter` (10 by default); `0` never turns it off; `default` returns to the
  host's
- it writes only that value: it never turns a row on or off and never starts the count again
- last line: `{"pipelineId","autoOff":{"after","isFromDefault","failures","off"}}`

## show

- `pipelines show --pipeline <id> [--runs <n>]` writes nothing; the last line carries the pipeline's name, state, limits and
  schedules (the Post Preview Capture and Post FollowUp Capture stage rows among them), its `autoOff`
  (`{"after","isFromDefault","failures","off":null|{"atUtc","runId","failures","reasonType"}}`) and its newest `n` runs
  (5 by default, 0-20), with counters only: no post text and no URL
- each run row carries `bytes`, the metered wire bytes (gzip/br as received) of a run since v0.2.67, the decoded bytes of an
  earlier one
- `last24h` is `{"since","runs","requests","bytes","byType":[{"type","runs","requests","bytes"}]}` over the pipeline's runs
  that started (or, never started, were queued) since the UTC cutoff `since`, read in one read-only query
