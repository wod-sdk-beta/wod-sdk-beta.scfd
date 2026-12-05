-- Gives the delivered events' links the stage kinds 035 replaced: discover, harvest and process in
-- links[].lastCheckRunKind. As 035's rollback does for the stored rows, it renames every new value, those written since
-- 035 included.

UPDATE scfd.subscription_event
SET payload = jsonb_set(payload, '{links}', (
    SELECT jsonb_agg(CASE link ->> 'lastCheckRunKind'
            WHEN 'post_preview_capture' THEN jsonb_set(link, '{lastCheckRunKind}', '"discover"')
            WHEN 'post_follow_up_capture' THEN jsonb_set(link, '{lastCheckRunKind}', '"harvest"')
            WHEN 'post_content_processing' THEN jsonb_set(link, '{lastCheckRunKind}', '"process"')
            ELSE link END ORDER BY position)
    FROM jsonb_array_elements(payload -> 'links') WITH ORDINALITY AS entry(link, position)))
WHERE jsonb_typeof(payload -> 'links') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(payload -> 'links') link
        WHERE link ->> 'lastCheckRunKind' IN ('post_preview_capture', 'post_follow_up_capture', 'post_content_processing'));
