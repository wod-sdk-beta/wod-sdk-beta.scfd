-- lint-allow: expand-only a value move: the delivered events' old stage kinds take their names, and no reader accepts the old ones
-- 066-payload-stage-kinds: a delivered event keeps its links as written, so one written before 035 names a link's
-- lastCheckRunKind discover, harvest or process, which no consumer reads into WorkKind (decided 2026-12-06). Each takes
-- 035's new name in the snake_case form the payload writes: post_preview_capture, post_follow_up_capture and
-- post_content_processing (docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - only links[].lastCheckRunKind changes; the rest of the payload and the order of its links stay
--   - only events holding an old value are rewritten, so a rerun finds nothing left to do

UPDATE scfd.subscription_event
SET payload = jsonb_set(payload, '{links}', (
    SELECT jsonb_agg(CASE link ->> 'lastCheckRunKind'
            WHEN 'discover' THEN jsonb_set(link, '{lastCheckRunKind}', '"post_preview_capture"')
            WHEN 'harvest' THEN jsonb_set(link, '{lastCheckRunKind}', '"post_follow_up_capture"')
            WHEN 'process' THEN jsonb_set(link, '{lastCheckRunKind}', '"post_content_processing"')
            ELSE link END ORDER BY position)
    FROM jsonb_array_elements(payload -> 'links') WITH ORDINALITY AS entry(link, position)))
WHERE jsonb_typeof(payload -> 'links') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(payload -> 'links') link
        WHERE link ->> 'lastCheckRunKind' IN ('discover', 'harvest', 'process'));
