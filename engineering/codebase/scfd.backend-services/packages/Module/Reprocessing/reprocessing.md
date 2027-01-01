# Reprocessing/

Operator controls over the AI passes (`post-tags`, `extract-event`, `extract-listing`): re-runs, their progress and eval
sets from stored posts, so a prompt can change and its answers be re-run and re-evaluated safely
(`engineering/development/ai-operations.md`).

| Implements | Over |
|---|---|
| `IPostReprocessingBroker` (re-run, run status, parked counts, eval set) | the Tagging and PostExtraction lanes' queue, gates, options and SQL (`PostgresPostTagsRepository.ModeSql`, `AutoSql`); the shared AI contract's inference log (`IInferencesBroker`) and eval bench (`IEvalsBroker`) |

- Owns: `scfd.processing_runs`, and the `run_id` and `is_explicit` columns of `scfd.post_work` (017).
- Re-run: one transaction records the run and its counts. It finds each use case's posts (`PostgresReprocessingRepository.ReadScopedPostsAsync`),
  then takes the posts lock and queues them (`QueueAsync`), tags first; a post whose text changed in between is tagged by
  its new one, and its extraction, which waits for those tags, counts as in flight. The scope is the current posts with a
  title or text, the since and prompt-version filters, and for extraction the use case's subject type (and, outside named
  posts, the demand's pairs), minus the posts the same run queued for tags. A post runs when its strictest mode is `auto`, or not `off` for named posts and listed sources (an
  explicit choice; only a run over every source leaves `manual` out); a row a worker holds stays. A queued row replaces a waiting one, takes the run and starts its attempts over.
- Dry run: the same transaction rolled back, so its counts are exact. The estimate prices each use case from the
  newest production inferences of 30 days on its first configured route, summed per subject and averaged.
- Status: the counts the run queued with (`scfd.processing_runs.counts`) and the run's rows still in the queue per
  kind — waiting, held, retrying with their last errors, and parked. A parked row was given up after repeated failures:
  `parked` counts them, `parkedPosts` names 50 at most per kind with the failure count and last reason code, and a new
  run that selects the post queues it again with its attempts started over. Downstream rows (extraction after tags,
  subject resolution after extraction) carry the run too; the run is done when none remains.
- Parked outside a run: `GetStatusAsync` counts the parked rows of each use case, a re-run's or not, at the `infinity`
  end of `ix_post_work_due`; a row parked before any re-run shows only there. A row whose post was merged, purged or
  edited since is left out: no worker claims a parked row to remove it, and no re-run could try it again.
- Eval set: creates the set when missing (an existing one of another use case is refused), draws a seeded sample
  (`md5(seed || post id)`) of current posts whose sources are not `off` (for extraction, tagged with the use case's
  subject type; for `current`, with a done answer), and adds one item per post not yet in the set, subject
  `scfd:post:{id}@{revision}`, tagged `unreviewed`. The AI module resolves each input through the Tagging lane's
  subject source.
- Writes no post and no answer itself: the passes' workers do, as for any queued row.
