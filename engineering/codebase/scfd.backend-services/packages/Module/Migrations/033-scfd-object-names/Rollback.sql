-- Puts harvest_ back into the constraint and index names in scfd, where 033 took it out: after the kind prefix
-- (pk_runs becomes pk_harvest_runs) or at the front of a name Postgres derived from the table (captures_default_pkey
-- becomes harvest_captures_default_pkey). Every constraint and index at 032 held harvest_, so each plain name here is one 033 made, or one a
-- capture partition made later, which 032's own rollback names the harvest_ way too.

DO $$
DECLARE
    item record;
    old_name text;
BEGIN
    FOR item IN
        SELECT con.conname AS new_name, con.conrelid, rel.relname AS table_name
        FROM pg_constraint con
        JOIN pg_class rel ON rel.oid = con.conrelid
        WHERE con.connamespace = 'scfd'::regnamespace AND con.coninhcount = 0 AND con.contype NOT IN ('p', 'u', 'x')
          AND strpos(con.conname, 'harvest_') = 0
        ORDER BY rel.relname, con.conname
    LOOP
        old_name := CASE WHEN item.new_name ~ '^(pk|ix|ux|ck|fk)_'
            THEN regexp_replace(item.new_name, '^(pk|ix|ux|ck|fk)_', '\1_harvest_')
            ELSE 'harvest_' || item.new_name END;
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = item.conrelid AND conname = old_name) THEN
            RAISE EXCEPTION '033-scfd-object-names rollback: constraint % on scfd.% cannot take the name %, which the table already holds',
                item.new_name, item.table_name, old_name;
        END IF;
        EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.new_name, old_name);
    END LOOP;

    FOR item IN
        SELECT c.relname AS new_name
        FROM pg_class c
        WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('i', 'I') AND strpos(c.relname, 'harvest_') = 0
        ORDER BY c.relname
    LOOP
        old_name := CASE WHEN item.new_name ~ '^(pk|ix|ux|ck|fk)_'
            THEN regexp_replace(item.new_name, '^(pk|ix|ux|ck|fk)_', '\1_harvest_')
            ELSE 'harvest_' || item.new_name END;
        IF to_regclass(format('scfd.%I', old_name)) IS NOT NULL THEN
            RAISE EXCEPTION '033-scfd-object-names rollback: index scfd.% cannot take the name %, which scfd already holds', item.new_name, old_name;
        END IF;
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.new_name, old_name);
    END LOOP;
END
$$;
