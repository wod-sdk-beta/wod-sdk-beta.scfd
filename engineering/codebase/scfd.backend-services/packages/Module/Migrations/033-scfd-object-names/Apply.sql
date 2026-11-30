-- lint-allow: expand-only a name-only move of constraints and indexes; no code names one, so every release reads either
-- 033-scfd-object-names: the constraint and index names in the schema scfd drop the old code name harvest_, as 032 did
-- for the tables: pk_harvest_runs becomes pk_runs, ux_harvest_runs_active ux_runs_active, and a name Postgres derived
-- from a table, such as harvest_captures_default_pkey, captures_default_pkey
-- (docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - an index is renamed first, which renames the constraint it backs (primary key, unique), on a partition too
--   - a constraint without an index (check, foreign key, not-null) is renamed on its own table; a partitioned parent's
--     rename carries to the partitions that inherit it
--   - a name another object in scfd already holds stops the file, so nothing is half renamed
--   - only names holding harvest_ change, so a rerun finds nothing left to do

DO $$
DECLARE
    item record;
    new_name text;
BEGIN
    FOR item IN
        SELECT c.relname AS old_name
        FROM pg_class c
        WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('i', 'I') AND strpos(c.relname, 'harvest_') > 0
        ORDER BY c.relname
    LOOP
        new_name := overlay(item.old_name PLACING '' FROM strpos(item.old_name, 'harvest_') FOR 8);
        IF to_regclass(format('scfd.%I', new_name)) IS NOT NULL THEN
            RAISE EXCEPTION '033-scfd-object-names: index scfd.% cannot take the name %, which scfd already holds', item.old_name, new_name;
        END IF;
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.old_name, new_name);
    END LOOP;

    FOR item IN
        SELECT con.conname AS old_name, con.conrelid, rel.relname AS table_name
        FROM pg_constraint con
        JOIN pg_class rel ON rel.oid = con.conrelid
        WHERE con.connamespace = 'scfd'::regnamespace AND con.coninhcount = 0 AND strpos(con.conname, 'harvest_') > 0
        ORDER BY rel.relname, con.conname
    LOOP
        new_name := overlay(item.old_name PLACING '' FROM strpos(item.old_name, 'harvest_') FOR 8);
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = item.conrelid AND conname = new_name) THEN
            RAISE EXCEPTION '033-scfd-object-names: constraint % on scfd.% cannot take the name %, which the table already holds',
                item.old_name, item.table_name, new_name;
        END IF;
        EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.old_name, new_name);
    END LOOP;
END
$$;
