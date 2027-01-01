# Subjects/

The subject layer (wod-ws `ideas/scfd-entity-model.md` build plan step C): every extracted post binds, with a role,
to the one real-world event or listing it is about. An event is one record across its editions, with a cadence and a
predicted next run; a listing is one record across authors and sites, each ad an offer. Dedup is the binding. This lane
never writes the post. It calls no model itself: a host may give it an `IEventMatchAdvisor`, which `SubjectMatchLookup`
asks under the spend guard and the source modes (`engineering/development/subjects.md` § Model assistance).

| Implements | Over |
|---|---|
| `ISubjectBroker` (resolve, backfill, show, search, merge, split, report, the worker's tick) | the PostExtraction lane's done answers (`scfd.post_extractions`) and answer types; the Tagging lane's done tags and content hash; the Posts lane's links and sources |
| `ISubjectsBroker` (`ModuleSubjectsBroker`, step D: search with years, a subject's timeline, its posts per year, the calendar, the change feed) | the tables below, the Posts lane's posts, links and sources; read only |

- Owns: `scfd.subjects`, `scfd.subject_occurrences`, `scfd.subject_relations`, `scfd.subject_keep_apart`,
  `scfd.subject_flags` and the `subject-resolve` kind of `scfd.post_work` (014); `scfd.subject_events` (015);
  `scfd.subject_names` (104).
- Entities (`Entities/`): `SubjectEntity` and `OccurrenceEntity` (rows of `scfd.subjects` and `scfd.subject_occurrences`)
  and `SubjectEventEntity` (a row of `scfd.subject_events`) hold data only. What resolution does to them is
  `SubjectEntityRules` (aliases, the seen window, an occurrence's last day, dates and history record), and which
  occurrences a resolution or merge added, changed or removed is `OccurrenceChanges`, held by the resolution's `EventRuns`
  and read by `SaveOccurrenceRangeAsync` and the change feed's `Diff`.
- Types of a resolution; only the first two touch the database:
  - `SubjectResolver` reads, matches, saves and binds, in the caller's transaction and under the subjects lock
  - `PostgresSubjectRepository` holds the layer's SQL, but for the name lookup, the advisor's evidence and the feed's append:
    the stored rows, `.Candidates` (what a post may be about), `.Posts` (what posts tell, and the queue) and `.Reads`
    (what both brokers show)
  - `SubjectMatching` picks among scored candidates; `ListingIdentity` scores an ad against a listing
  - `EventReplay` tells an event's posts in order, `EventRoles` applies one of them in its role, `EventSettlement` weighs
    all of them, and `EventRuns` finds and changes the runs for the three, as of one day
  - `EventSpans` reads and compares days; `EventAnswerMapper` and `ListingFactsMapper` shape an answer for its rows
- Change feed (`SubjectEventLog`): resolution, `merge` and `split` append one row per change in their transaction — a
  snapshot taken before the change is compared with the rows after it:
  - a new subject is `subject.created`; the subject's status, cadence or prices `subject.updated`; a price spread or an
    event's prices compare by value, since jsonb reorders keys
  - a new real occurrence is `occurrence.added`; a predicted one that turned real `occurrence.confirmed`; a real one
    whose dates, status or place moved `occurrence.updated`
  - a new predicted one is `occurrence.predicted`, naming the prediction it replaces; a prediction gone with no
    replacement, or a real one withdrawn, `occurrence.removed`
  - a merge appends `subject.merged` for the subject merged away, then the one that stays as compared; a split appends
    `subject.split` for each subject of the pair
  - payloads carry names, dates, statuses and places, never post text

  Reads
  (`PostgresSubjectRepository.ReadFeedAsync`) page it on `(tx, id)` below the snapshot horizon; a posts cursor (`SubjectCursors`) binds to its
  subject. An empty filtered page returns the last position below the horizon, read in the page's own statement.
  Subscription delivery never reads it.
  On a shared server, feed delivery waits for the oldest open write anywhere, so any database's long write delays it.
- Queue: `PostgresPostExtractionRepository.WriteAsync` queues `subject-resolve` for the answer's content in its own
  transaction when `Scfd:Subjects:Enabled` is set (`SubjectGate`), carrying a re-run's `run_id` so its status follows the
  resolution; a re-run re-arms the row even for unchanged content, and a row a worker holds keeps its lease while its
  `queued_at` moves on. A waiting row takes newer content and starts its attempts over. An answer whose content hash is no
  longer the post's queues nothing, so it cannot push out the current row. `subjects backfill` queues answered posts with
  neither a relation nor a flag, unless their done tags rule the answer out. The worker re-checks the post and its hash,
  resolves under the subjects lock (`AdvisoryLocks.LockSubjects`) and drops a row whose post moved on; it claims and
  settles rows through the shared queue (`PostgresPostWorkRepository`, `../Tagging/tagging.md` § Claim and settle), so a
  row re-queued or re-claimed meanwhile stays for the next claim; it works a claimed batch oldest queued first, then by
  post id; a finished or moot resolution deletes its row, a failure
  sets the retry time and error, and the lease is released. A post whose text went back to one with a done extraction
  queues its resolution from the post write (`ModulePostBroker.QueueFollowUpAsync`); a listing whose price moved after
  that answer queues the extraction again instead.
  - done tags rule use cases out (`PostExtractionConstants.RuledOutBy`): a post with a done answer of one, whatever its
    text was then, is queued (`ModulePostBroker.QueueLeaveAsync`), and its resolution drops the post's relation and open
    flag, settles the subject (`SubjectResolver.LeaveAsync`) and skips the stored answer, before any match advice is asked
  - the tags' write looks for the answer, not for the relation it made: a resolution an operator started beside it
    (`subjects resolve --post`) has no queue row and shows its relation only once it commits. The queued one waits for the
    subjects lock, so it comes after. A post that left before is resolved again when its tags are done again, to no effect
  - tags of the same text that stop ruling a use case out queue the post again when it has a done answer (`QueueReturnAsync`):
    the answer stands, so no extraction would bring the post back to its subject
  - an unmerge queues both posts; it and a leaving post also re-arm a waiting row of the same content (`force`). A row a
    worker holds is re-armed by every queue but `backfill`, since the worker may have read the post already
- Names (`SubjectNames`): `name_key` is the sorted Latin words of a name, so word order never matters:
  `Неделя моды в Ташкенте` and `Tashkent Fashion Week` share `fashion tashkent week`.
  - Cyrillic is transliterated to Uzbek Latin; apostrophes (`oʻ`, `gʻ`) drop, `kh` reads `x` and `zh` reads `j`, so
    `Тошкент` and `Toshkent` agree
  - years, numbers, ordinals (`9th`, `9-chi`, `9-я`, `IX`) and stopwords drop
  - a small glossary maps the event and place words the sources use to English: `moda haftaligi`, `неделя моды` and
    `fashion week` all read `fashion week`; city stems (`Ташкентская`, `Toshkentda`) read the city
  - names the glossary does not cover still match by trigram similarity in the store (§ Finding a subject by name)
  - `aliases` keep the sources' names; `alias_keys` their keys
  - places compare by `PlaceKey` stems: the key without place words and with vowel spellings folded (`o` reads `a`, `q`
    reads `k`), so `Yunusobod tumani` and `Юнусабадский район` compare by stem; two place keys name one place when equal,
    or when every word of the shorter one starts or is started by a word of the other, five letters or more; an empty
    key never matches
- Events (`SubjectResolver`, `EventRoles`): candidates are the twenty best stored events whose `name_key` or an alias
  key reaches `CandidateFloor` less 0.2 in pg_trgm similarity; a known different city or tier-1 domain rules one out, except the city
  of the post's own event that no other post tells about; the same city and an edition overlap add 0.1 each. An edition
  overlaps when a date of the post overlaps a run's (within `EventDateWindowDays` when either is an estimate), or, where
  one is an estimate, when the post's edition year names one run. `EventSpans.Read` makes one of the
  stated days of an answer that overlap; across posts `IsLengthening` and `Lengthened` give a run the days of the announcement that ends last.
  Roles: `announcement` creates or confirms occurrences (a predicted one turns real), `update` first turns a
  predicted one its dates name real (`ConfirmNamed`), then applies its updates (dates, a `cancelled` or `postponed`
  status, place, prices, registration) with history, `report` marks the occurrence held, `mention` and `unsure` only attach. Where the post's
  dates pick no run, a named edition year keeps the choice to runs of that year (`IsOfEdition`).
- What live posts state (`EventReplay`, `EventSettlement`): `ReadStatementsAsync` reads each live post's answer for the
  content its relation holds, and `Settle` checks every run after the post was applied. The rules are in
  `engineering/development/subjects.md` § How a post binds.
  - each `EventStatement` knows when it was told (`ToldAt`) and what its post told before (`Previous`: its latest answer
    about another text, kept only when that was told first); `IsNews` compares the two, so a changed statement overrules
    other posts and a repeated one does not
  - `BuildToldJoinSql` dates a text by the latest revision that brought it; for a post with several pages, or one ever
    merged, by the first, its own or a merged-in post's (`engineering/development/subjects.md` § How a post binds)
  - an answer no newer than the relation (`IsRepeat`) overrules nothing and stays with its run
  - a post told after every other is applied to the stored runs. Else (`IsOutOfOrder`: a later one was answered first,
    the same text got another answer, or an undone merge gave a post of the event back) `TellAgain` applies every live
    statement to no runs at all, in `Order`, each on its own day and over the prediction of that day, the resolving post
    after its text before (`Earlier`), and `Adopt` gives the stored runs what came out, predictions aside: ids stay, a
    run's `history` gains only what changes now, and a run that has passed changes only by a post told now (`ToldNow`)
    that states it, or when a postponement of the replay moved it off its days; one the replay does not make goes only
    when such a post states the days it is on, or when a postponement of the replay moved it onto another stored
    run. A date the run showed only for want of the late answer, and a move the replay does not make, are marked
    `isRetold` there, so no later post takes them for a move
  - `Find` is `Match`, plus the run a live update that moves dates (`IsMoving`) took off the stated days, so a repeat of the old
    date adds no run. It passes over a run on another date of the post for a guessed day apart from it, and an update
    finds a predicted run by its days alone
  - `CanChange` guards a run that passed; `MoveRuns` holds the one exception, a postponement with no run ahead
  - until a post given back by an undone merge (`WasAway`) is resolved, every resolution of a post of its event tells
    them all again, so the two posts of the merge come out the same in either order
  - `Settle` gives a run that has passed, which the resolving post states, the longer days of an announcement that
    still go on (`Lengthened`), and does the same for a run it gives back once the post that moved
    it is gone
  - `TrySettleDates` keeps, moves or withdraws a run ahead, never onto dates another run is on, and onto a stated date before an
    estimated one; `SettleStatus` and `SettlePlace` do the same per value, the
    place part by part
- Rebinding (`BindAsync`) drops the post's other relations of the same use case, and those of a use case that has no done
  answer for the current content, and returns their subjects; `LeaveAsync` settles each: an event's runs, a listing's
  `priceSpread`.
- Cadence (`SubjectCadence`): from two or more distinct stated starts, else `unknown`; one `predicted` occurrence while
  the cadence's confidence reaches `Cadence:PredictMinConfidence`: the last real start plus one period, or plus two once
  that date has passed, and none once both have passed. A real run replaces it. Resolution and merge recompute it, and
  the worker re-checks stored predictions, and events with a post merged or purged since they were saved last, once a UTC
  day (`SubjectBroker.RollPredictionsAsync`), each in its own transaction under the subjects lock. Whatever saves an
  event settles it first, so its `updated_at` says from when it holds; the pass saves it also when nothing changed.
  - the median gap picks the period: ~365 days annual, ~182 semiannual, ~91 quarterly, ~30 monthly, each within its
    configured tolerance; anything else is `irregular`
  - confidence is the mean fit of every gap to the period (1 on the period, 0 one day past the tolerance), scaled by the
    sample: one gap counts ⅔, two ⅘, more approach 1
  - the prediction is the last start plus the period in calendar units (a year, six months, three months, a month),
    keeping the last run's length
- Listings: the same post or the same `(content_source_id, external_key)` is an `update` on its listing; otherwise
  `ListingIdentity` scores item identity against the open listings of the same offer type and city (where
  both are known), the same author (a hash of the post's author url, handle or name on its source) adding 0.2.
  - the query leaves out what rooms, floor, floor count, year built or area rule out (`ListingIdentity.ItemAgreesSql`,
    the same rule as `Score`), so its limit, the 500 most recently seen, holds only listings the ad could be about;
    `ix_subjects_listing_item` finds them by rooms and floors
  - a known fact that differs rules the pair out: offer type, category path (neither a prefix of the other), city,
    district, rooms, area beyond the tolerance (5% by default), floor, floor count, building or year built
  - each fact both sides know and share adds its weight: area 0.3, district 0.2, rooms 0.2, price band 0.15, building
    0.15, floor 0.1, year built 0.1, city 0.05, category path 0.05, floor count 0.05
  - a price outside the band (20% by default) beyond every offer of the listing, in the same currency and period, takes
    0.2 off; with no shared currency and period the price adds nothing
  - `facts.priceSpread` counts whole-unit prices only. The same author's ad is an `update`, another author's an
    `announcement`; each relation keeps its own `offer` (author kind and key, price, link, source, external key, first
    seen), and `facts.priceSpread` spreads each author's latest offer by currency and period, latest by the relation's
    last update.
- Unsure (#9): a best candidate from `CandidateFloor` to under `MinMatchConfidence` (a lower one makes a new subject), or
  two within `AmbiguityMargin` with the post bound to neither, binds nothing and upserts a `scfd.subject_flags` row
  (`match`, `weak-match` or `ambiguous`, the candidate and its confidence); a name with no key flags `name` / `no-name`.
  A later binding of the post, or tags that rule the use case out, closes its flags.
- Corrections: `merge` folds one subject into another of the same type (relations, occurrences of the same edition,
  aliases, facts, keep-apart pairs) and marks it `merged_into`; `split` records a keep-apart pair, which a merge then
  refuses, and resolution never binds a post to a subject kept apart from the one it is already bound to. An occurrence
  of the same edition folds into the one that stays: its history joins, stated dates replace estimated ones, and a status
  beyond `scheduled` carries over.
- Facts keep no evidence quotes and no post text; the verbs print none.

## Searching by year

`YearSubjectsSql` selects the subjects `ReadYearsAsync` lists the year for, in three parts: those with an occurrence in the
year, those with a surviving post of such an occurrence, and those with a surviving post of the year that belongs to no
occurrence. A post is of its posted year, or of its first-seen year when it states none (`OwnYear`).

- `ix_posts_year` (107) holds that year for every post, so no search opens a post's document for it. The planner takes the
  index only for the same expression: a change of `OwnYear` needs a new index with it. It is not partial: the lookup of
  similar texts, which also asks for surviving posts, then began with a scan of all of them.
- Measured on 18,685 posts and 15,317 subjects: a search by year took 700 ms before and 32 ms with it. The index holds
  144 kB and builds in 0.4 s; 2,000 posts written with and without it took the same time.

## Listing by page

A list without a text goes by `last_seen_at`, newest first, then by id. `SubjectListCursor` holds both of the last subject
read, and the next page starts after it.

- `ix_subjects_last_seen` holds that order for the open subjects, so a page reads its own rows however deep it starts.
  `ix_subjects_open` still serves a rare type.
- Measured on 100,000 subjects: a page of 100 after the first 50,000 took 23 ms and 3,076 pages of the table before the
  index, 0.1 ms and 15 pages with it. The index holds 4 MB and builds in 43 ms.
- A year or a rare domain is filtered as before, 10 to 240 ms by how much of the store it holds: neither has an order of
  its own.

## Gone from its source

`goneAtUtc` comes with the post count (`PostgresSubjectRepository.ReadCountsAsync`), from the same rows of
`scfd.posts`: the latest `state_since` when every surviving post is `gone`. It is not stored, so a page asks only its
own subjects.

- Measured on 100,000 subjects and 175,000 posts: the counts of a page of 100 subjects (179 posts) read 3,174 blocks
  with it and without it, in the same 5 ms.
- The list itself takes no filter by it: that needs a stored state, which waits for the split of the subjects table.

## Finding a subject by name

The resolver's candidates, the event match lookup and both subject searches compare a name with the names of every
subject. `PostgresSubjectNameRepository` holds the two statements they share; both read `scfd.subject_names`.

- One row per name: `is_key` rows hold `name_key` and each of `alias_keys`, the others the name and each alias in lower
  case, which only a search compares. An empty key has no row and never matches.
- The store writes the rows: the trigger `trg_subjects_write_names` adds and removes a subject's rows as its names change,
  and the foreign key deletes them with it. No writer of `scfd.subjects` touches them.
- `SetFloorAsync` sets pg_trgm's thresholds to the caller's own floor for its transaction, so `%` and `%>` keep the rows
  the floor would keep and the index serves them: 0.35 for a search, 0.45 for the match lookup, and `CandidateFloor` less
  0.2, what a city and an edition can add, for the resolver. At a floor of zero every open event is a candidate, and the
  resolver still takes the twenty best.
- The sought names reach both statements through `unnest`, so PostgreSQL plans without seeing them and takes the
  index. It prices comparing two texts like comparing two numbers, so for a common word it would read every name.
- A search scores each distinct key once and gives the score to every subject that holds it, since listings share names:
  15,317 subjects of the Haven store hold 6,067 keys. `%>` stands before `%` because the index hands over candidates
  that are checked again, and for a word inside longer names only `%>` holds. A search still costs one check per
  name that holds the word, so it grows with the word, not with the page: 240 ms when nearly all 15,317 hold it.
- The `ISubjectsBroker` search without a filter first asks for names at `CloseFloor` (0.6). When they fill the page it is
  the best page, as every other subject scores less; else the search runs again at its own floor. The first try is cheap
  unless it finds many, and then it fills the page. A filter can leave a page short however many it finds, so a filtered
  search runs once.
- The match lookup also takes the events with a run on the post's dates and those with its registration link. Both
  read a table without an index, which costs a fraction of the name lookup. A candidate shows its run nearest those
  dates, else nearest the day `IUtcClock` tells.
- Equal scores go by the newest `last_seen_at`, then by id; the `ISubjectBroker` search orders them by name.
- Why a table: an index cannot hold the elements of an array, and one over the keys joined into one text would answer by
  `word_similarity`, which finds the best stretch of a text step by step and can score a repeated word below the
  `similarity` of the one key: `kano mi noraka` scores 0.421 in `ka kalino kano lino mi ali expo ka lino mira nor ali expo
  kalino` and 0.429 against the key `ka kalino kano lino mi`. A match at the floor would be lost.
