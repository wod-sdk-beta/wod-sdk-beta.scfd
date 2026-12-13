-- lint-allow: expand-only a cut-over with no external users: the release that runs it uploads a logo for every publisher it declares
-- 085-post-publisher-logo-required: a publisher always has its logo (docs: packages/Module/PostPublishers/post-publishers.md).
-- scfd.post_publishers.logo_file_id is NOT NULL. The host uploads a logo to Files when it first declares a publisher, so a
-- publisher with no logo is one that stood before 085 and no upload can fix from SQL: Apply stops and names each such
-- publisher by key, and nothing changes until its logo is set. A rerun after the logos are set finishes the rest.

DO $$
DECLARE
    missing text;
BEGIN
    SELECT string_agg(key, ', ' ORDER BY key) INTO missing FROM scfd.post_publishers WHERE logo_file_id IS NULL;

    IF missing IS NOT NULL THEN
        RAISE EXCEPTION '085-post-publisher-logo-required stops: no logo is set for the publisher key(s) %', missing;
    END IF;
END
$$;

ALTER TABLE scfd.post_publishers ALTER COLUMN logo_file_id SET NOT NULL;
