-- 036-scfd-data-keys: the last two stored names of the old code name harvest leave the data. The AI module's record of a
-- rental-terms call names its capture by the subject scfd:capture:{id} (034 did the same for scfd:post:), and an
-- Uzexpocentre calendar row keeps its external key as {calendar url}#row-{hash}, not #harvest-row-{hash} (docs:
-- packages/Module/Migrations/migrations.md § Schema).
--
--   - the AI module sits beside SCFD in the schema ai only when the host turns it on; without its tables that part
--     changes nothing
--   - the external key is stored in scfd.post_links (external_key, and origin_key, which the Uzexpocentre reader sets to
--     the same text) and in scfd.discoveries.external_key; its copies in scfd.entity_relations.offer and in the payload
--     of scfd.work_item are what the listing lookup and a queued link check read, so they move with it
--   - the match is the whole fragment, #harvest-row-, 24 hex digits and an optional -n repeat suffix, at the end of the
--     text, so no other key is touched
--   - no unique index can collide: ux_post_links_identity (source_id, external_key) and the discoveries key
--     (container_id, source_id, external_key) hold only distinct old keys, the replace is one to one, and no #row- key
--     existed before this file; a collision would fail the whole file and leave every row as it was
--   - the delivered event history and the stored post documents keep the schema.org @id they were read with; the next
--     capture of a row writes the new one
--   - only old values change, so a rerun finds nothing left to do

DO $$
BEGIN
    IF to_regclass('ai.ai_inferences') IS NOT NULL THEN
        UPDATE ai.ai_inferences SET subject = 'scfd:capture:' || substr(subject, 17) WHERE subject LIKE 'harvest:capture:%';
    END IF;
    IF to_regclass('ai.ai_eval_items') IS NOT NULL THEN
        UPDATE ai.ai_eval_items SET subject = 'scfd:capture:' || substr(subject, 17) WHERE subject LIKE 'harvest:capture:%';
    END IF;
END
$$;

UPDATE scfd.post_links
SET external_key = regexp_replace(external_key, '#harvest-row-([0-9a-f]{24}(-[0-9]+)?)$', '#row-\1')
WHERE external_key ~ '#harvest-row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.post_links
SET origin_key = regexp_replace(origin_key, '#harvest-row-([0-9a-f]{24}(-[0-9]+)?)$', '#row-\1')
WHERE origin_key ~ '#harvest-row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.discoveries
SET external_key = regexp_replace(external_key, '#harvest-row-([0-9a-f]{24}(-[0-9]+)?)$', '#row-\1')
WHERE external_key ~ '#harvest-row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.entity_relations
SET offer = jsonb_set(offer, '{externalKey}', to_jsonb(regexp_replace(offer->>'externalKey', '#harvest-row-([0-9a-f]{24}(-[0-9]+)?)$', '#row-\1')))
WHERE offer->>'externalKey' ~ '#harvest-row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.work_item
SET payload = jsonb_set(payload, '{externalKey}', to_jsonb(regexp_replace(payload->>'externalKey', '#harvest-row-([0-9a-f]{24}(-[0-9]+)?)$', '#row-\1')))
WHERE payload->>'externalKey' ~ '#harvest-row-[0-9a-f]{24}(-[0-9]+)?$';
