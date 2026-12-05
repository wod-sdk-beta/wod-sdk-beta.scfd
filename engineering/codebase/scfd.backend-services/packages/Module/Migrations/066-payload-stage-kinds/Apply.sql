-- lint-allow: expand-only a value move: the delivered events' old stage kinds take their names, and no reader accepts the old ones
-- 066-payload-stage-kinds: a delivered event keeps its links as written, so one written before 035 names a link's
-- lastCheckRunKind discover, harvest or process, which no consumer reads into WorkKind (decided 2026-12-06). Each takes
-- 035's new name in the snake_case form the payload writes: post_preview_capture, post_follow_up_capture and
-- post_content_processing (docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - only links[].lastCheckRunKind changes; the rest of the payload and the order of its links stay
--   - scfd.stage_kind_rewrites first records each value to change: the event, the value's path inside the payload and
--     the old value, which is all the rollback restores
--   - only events holding an old value are recorded and rewritten, so a rerun finds nothing left to do and keeps the
--     records

CREATE TABLE IF NOT EXISTS scfd.stage_kind_rewrites (
    event_id  uuid        NOT NULL,
    path      text[]      NOT NULL,
    old_value varchar(32) NOT NULL,
    CONSTRAINT pk_stage_kind_rewrites PRIMARY KEY (event_id, path)
);

INSERT INTO scfd.stage_kind_rewrites (event_id, path, old_value)
SELECT delivered.event_id, ARRAY['links', (entry.position - 1)::text, 'lastCheckRunKind'], entry.link ->> 'lastCheckRunKind'
FROM scfd.subscription_event delivered
CROSS JOIN LATERAL jsonb_array_elements(
        CASE WHEN jsonb_typeof(delivered.payload -> 'links') = 'array' THEN delivered.payload -> 'links' END)
    WITH ORDINALITY AS entry(link, position)
WHERE entry.link ->> 'lastCheckRunKind' IN ('discover', 'harvest', 'process')
ON CONFLICT (event_id, path) DO NOTHING;

-- only a recorded event is rewritten
UPDATE scfd.subscription_event
SET payload = jsonb_set(payload, '{links}', (
    SELECT jsonb_agg(CASE link ->> 'lastCheckRunKind'
            WHEN 'discover' THEN jsonb_set(link, '{lastCheckRunKind}', '"post_preview_capture"')
            WHEN 'harvest' THEN jsonb_set(link, '{lastCheckRunKind}', '"post_follow_up_capture"')
            WHEN 'process' THEN jsonb_set(link, '{lastCheckRunKind}', '"post_content_processing"')
            ELSE link END ORDER BY position)
    FROM jsonb_array_elements(payload -> 'links') WITH ORDINALITY AS entry(link, position)))
WHERE event_id IN (SELECT event_id FROM scfd.stage_kind_rewrites)
    AND jsonb_typeof(payload -> 'links') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(payload -> 'links') link
        WHERE link ->> 'lastCheckRunKind' IN ('discover', 'harvest', 'process'));
