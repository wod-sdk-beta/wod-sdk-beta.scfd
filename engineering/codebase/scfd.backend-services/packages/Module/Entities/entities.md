# Entities/

The entity layer (wow-two-ws `ideas/scfd-entity-model.md` build plan step C): every extracted post binds, with a role,
to the one real-world event or listing it is about. An event is one record across its editions, with a cadence and a
predicted next run; a listing is one record across authors and sites, each ad an offer. Dedup is the binding. This lane
never writes the post and never calls a model.

| Implements | Over |
|---|---|
| `IEntityBroker` (resolve, backfill, show, search, merge, split, report, the worker's tick) | the PostExtraction lane's done answers (`scfd.post_extractions`) and answer types; the Tagging lane's done tags and content hash; the Posts lane's links and sources |
| `IEntitiesBroker` (`ModuleEntitiesBroker`, step D: search with years, an entity's timeline, its posts per year, the calendar, the change feed) | the tables below, the Posts lane's posts, links and sources; read only |

- Owns: `scfd.entities`, `scfd.entity_occurrences`, `scfd.entity_relations`, `scfd.entity_keep_apart`,
  `scfd.entity_flags` and the `entity-resolve` kind of `scfd.post_work` (014); `scfd.entity_events` (015).
- Change feed (`EntityEventLog`): resolution, `merge` and `split` append one row per change in their transaction — a
  snapshot taken before the change is compared with the rows after it (`entity.created`, `occurrence.added`,
  `.confirmed`, `.changed`, `.predicted`, `.removed`, `entity.changed`; `entity.merged`, `entity.split`). Reads
  (`EntityReadStore`) page it on `(tx, id)` below the snapshot horizon; cursors (`EntityCursors`) bind to their container
  or entity. Subscription delivery never reads it.
- Queue: `PostExtractionStore.WriteAsync` queues `entity-resolve` for the answer's content in its own transaction when
  `Scfd:Entities:Enabled` is set (`EntityGate`), carrying a re-run's `run_id` so its status follows the resolution; a
  re-run re-arms the row even for unchanged content, and a row a worker holds keeps its lease while its `queued_at`
  moves on. `entities backfill` queues answered posts with neither a relation nor a flag. The worker re-checks the post
  and its hash, resolves under the container's advisory lock (`entities:{container}`) and drops a row whose post moved
  on; it settles a row only while its own lease and the claimed `queued_at` still hold it, so a row re-queued or
  re-claimed meanwhile stays for the next claim.
- Names (`EntityNames`): `name_key` is the sorted Latin words of a name, Cyrillic transliterated to Uzbek Latin,
  apostrophes dropped, years, numbers, ordinals and stopwords removed, and a small glossary of event and place words
  mapped to English. `aliases` keep the sources' names; `alias_keys` their keys. Places compare by `PlaceKey` stems.
- Events (`EntityResolver`): candidates are the container's events whose `name_key` or an alias key reaches the floor in
  pg_trgm similarity; a known different city or tier-1 domain rules one out; the same city and an edition overlap
  (dates within `EventDateWindowDays`, or the edition label's year) add 0.1 each. Roles: `announcement` creates or
  confirms occurrences (a predicted one turns real), `update` applies `changes` (dates, a `cancelled` or `postponed`
  status, place, prices, registration) with history, `report` marks the occurrence held, `mention` and `unsure` only
  attach. An estimated date never overrides a stated one.
- Cadence (`EntityCadence`): from two or more stated starts; one `predicted` occurrence while the cadence's confidence
  reaches `Cadence:PredictMinConfidence`: the last real start plus one period, or plus two once that date has passed,
  and none once both have passed. A real run replaces it. Resolution and merge recompute it, and the worker re-checks
  stored predictions once a UTC day (`EntityBroker.RollPredictionsAsync`), appending `occurrence.predicted` or
  `occurrence.removed`.
- Listings: the same post or the same `(source_id, external_key)` is an `update` on its listing; otherwise
  `ListingIdentity` scores item identity, the same author (a hash of the post's author url, handle or name on its
  source) adding 0.2. The same author's ad is an `update`, another author's an `announcement`; each relation keeps its
  own `offer` (author kind and key, price, link, source, external key, first seen), and `facts.priceSpread` keeps each
  author's latest price per currency and period, latest by the relation's last update.
- Unsure (#9): a best candidate under `MinMatchConfidence`, or two within `AmbiguityMargin`, binds nothing and upserts a
  `scfd.entity_flags` row (`match`, `weak-match` or `ambiguous`, the candidate and its confidence); a name with no
  key flags `name` / `no-name`. A later binding of the post closes its flags.
- Corrections: `merge` folds one entity into another of the same type (relations, occurrences of the same edition,
  aliases, facts, keep-apart pairs) and marks it `merged_into`; `split` records a keep-apart pair, which a merge then
  refuses, and resolution never binds a post to an entity kept apart from the one it is already bound to.
- Facts keep no evidence quotes and no post text; the verbs print none.
