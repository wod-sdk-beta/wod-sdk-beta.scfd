-- lint-allow: expand-only the publisher's registration flag is renamed at the v0.4 cutover
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_attribute
               WHERE attrelid = 'scfd.post_publishers'::regclass AND attname = 'is_declared' AND NOT attisdropped) THEN
        ALTER TABLE scfd.post_publishers RENAME COLUMN is_declared TO is_registered;
    END IF;
END
$$;
