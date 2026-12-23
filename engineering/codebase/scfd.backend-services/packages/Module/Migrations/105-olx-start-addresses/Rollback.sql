-- Restores only the start addresses 105 recorded, where the pipeline still starts at the plain address and its former one is
-- free. Moved work keeps the plain address, which an older release reads too, and OLX refuses the former one.

DO $$
BEGIN
    IF to_regclass('scfd.start_address_rewrites') IS NOT NULL THEN
        UPDATE scfd.pipelines p
        SET scope = jsonb_set(p.scope, '{url}', to_jsonb(r.old_url)), scope_key = r.old_scope_key
        FROM scfd.start_address_rewrites r
        WHERE r.pipeline_id = p.id AND p.scope_key = r.new_scope_key
            AND NOT EXISTS (SELECT 1 FROM scfd.pipelines taken
                WHERE taken.content_source_id = p.content_source_id AND taken.scope_key = r.old_scope_key);
    END IF;
END
$$;

DROP TABLE IF EXISTS scfd.start_address_rewrites;
