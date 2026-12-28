-- @contract since=v0.4.32
-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither reads nor writes a paused source
-- lint-allow: alter-column-type content_source_settings holds tens of rows, so the type change rewrites it for no noticeable time
-- 114-drop-source-pause: a content source has no operator's pause; an operator pauses its pipelines
-- (docs: packages/Module/Migrations/migrations.md § Schema).
--   - a `paused` source becomes `active`, and each active pipeline of it takes the operator's pause, so nothing starts to collect
--   - a pipeline that is paused already, proposed or archived stays as it is, and so do every schedule and every run
--   - the type `content_source_status` loses the label `paused`
-- A rerun finds the label gone and changes nothing.

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_enum WHERE enumtypid = 'scfd.content_source_status'::regtype AND enumlabel = 'paused') THEN
        RETURN;
    END IF;

    UPDATE scfd.pipelines p
    SET status = 'paused', pause_reason_type = 'operator', state_since = now()
    FROM scfd.content_source_settings s
    WHERE s.content_source_id = p.content_source_id AND s.status::text = 'paused' AND p.status = 'active';

    UPDATE scfd.content_source_settings
    SET status = 'active', state_since = now(), updated_at = now()
    WHERE status::text = 'paused';

    ALTER TYPE scfd.content_source_status RENAME TO content_source_status_before_116;
    CREATE TYPE scfd.content_source_status AS ENUM ('active', 'unavailable', 'preview_unavailable', 'quota_exhausted', 'retired');
    ALTER TABLE scfd.content_source_settings
        ALTER COLUMN status TYPE scfd.content_source_status USING status::text::scfd.content_source_status;
    DROP TYPE scfd.content_source_status_before_116;
END
$$;
