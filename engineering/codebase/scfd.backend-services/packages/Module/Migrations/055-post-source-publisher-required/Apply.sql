-- lint-allow: expand-only a cut-over with no external users: the release that runs it writes a publisher on every source
-- 055-post-source-publisher-required: every post source has a publisher. A source with none takes its site's, named by
-- the handle (cut to 200) and keyed by the handle's slug, as RegistrationRules.SitePublisher declares it: the publisher
-- that holds the key, else the one that holds the name in any case, else a new one. A handle with no a-z or 0-9 states no
-- key: it takes the publisher of its name, else a new one keyed publisher, publisher-2 and on. The frozen settings of
-- a run take their source's publisher too, which queued work reads back. A rerun finds no source left without one.

DO $$
DECLARE
    item record;
    publisher uuid;
    candidate text;
    ordinal integer;
BEGIN
    FOR item IN
        SELECT s.id, left(s.handle, 200) AS name,
               -- the slug of RegistrationRules.DerivePostPublisherKey: accents and apostrophes dropped, the rest hyphened
               nullif(nullif(rtrim(left(btrim(regexp_replace(regexp_replace(
                   lower(normalize(s.handle, NFKD)),
                   '[̀-ͯʻʼ‘’''`]', '', 'g'),
                   '[^a-z0-9]+', '-', 'g'), '-'), 64), '-'), ''), 'publisher') AS slug
        FROM scfd.post_sources s
        WHERE s.post_publisher_id IS NULL
        ORDER BY s.created_at, s.id
    LOOP
        publisher := NULL;
        IF item.slug IS NOT NULL THEN
            SELECT p.id INTO publisher FROM scfd.post_publishers p WHERE p.key = item.slug;
        END IF;
        IF publisher IS NULL THEN
            SELECT p.id INTO publisher FROM scfd.post_publishers p WHERE lower(p.name) = lower(item.name);
        END IF;
        IF publisher IS NULL THEN
            candidate := coalesce(item.slug, 'publisher');
            ordinal := 1;
            WHILE EXISTS (SELECT 1 FROM scfd.post_publishers p WHERE p.key = candidate) LOOP
                ordinal := ordinal + 1;
                candidate := 'publisher-' || ordinal;
            END LOOP;
            INSERT INTO scfd.post_publishers (id, key, name, created_at)
            VALUES (uuidv7(), candidate, item.name, now())
            RETURNING id INTO publisher;
        END IF;
        UPDATE scfd.post_sources SET post_publisher_id = publisher WHERE id = item.id;
    END LOOP;
END
$$;

UPDATE scfd.runs r
SET frozen = jsonb_set(r.frozen, '{postSource,postPublisherId}', to_jsonb(s.post_publisher_id::text))
FROM scfd.post_sources s
WHERE r.frozen -> 'postSource' ->> 'id' = s.id::text
  AND r.frozen -> 'postSource' ->> 'postPublisherId' IS NULL;

ALTER TABLE scfd.post_sources ALTER COLUMN post_publisher_id SET NOT NULL;
