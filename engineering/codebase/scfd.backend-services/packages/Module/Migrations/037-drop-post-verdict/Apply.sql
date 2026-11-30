-- 037-drop-post-verdict: the relevance verdict leaves the stored posts (decided 2026-11-30). A post's base envelope carried
-- `classification` { classifier, verdict, confidence, reason, kind }; relevance is each subscriber's call from the tags and
-- its filters, so SCFD neither stores nor delivers one (docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - the key lives in scfd.posts.base (the current post) and in each delivered revision snapshot,
--     scfd.subscription_event.payload->'base'; a reader that set it left it in scfd.link_readings.fields, and its link
--     in scfd.posts.field_prov, the payload's top-level fieldSources and the envelope's own fieldSources
--     (base.fieldSources, link_readings.tier_map); scfd.post_revisions.changed names it in a revision that moved it
--   - the verdict's kind moves to the base's own eventKind when it is an extract-event format, which is what the code
--     writes there now; a kind copied from the entity type (event, listing, none) is dropped, as no code writes one
--     any more, and an eventKind already present wins. So the next resolve of a post finds its base unchanged, and a
--     replayed wow2.event.v1 page keeps the same top-level kind for every formatted event
--   - only rows that still hold the key change, so a rerun finds nothing left to do

UPDATE scfd.posts
SET base = (CASE
        WHEN NOT base ? 'eventKind'
            AND base->'classification'->>'kind' NOT IN ('', 'event', 'listing', 'none', 'unsure')
        THEN jsonb_set(base - 'classification', '{eventKind}', base->'classification'->'kind')
        ELSE base - 'classification' END) #- '{fieldSources,classification}'
WHERE base ? 'classification' OR base->'fieldSources' ? 'classification';

UPDATE scfd.posts
SET field_prov = field_prov - 'classification'
WHERE field_prov ? 'classification';

UPDATE scfd.link_readings
SET fields = (fields - 'classification') #- '{fieldSources,classification}',
    tier_map = tier_map - 'classification'
WHERE fields ? 'classification' OR fields->'fieldSources' ? 'classification' OR tier_map ? 'classification';

UPDATE scfd.subscription_event
SET payload = (CASE
        WHEN NOT payload->'base' ? 'eventKind'
            AND payload->'base'->'classification'->>'kind' NOT IN ('', 'event', 'listing', 'none', 'unsure')
        THEN jsonb_set(payload #- '{base,classification}', '{base,eventKind}', payload->'base'->'classification'->'kind')
        ELSE payload #- '{base,classification}' END) #- '{base,fieldSources,classification}' #- '{fieldSources,classification}'
WHERE payload->'base' ? 'classification' OR payload->'base'->'fieldSources' ? 'classification'
    OR payload->'fieldSources' ? 'classification';

UPDATE scfd.post_revisions
SET changed = array_remove(changed, 'classification')
WHERE 'classification' = ANY (changed);
