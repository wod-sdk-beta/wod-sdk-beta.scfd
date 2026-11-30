-- Gives the stored data the names 036 replaced: the harvest:capture: AI subjects and the #harvest-row- fragment of the
-- Uzexpocentre external keys, in scfd.post_links, scfd.discoveries, scfd.entity_relations.offer and scfd.work_item.payload.

DO $$
BEGIN
    IF to_regclass('ai.ai_inferences') IS NOT NULL THEN
        UPDATE ai.ai_inferences SET subject = 'harvest:capture:' || substr(subject, 14) WHERE subject LIKE 'scfd:capture:%';
    END IF;
    IF to_regclass('ai.ai_eval_items') IS NOT NULL THEN
        UPDATE ai.ai_eval_items SET subject = 'harvest:capture:' || substr(subject, 14) WHERE subject LIKE 'scfd:capture:%';
    END IF;
END
$$;

UPDATE scfd.post_links
SET external_key = regexp_replace(external_key, '#row-([0-9a-f]{24}(-[0-9]+)?)$', '#harvest-row-\1')
WHERE external_key ~ '#row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.post_links
SET origin_key = regexp_replace(origin_key, '#row-([0-9a-f]{24}(-[0-9]+)?)$', '#harvest-row-\1')
WHERE origin_key ~ '#row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.discoveries
SET external_key = regexp_replace(external_key, '#row-([0-9a-f]{24}(-[0-9]+)?)$', '#harvest-row-\1')
WHERE external_key ~ '#row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.entity_relations
SET offer = jsonb_set(offer, '{externalKey}', to_jsonb(regexp_replace(offer->>'externalKey', '#row-([0-9a-f]{24}(-[0-9]+)?)$', '#harvest-row-\1')))
WHERE offer->>'externalKey' ~ '#row-[0-9a-f]{24}(-[0-9]+)?$';

UPDATE scfd.work_item
SET payload = jsonb_set(payload, '{externalKey}', to_jsonb(regexp_replace(payload->>'externalKey', '#row-([0-9a-f]{24}(-[0-9]+)?)$', '#harvest-row-\1')))
WHERE payload->>'externalKey' ~ '#row-[0-9a-f]{24}(-[0-9]+)?$';
