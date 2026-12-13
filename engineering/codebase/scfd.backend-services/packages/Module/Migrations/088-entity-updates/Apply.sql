-- lint-allow: expand-only a rename and a cut-over with no external users: the release that runs it reads only the new names
-- lint-allow: alter-column-type post_sources holds tens of rows, so the type change rewrites it for no noticeable time
-- lint-allow: constraint-not-valid pipelines holds tens of rows, and the check reads each once
-- 088-entity-updates: three entity changes (developer, 2026-12-14).
--   - the publisher store takes the entity's name: `scfd.post_publishers` is `scfd.content_publishers`, with its primary key,
--     check constraints, unique indexes and (Postgres 18) not-null constraints renamed to match
--   - a post source's platform is the platform enum: `post_sources.type` (`post_source_type`) is `platform_instance_type`
--     (`scfd.platform_instance_type`), `web` becomes `other` and every other label stays
--   - a source has no permission: drops `post_sources.permission`, `host_state.permission` and `host_policies.permission` with
--     their checks and the type `post_source_permission`, the pipeline status `pending_approval` and the pause reason `permission`
-- Data: a pipeline in `pending_approval` becomes `active`; one paused for `permission` stays paused, now for `operator`, the
-- reason only a person lifts. A source whose permission was `denied` is turned off first: its catalog entry in
-- `scfd.catalog_sources` is turned off (every source of that entry stops with it), and a source with no catalog key is
-- paused, the only off state it has. A host or host policy that was not `open` or `granted` is fetched again.
-- A rerun finds the columns gone and changes nothing
-- (docs: packages/Module/Migrations/migrations.md § Schema).

DO $$
DECLARE
    item record;
BEGIN
    IF to_regclass('scfd.post_publishers') IS NOT NULL THEN
        ALTER TABLE scfd.post_publishers RENAME TO content_publishers;
    END IF;

    FOR item IN SELECT conname FROM pg_constraint
        WHERE conrelid = to_regclass('scfd.content_publishers') AND conname LIKE '%post\_publishers%'
    LOOP
        EXECUTE format('ALTER TABLE scfd.content_publishers RENAME CONSTRAINT %I TO %I',
            item.conname, replace(item.conname, 'post_publishers', 'content_publishers'));
    END LOOP;

    FOR item IN SELECT indexname FROM pg_indexes
        WHERE schemaname = 'scfd' AND tablename = 'content_publishers' AND indexname LIKE '%post\_publishers%'
    LOOP
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.indexname, replace(item.indexname, 'post_publishers', 'content_publishers'));
    END LOOP;
END
$$;

DO $$
BEGIN
    IF to_regtype('scfd.platform_instance_type') IS NULL THEN
        CREATE TYPE scfd.platform_instance_type AS ENUM ('other', 'telegram', 'instagram', 'x', 'facebook', 'whats_app', 'you_tube', 'threads', 'tik_tok');
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'type') THEN
        ALTER TABLE scfd.post_sources
            ALTER COLUMN type TYPE scfd.platform_instance_type
            USING (CASE type::text WHEN 'web' THEN 'other' ELSE type::text END)::scfd.platform_instance_type;
        ALTER TABLE scfd.post_sources RENAME COLUMN type TO platform_instance_type;
    END IF;
END
$$;

DROP TYPE IF EXISTS scfd.post_source_type;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'permission') THEN
        EXECUTE $q$
            INSERT INTO scfd.catalog_sources (key, is_turned_on, updated_at, updated_by)
            SELECT DISTINCT catalog_key, false, now(), 'migration 088'
            FROM scfd.post_sources
            WHERE permission = 'denied' AND catalog_key IS NOT NULL
            ON CONFLICT (key) DO UPDATE SET is_turned_on = false, updated_at = now(), updated_by = 'migration 088'
            $q$;
        EXECUTE $q$
            UPDATE scfd.post_sources
            SET status = 'paused', state_since = now(), updated_at = now()
            WHERE permission = 'denied' AND catalog_key IS NULL AND status = 'active'
            $q$;
    END IF;
END
$$;

UPDATE scfd.pipelines SET status = 'active', state_since = now() WHERE status = 'pending_approval';
UPDATE scfd.pipelines SET pause_reason_type = 'operator' WHERE pause_reason_type = 'permission';

ALTER TABLE scfd.pipelines
    DROP CONSTRAINT IF EXISTS ck_pipelines_state,
    ADD CONSTRAINT ck_pipelines_state CHECK (status IN ('proposed', 'active', 'paused', 'archived')),
    DROP CONSTRAINT IF EXISTS ck_pipelines_pause,
    ADD CONSTRAINT ck_pipelines_pause CHECK (
        (status = 'paused') = (pause_reason_type IS NOT NULL)
        AND (pause_reason_type IS NULL OR pause_reason_type IN ('operator', 'budget_hard', 'idle')));

ALTER TABLE scfd.post_sources DROP COLUMN IF EXISTS permission;
ALTER TABLE scfd.host_state DROP COLUMN IF EXISTS permission;
ALTER TABLE scfd.host_policies DROP COLUMN IF EXISTS permission;

DROP TYPE IF EXISTS scfd.post_source_permission;
