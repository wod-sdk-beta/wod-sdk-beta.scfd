-- lint-allow: expand-only a rename and a cut-over with no external users: the release that runs it reads only the old names
-- lint-allow: alter-column-type post_sources holds tens of rows, so the type change rewrites it for no noticeable time
-- lint-allow: constraint-not-valid pipelines holds tens of rows, and the check reads each once
-- 088-entity-updates rollback: restores the schema of 087; the data maps best effort.
--   - every post source returns with permission `open`, and every host and host policy with `open`: what the columns held
--     (restricted, granted, denied) is gone, and the sources 088 turned off or paused stay off or paused
--   - `other` returns as `web`; every other platform keeps its label
--   - the pipelines 088 made active stay active; the status `pending_approval` and the pause reason `permission` are allowed
--     again, and a pipeline 088 moved from `permission` to `operator` stays `operator`
--   - the publisher table, its constraints and its indexes take their `post_publishers` names back

DO $$
BEGIN
    IF to_regtype('scfd.post_source_permission') IS NULL THEN
        CREATE TYPE scfd.post_source_permission AS ENUM ('open', 'restricted', 'granted', 'denied');
    END IF;
END
$$;

ALTER TABLE scfd.post_sources ADD COLUMN IF NOT EXISTS permission scfd.post_source_permission NOT NULL DEFAULT 'open';
ALTER TABLE scfd.post_sources ALTER COLUMN permission DROP DEFAULT;

ALTER TABLE scfd.host_state
    ADD COLUMN IF NOT EXISTS permission text NOT NULL DEFAULT 'open',
    DROP CONSTRAINT IF EXISTS ck_host_state_permission,
    ADD CONSTRAINT ck_host_state_permission CHECK (permission IN ('open', 'restricted', 'granted', 'denied'));

ALTER TABLE scfd.host_policies
    ADD COLUMN IF NOT EXISTS permission text NOT NULL DEFAULT 'open',
    DROP CONSTRAINT IF EXISTS ck_host_policies_permission,
    ADD CONSTRAINT ck_host_policies_permission CHECK (permission IN ('open', 'restricted', 'granted', 'denied'));

ALTER TABLE scfd.pipelines
    DROP CONSTRAINT IF EXISTS ck_pipelines_state,
    ADD CONSTRAINT ck_pipelines_state CHECK (status IN ('proposed', 'pending_approval', 'active', 'paused', 'archived')),
    DROP CONSTRAINT IF EXISTS ck_pipelines_pause,
    ADD CONSTRAINT ck_pipelines_pause CHECK (
        (status = 'paused') = (pause_reason_type IS NOT NULL)
        AND (pause_reason_type IS NULL OR pause_reason_type IN ('operator', 'budget_hard', 'permission', 'idle')));

DO $$
BEGIN
    IF to_regtype('scfd.post_source_type') IS NULL THEN
        CREATE TYPE scfd.post_source_type AS ENUM ('web', 'telegram', 'instagram', 'x', 'facebook', 'whats_app', 'you_tube', 'threads', 'tik_tok');
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'platform_instance_type') THEN
        ALTER TABLE scfd.post_sources
            ALTER COLUMN platform_instance_type TYPE scfd.post_source_type
            USING (CASE platform_instance_type::text WHEN 'other' THEN 'web' ELSE platform_instance_type::text END)::scfd.post_source_type;
        ALTER TABLE scfd.post_sources RENAME COLUMN platform_instance_type TO type;
    END IF;
END
$$;

DROP TYPE IF EXISTS scfd.platform_instance_type;

DO $$
DECLARE
    item record;
BEGIN
    IF to_regclass('scfd.content_publishers') IS NOT NULL THEN
        ALTER TABLE scfd.content_publishers RENAME TO post_publishers;
    END IF;

    FOR item IN SELECT conname FROM pg_constraint
        WHERE conrelid = to_regclass('scfd.post_publishers') AND conname LIKE '%content\_publishers%'
    LOOP
        EXECUTE format('ALTER TABLE scfd.post_publishers RENAME CONSTRAINT %I TO %I',
            item.conname, replace(item.conname, 'content_publishers', 'post_publishers'));
    END LOOP;

    FOR item IN SELECT indexname FROM pg_indexes
        WHERE schemaname = 'scfd' AND tablename = 'post_publishers' AND indexname LIKE '%content\_publishers%'
    LOOP
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.indexname, replace(item.indexname, 'content_publishers', 'post_publishers'));
    END LOOP;
END
$$;
