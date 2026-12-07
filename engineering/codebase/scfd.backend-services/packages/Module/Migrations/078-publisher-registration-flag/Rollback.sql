-- lint-allow: expand-only restores the publisher's prior registration column name
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_attribute
               WHERE attrelid = 'scfd.post_publishers'::regclass AND attname = 'is_registered' AND NOT attisdropped) THEN
        ALTER TABLE scfd.post_publishers RENAME COLUMN is_registered TO is_declared;
    END IF;
END
$$;
