-- @contract since=v0.4.1
-- 106-stored-member-names: the stored documents take the member names their readers use. v0.4.1 renamed the members and
-- the columns, 080 only the columns, so a store upgraded over it kept the old names inside its jsonb
-- (docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - every key takes its new name with its value; no other key and no value changes, but for the points below
--       posts.base, link_readings.fields    the envelope, its extras.event, .listing, .source and .listingAi
--       subscription_event.payload          the post, its links and the envelope in base; .matched the verdict
--       posts.field_prov, link_readings.tier_map   the keys, which are envelope member names
--       post_extractions.answer, subjects.facts    the model's answer and the facts taken from it
--       post_extractions.flags              the paths its flags name
--       processing_results.result, subject_events.payload, runs.frozen, work_item.plan_ref, schedules.stage_options,
--       search_snapshots.criteria and .method, link_readings.contacts
--   - a listing's evidence[].path and unknownValues[].path name the renamed member, and so does the field of a history entry
--   - the field of an extraction's flag is a member's path, in post_extractions.flags, in the answer and in extras.listingAi:
--     it is renamed as a whole path, by the use case, and a path no pair names stays
--   - post_revisions.updated_fields, a text[], names the envelope members a revision changed: kind and eventKind are renamed
--   - post_revisions.prices_hash hashes the names in posts.base prices, so it moves with them
--   - runs.frozen lacks what a source gained since: key, url, name, platformInstanceType and readMethod come from its row,
--     and an auto-off reason takes the casing 040 gave the wire
--   - an object that holds both names keeps the new one
--   - what a publisher or an operator named stays: schemaOrg, attributes, a scope's parameters, a tag flag's field
--
-- scfd.stored_member_rewrites records each document once: a row per renamed key would be 1.6 million rows for 18,685 posts.
-- It holds the new document's hash, and the old document only when renaming back would not give it exactly; a revision
-- whose updated_fields moved is recorded the same way. A rerun finds no old name, changes nothing and keeps the records.

CREATE TABLE IF NOT EXISTS scfd.stored_member_rewrites (
    target   varchar(64) NOT NULL,
    row_id   uuid        NOT NULL,
    part     text        NOT NULL,
    new_hash uuid        NOT NULL,
    original jsonb       NULL,
    CONSTRAINT pk_stored_member_rewrites PRIMARY KEY (target, row_id, part)
);

-- each key of a pair takes its other name wherever it stands in the value; a stored quote is escaped, so no text matches
CREATE OR REPLACE FUNCTION pg_temp.scfd_names(document jsonb, pairs text[], back boolean) RETURNS jsonb
    LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    known integer := CASE WHEN back THEN 2 ELSE 1 END;
    body text := document::text;
BEGIN
    FOR pair IN 1 .. array_length(pairs, 1) LOOP
        body := replace(body, '"' || pairs[pair][known] || '": ', '"' || pairs[pair][3 - known] || '": ');
    END LOOP;
    -- jsonb writes the older name first and keeps the last of two equal keys, so the newer name wins
    RETURN body::jsonb;
END
$$;

-- the same below one path only
CREATE OR REPLACE FUNCTION pg_temp.scfd_names_at(document jsonb, path text[], pairs text[], back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN jsonb_typeof(document #> path) IN ('object', 'array')
        THEN jsonb_set(document, path, pg_temp.scfd_names(document #> path, pairs, back)) ELSE document END
$$;

-- the same for an object's own keys, not for the ones below them
CREATE OR REPLACE FUNCTION pg_temp.scfd_own_names(document jsonb, pairs text[], back boolean) RETURNS jsonb
    LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    known integer := CASE WHEN back THEN 2 ELSE 1 END;
BEGIN
    IF jsonb_typeof(document) IS DISTINCT FROM 'object' THEN
        RETURN document;
    END IF;
    FOR pair IN 1 .. array_length(pairs, 1) LOOP
        IF document ? pairs[pair][known] THEN
            document := jsonb_build_object(pairs[pair][3 - known], document -> pairs[pair][known]) || (document - pairs[pair][known]);
        END IF;
    END LOOP;
    RETURN document;
END
$$;

-- a source's native members that took a new name, by the schema they are written in
CREATE OR REPLACE FUNCTION pg_temp.scfd_source_names(schema text) RETURNS text[]
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE schema
        WHEN 'birbir.ad.v1' THEN '{{locale,localeType},{currency,currencyType},{transaction,transactionType},
            {condition,conditionType},{availability,availabilityType}}'::text[]
        WHEN 'etagi.ad.v1' THEN '{{locale,localeType},{transaction,transactionType},{priceCurrency,priceCurrencyType}}'
        WHEN 'immo.ad.v1' THEN '{{kind,type},{locale,localeType},{currency,currencyType}}'
        WHEN 'realt24.ad.v1' THEN '{{locale,localeType},{transaction,transactionType},{currency,currencyType}}'
        WHEN 'realting.ad.v1' THEN '{{deal,dealType}}' END
$$;

-- the publisher's own labels below the native fields stay
CREATE OR REPLACE FUNCTION pg_temp.scfd_source_fields(document jsonb, back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN pg_temp.scfd_source_names(document ->> 'schema') IS NOT NULL AND jsonb_typeof(document -> 'fields') = 'object'
        THEN jsonb_set(document, '{fields}',
            pg_temp.scfd_own_names(document -> 'fields', pg_temp.scfd_source_names(document ->> 'schema'), back)) ELSE document END
$$;

-- extras.listing, with the pointers in its evidence that name a renamed member of the listing or of the source's fields
CREATE OR REPLACE FUNCTION pg_temp.scfd_listing(document jsonb, back boolean) RETURNS jsonb
    LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    pairs text[] := '{{kind,type},{marketSegment,marketSegmentType},{construction,constructionType},{finishing,finishingType},
        {renovation,renovationType},{role,roleType},{bathroomArrangement,bathroomArrangementType},{furnishing,furnishingType},
        {layout,layoutType},{roomConnectivity,roomConnectivityType},{transaction,transactionType},{period,periodType},
        {scope,scopeType},{accountClass,accountClassType}}';
    pointers text[] := '{{property/kind,property/type},{property/marketSegment,property/marketSegmentType},
        {property/construction,property/constructionType},{property/finishing,property/finishingType},
        {property/renovation,property/renovationType},{property/buildYear/role,property/buildYear/roleType},
        {unit/bathroomArrangement,unit/bathroomArrangementType},{unit/furnishing,unit/furnishingType},{unit/layout,unit/layoutType},
        {unit/roomConnectivity,unit/roomConnectivityType},{publisher/accountClass,publisher/accountClassType}}';
    natives text[] := pg_temp.scfd_source_names(document #>> '{mapping,sourceSchema}');
    known integer := CASE WHEN back THEN 2 ELSE 1 END;
    body text;
BEGIN
    IF jsonb_typeof(document) IS DISTINCT FROM 'object' THEN
        RETURN document;
    END IF;

    body := document::text;
    FOR pair IN 1 .. array_length(pairs, 1) LOOP
        body := replace(body, '"' || pairs[pair][known] || '": ', '"' || pairs[pair][3 - known] || '": ');
    END LOOP;
    FOR pair IN 1 .. array_length(pointers, 1) LOOP
        body := replace(body, '"path": "/' || pointers[pair][known] || '"', '"path": "/' || pointers[pair][3 - known] || '"');
    END LOOP;
    body := CASE WHEN back
        THEN regexp_replace(body, '("path": "/(?:offers|features)/[0-9]+/(?:transaction|period|scope))Type"', '\1"', 'g')
        ELSE regexp_replace(body, '("path": "/(?:offers|features)/[0-9]+/(?:transaction|period|scope))"', '\1Type"', 'g') END;
    FOR pair IN 1 .. COALESCE(array_length(natives, 1), 0) LOOP
        body := replace(body, '"sourcePath": "/fields/' || natives[pair][known] || '"', '"sourcePath": "/fields/' || natives[pair][3 - known] || '"');
    END LOOP;
    RETURN body::jsonb;
END
$$;

-- an extraction's flags; [] is a list's index, and the listing check flags the author as author, never author.type
CREATE OR REPLACE FUNCTION pg_temp.scfd_flags(document jsonb, use_case text, back boolean) RETURNS jsonb
    LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    known integer := CASE WHEN back THEN 2 ELSE 1 END;
    pairs text[] := CASE use_case
        WHEN 'extract-event' THEN '{{format,formatType},{access,accessType},{fashion.audience,fashion.audienceType},
            {relation.role,relation.roleType},{occurrences[].precision,occurrences[].precisionLevel},
            {occurrences[].certainty,occurrences[].certaintyType},{registration.opens.precision,registration.opens.precisionLevel},
            {registration.deadline.precision,registration.deadline.precisionLevel}}'::text[]
        WHEN 'extract-listing' THEN '{{propertyKind,propertyType},{invalid,invalidReasonType},{furnished,furnishedType},
            {space.use,space.useType},{space.commercialKind,space.commercialType},{price.currency,price.currencyType},
            {price.period,price.periodType},{price.basis,price.basisType},{item.layout,item.layoutType},
            {item.renovation,item.renovationLevel},{relation.role,relation.roleType},{author.kind,author}}' END;
    named text;
BEGIN
    IF jsonb_typeof(document) IS DISTINCT FROM 'array' THEN
        RETURN document;
    END IF;
    FOR flag IN 0 .. jsonb_array_length(document) - 1 LOOP
        named := document -> flag ->> 'field';
        FOR pair IN 1 .. COALESCE(array_length(pairs, 1), 0) LOOP
            IF regexp_replace(named, '\[[0-9]+\]', '[]') = pairs[pair][known] THEN
                document := jsonb_set(document, ARRAY[flag::text, 'field'],
                    to_jsonb(replace(pairs[pair][3 - known], '[]', COALESCE(substring(named FROM '\[[0-9]+\]'), ''))));
            END IF;
        END LOOP;
    END LOOP;
    RETURN document;
END
$$;

-- the same for the flags below one path
CREATE OR REPLACE FUNCTION pg_temp.scfd_flags_at(document jsonb, path text[], use_case text, back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN jsonb_typeof(document #> path) = 'array'
        THEN jsonb_set(document, path, pg_temp.scfd_flags(document #> path, use_case, back)) ELSE document END
$$;

-- an extraction's answer and its flags; item.propertyType, landmarks[].type and bathrooms.type always had these names
CREATE OR REPLACE FUNCTION pg_temp.scfd_answer(document jsonb, use_case text, back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE
        WHEN jsonb_typeof(document) IS DISTINCT FROM 'object' THEN document
        WHEN use_case = 'extract-event' THEN pg_temp.scfd_flags_at(pg_temp.scfd_names(document, '{{format,formatType},
            {access,accessType},{precision,precisionLevel},{certainty,certaintyType},{role,roleType},{audience,audienceType}}', back),
            '{flags}', use_case, back)
        WHEN use_case = 'extract-listing' THEN pg_temp.scfd_flags_at(pg_temp.scfd_names_at(pg_temp.scfd_own_names(
            pg_temp.scfd_names(document, '{{furnished,furnishedType},{role,roleType},{use,useType},{commercialKind,commercialType},
                {currency,currencyType},{period,periodType},{basis,basisType},{layout,layoutType},{renovation,renovationLevel},
                {unit,unitType},{billing,billingType}}', back),
            '{{propertyKind,propertyType},{invalid,invalidReasonType}}', back), '{author}', '{{kind,type}}', back),
            '{flags}', use_case, back)
        ELSE document END
$$;

-- a post envelope; its media[].role, its event's kind and deadlines[].kind, and schemaOrg keep their names
CREATE OR REPLACE FUNCTION pg_temp.scfd_envelope(document jsonb, back boolean) RETURNS jsonb
    LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    extras jsonb := document -> 'extras';
    event jsonb := extras -> 'event';
BEGIN
    IF jsonb_typeof(document) IS DISTINCT FROM 'object' THEN
        RETURN document;
    END IF;

    document := pg_temp.scfd_names(document - 'extras', '{{kind,type},{eventKind,formatType},{precision,precisionLevel},
        {certainty,certaintyType},{tier,tierLevel}}', back);
    document := pg_temp.scfd_names_at(document, '{dates}', '{{role,roleType}}', back);
    document := pg_temp.scfd_names_at(document, '{prices}', '{{role,roleType}}', back);
    IF extras IS NULL THEN
        RETURN document;
    END IF;

    IF jsonb_typeof(event) = 'object' THEN
        event := pg_temp.scfd_names(event - 'schemaOrg', '{{precision,precisionLevel},{certainty,certaintyType}}', back)
            || CASE WHEN event ? 'schemaOrg' THEN jsonb_build_object('schemaOrg', event -> 'schemaOrg') ELSE '{}' END;
        event := pg_temp.scfd_names_at(event, '{offers}', '{{role,roleType}}', back);
        event := pg_temp.scfd_names_at(event, '{links}', '{{kind,type}}', back);
        event := pg_temp.scfd_names_at(event, '{media}', '{{kind,type}}', back);
        event := pg_temp.scfd_names_at(event, '{contacts}', '{{kind,type}}', back);
        event := pg_temp.scfd_names_at(event, '{place}', '{{kind,type}}', back);
        extras := jsonb_set(extras, '{event}', event);
    END IF;
    IF jsonb_typeof(extras -> 'listing') = 'object' THEN
        extras := jsonb_set(extras, '{listing}', pg_temp.scfd_listing(extras -> 'listing', back));
    END IF;
    IF pg_temp.scfd_source_names(extras #>> '{source,schema}') IS NOT NULL THEN
        extras := jsonb_set(extras, '{source}', pg_temp.scfd_source_fields(extras -> 'source', back));
    END IF;
    IF jsonb_typeof(extras #> '{listingAi,answer}') = 'object' THEN
        extras := jsonb_set(extras, '{listingAi,answer}', pg_temp.scfd_answer(extras #> '{listingAi,answer}', 'extract-listing', back));
    END IF;
    extras := pg_temp.scfd_flags_at(extras, '{listingAi,flags}', 'extract-listing', back);
    RETURN jsonb_set(document, '{extras}', extras);
END
$$;

-- a delivered post: the envelope in base, the post's and its links' own members, and each link's native fields
CREATE OR REPLACE FUNCTION pg_temp.scfd_post(document jsonb, back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN jsonb_typeof(document) IS DISTINCT FROM 'object' THEN document ELSE
        pg_temp.scfd_own_names(document, '{{state,status}}', back)
        || CASE WHEN document ? 'base' THEN jsonb_build_object('base', pg_temp.scfd_envelope(document -> 'base', back)) ELSE '{}' END
        || CASE WHEN document ? 'fieldSources' THEN jsonb_build_object('fieldSources',
            pg_temp.scfd_own_names(document -> 'fieldSources', '{{kind,type},{eventKind,formatType}}', back)) ELSE '{}' END
        || CASE WHEN jsonb_typeof(document -> 'links') = 'array' THEN jsonb_build_object('links', (
            SELECT COALESCE(jsonb_agg(CASE WHEN jsonb_typeof(link.item) = 'object' THEN
                pg_temp.scfd_names_at(pg_temp.scfd_own_names(link.item, '{{state,status},{role,roleType},
                    {lastCheckOutcome,lastCheckOutcomeType},{lastCheckRunKind,lastCheckRunType}}', back),
                    '{duplicate}', '{{match,matchType}}', back)
                || CASE WHEN link.item ? 'sourceFields' THEN jsonb_build_object('sourceFields',
                    pg_temp.scfd_source_fields(link.item -> 'sourceFields', back)) ELSE '{}' END
                ELSE link.item END ORDER BY link.position), '[]'::jsonb)
            FROM jsonb_array_elements(document -> 'links') WITH ORDINALITY AS link (item, position))) ELSE '{}' END
    END
$$;

-- a run's frozen settings, but for the operator's own keys: the scope's parameters and the steps' names
CREATE OR REPLACE FUNCTION pg_temp.scfd_frozen(document jsonb, back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN jsonb_typeof(document) IS DISTINCT FROM 'object' THEN document ELSE
        pg_temp.scfd_names_at(pg_temp.scfd_names_at(pg_temp.scfd_names_at(pg_temp.scfd_names_at(
        pg_temp.scfd_own_names(document, '{{kind,type}}', back)
        || CASE WHEN document ? 'pipeline' THEN jsonb_build_object('pipeline', pg_temp.scfd_own_names(document -> 'pipeline',
            '{{state,status},{pauseReason,pauseReasonType},{ai,aiModeType}}', back)) ELSE '{}' END
        || CASE WHEN document ? 'contentSource' THEN jsonb_build_object('contentSource', pg_temp.scfd_own_names(document -> 'contentSource',
            '{{state,status},{modelProcessing,modelProcessingModeType},{robotsPolicy,robotsPolicyType}}', back)) ELSE '{}' END,
        '{pipeline,autoOff}', '{{reason,reasonType}}', back),
        '{pipeline,schedules}', '{{kind,type},{mode,modeType},{walk,walkType}}', back),
        '{adapter,steps}', '{{role,roleType},{render,renderNeedType}}', back),
        '{stage}', '{{walk,walkType}}', back) END
$$;

-- a change log; an entry about a fact holds the fact as the answer names it, any other entry its own hand-written keys
CREATE OR REPLACE FUNCTION pg_temp.scfd_history(document jsonb, back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN jsonb_typeof(document) IS DISTINCT FROM 'array' THEN document ELSE (
        SELECT COALESCE(jsonb_agg(CASE WHEN jsonb_typeof(entry.item) = 'object' AND entry.item ->> 'field' LIKE 'facts.%' THEN
            pg_temp.scfd_names(entry.item, '{{precision,precisionLevel},{audience,audienceType}}', back)
            || jsonb_build_object('field', CASE
                WHEN entry.item ->> 'field' = CASE WHEN back THEN 'facts.formatType' ELSE 'facts.format' END
                    THEN CASE WHEN back THEN 'facts.format' ELSE 'facts.formatType' END
                WHEN entry.item ->> 'field' = CASE WHEN back THEN 'facts.accessType' ELSE 'facts.access' END
                    THEN CASE WHEN back THEN 'facts.access' ELSE 'facts.accessType' END
                ELSE entry.item ->> 'field' END)
            ELSE entry.item END ORDER BY entry.position), '[]'::jsonb)
        FROM jsonb_array_elements(document) WITH ORDINALITY AS entry (item, position)) END
$$;

-- a stored document of one column, in its new names or back in its old ones
CREATE OR REPLACE FUNCTION pg_temp.scfd_document(target text, part text, document jsonb, back boolean) RETURNS jsonb
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE
        WHEN jsonb_typeof(document) IS NULL OR jsonb_typeof(document) NOT IN ('object', 'array') THEN document
        WHEN target IN ('posts.base', 'link_readings.fields') THEN pg_temp.scfd_envelope(document, back)
        WHEN target = 'posts.field_prov' THEN pg_temp.scfd_own_names(document, '{{kind,type},{eventKind,formatType}}', back)
        WHEN target = 'link_readings.tier_map' THEN pg_temp.scfd_names(document, '{{kind,type},{eventKind,formatType},{tier,tierLevel}}', back)
        WHEN target = 'link_readings.contacts' THEN pg_temp.scfd_names(document, '{{kind,type}}', back)
        WHEN target = 'post_extractions.answer' THEN pg_temp.scfd_answer(document, split_part(part, ' ', 1), back)
        WHEN target = 'post_extractions.flags' THEN pg_temp.scfd_flags(document, split_part(part, ' ', 1), back)
        -- another processor's result is left as it is, so each of SCFD's two is told by its schema
        WHEN target = 'processing_results.result' AND document ->> 'schema' = 'saved-reading@1'
            AND jsonb_typeof(document -> 'listing') = 'object'
            THEN jsonb_set(document, '{listing}', pg_temp.scfd_listing(document -> 'listing', back))
        WHEN target = 'processing_results.result' AND document ->> 'schema' = 'rental-terms@2'
            THEN pg_temp.scfd_names_at(document, '{fields}', '{{unit,unitType},{billing,billingType}}', back)
        WHEN target = 'subjects.facts' AND part = 'event' THEN pg_temp.scfd_answer(document, 'extract-event', back)
        WHEN target = 'subjects.facts' THEN pg_temp.scfd_names_at(pg_temp.scfd_own_names(document, '{{propertyKind,propertyType}}', back),
            '{space}', '{{commercialKind,commercialType}}', back)
        WHEN target = 'subject_events.payload' THEN pg_temp.scfd_names(document,
            '{{cadence,cadenceType},{precision,precisionLevel},{certainty,certaintyType}}', back)
        WHEN target = 'subject_occurrences.history' THEN pg_temp.scfd_history(document, back)
        WHEN target = 'runs.frozen' THEN pg_temp.scfd_frozen(document, back)
        WHEN target = 'work_item.plan_ref' THEN pg_temp.scfd_names_at(document, '{requirements}', '{{render,renderNeedType}}', back)
        WHEN target = 'schedules.stage_options' THEN pg_temp.scfd_own_names(document, '{{walk,walkType}}', back)
        WHEN target = 'search_snapshots.criteria' THEN pg_temp.scfd_names_at(pg_temp.scfd_own_names(document, '{{mode,modeType}}', back),
            '{realEstate}', '{{transaction,transactionType},{propertyUse,propertyUseType}}', back)
        WHEN target = 'search_snapshots.method' THEN pg_temp.scfd_own_names(document, '{{mode,modeType},{sortBy,sortType}}', back)
        WHEN target = 'subscription_event.matched' THEN pg_temp.scfd_own_names(document, '{{verdict,verdictType}}', back)
        WHEN target = 'subscription_event.payload' THEN pg_temp.scfd_post(document, back)
        ELSE document END
$$;

-- fetch_timeout is fetchTimeout on the wire
CREATE OR REPLACE FUNCTION pg_temp.scfd_camel(word text) RETURNS text
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN strpos(word, '_') = 0 THEN word
        ELSE lower(left(word, 1)) || substr(replace(initcap(replace(word, '_', ' ')), ' ', ''), 2) END
$$;

-- a run frozen before a source had a key, an address, a platform and a read method takes them, and a name, from its row
CREATE OR REPLACE FUNCTION pg_temp.scfd_frozen_filled(document jsonb) RETURNS jsonb
    LANGUAGE plpgsql STABLE AS $$
DECLARE
    source scfd.content_sources;
BEGIN
    IF jsonb_typeof(document #> '{pipeline,autoOff,reasonType}') = 'string' THEN
        document := jsonb_set(document, '{pipeline,autoOff,reasonType}',
            to_jsonb(pg_temp.scfd_camel(document #>> '{pipeline,autoOff,reasonType}')));
    END IF;

    SELECT * INTO source FROM scfd.content_sources WHERE id::text = document #>> '{contentSource,id}';
    IF FOUND THEN
        document := jsonb_set(document, '{contentSource}', jsonb_build_object('key', source.key, 'url', source.url, 'name', source.name,
            'platformInstanceType', pg_temp.scfd_camel(source.platform_instance_type::text),
            'readMethod', pg_temp.scfd_camel(source.read_method::text)) || (document -> 'contentSource'));
    END IF;
    RETURN document;
END
$$;

UPDATE scfd.post_revisions AS revision
SET prices_hash = sha256(convert_to(post.prices::text, 'UTF8'))
FROM (SELECT id, base -> 'prices' AS old_prices, pg_temp.scfd_names(base -> 'prices', '{{role,roleType}}', false) AS prices
      FROM scfd.posts) AS post
WHERE revision.post_id = post.id AND post.prices IS DISTINCT FROM post.old_prices
    AND revision.prices_hash = sha256(convert_to(post.old_prices::text, 'UTF8'));

-- the envelope members a revision names as changed
CREATE OR REPLACE FUNCTION pg_temp.scfd_updated_fields(fields text[], back boolean) RETURNS text[]
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN back THEN array_replace(array_replace(fields, 'type', 'kind'), 'formatType', 'eventKind')
        ELSE array_replace(array_replace(fields, 'kind', 'type'), 'eventKind', 'formatType') END
$$;

-- a revision is written once and never updated, so the record of one names it for good
WITH renamed AS MATERIALIZED (
    SELECT post_id, revision, updated_fields AS stored, pg_temp.scfd_updated_fields(updated_fields, false) AS fields
    FROM scfd.post_revisions
    WHERE updated_fields && ARRAY['kind', 'eventKind']
), updated AS (
    UPDATE scfd.post_revisions AS held SET updated_fields = renamed.fields
    FROM renamed
    WHERE held.post_id = renamed.post_id AND held.revision = renamed.revision
)
INSERT INTO scfd.stored_member_rewrites AS record (target, row_id, part, new_hash, original)
SELECT 'post_revisions.updated_fields', post_id, revision::text, md5(fields::text)::uuid,
    CASE WHEN pg_temp.scfd_updated_fields(fields, true) IS DISTINCT FROM stored THEN to_jsonb(stored) END
FROM renamed
ON CONFLICT (target, row_id, part) DO UPDATE SET new_hash = excluded.new_hash, original = excluded.original;

DO $$
DECLARE
    item record;
BEGIN
    -- each document meets its row through the primary key; a hash of the documents would spill to disk
    SET LOCAL enable_hashjoin = off;
    SET LOCAL enable_mergejoin = off;
    FOR item IN SELECT * FROM (VALUES
            ('posts.base', 'id', $q$''$q$),
            ('posts.field_prov', 'id', $q$''$q$),
            ('link_readings.fields', 'link_id', $q$''$q$),
            ('link_readings.tier_map', 'link_id', $q$''$q$),
            ('link_readings.contacts', 'link_id', $q$''$q$),
            ('post_extractions.answer', 'post_id', $q$use_case || ' ' || encode(content_hash, 'hex')$q$),
            ('post_extractions.flags', 'post_id', $q$use_case || ' ' || encode(content_hash, 'hex')$q$),
            ('processing_results.result', 'capture_id', $q$processor$q$),
            ('subjects.facts', 'id', $q$subject_type$q$),
            ('subject_events.payload', 'event_id', $q$''$q$),
            ('subject_occurrences.history', 'id', $q$''$q$),
            ('runs.frozen', 'id', $q$''$q$),
            ('work_item.plan_ref', 'id', $q$''$q$),
            ('schedules.stage_options', 'id', $q$''$q$),
            ('search_snapshots.criteria', 'id', $q$''$q$),
            ('search_snapshots.method', 'id', $q$''$q$),
            ('subscription_event.matched', 'event_id', $q$''$q$),
            ('subscription_event.payload', 'event_id', $q$''$q$)) AS stored (target, id_column, part)
    LOOP
        EXECUTE format($sql$
            WITH renamed AS MATERIALIZED (
                SELECT row_id, part, stored, CASE WHEN %1$L = 'runs.frozen' THEN pg_temp.scfd_frozen_filled(document) ELSE document END AS document
                FROM (SELECT %4$I AS row_id, %5$s AS part, %3$I AS stored, pg_temp.scfd_document(%1$L, %5$s, %3$I, false) AS document
                      FROM scfd.%2$I) AS held
            ), updated AS (
                UPDATE scfd.%2$I AS held SET %3$I = renamed.document
                FROM renamed
                WHERE held.%4$I = renamed.row_id AND %5$s = renamed.part AND renamed.document IS DISTINCT FROM renamed.stored
            )
            INSERT INTO scfd.stored_member_rewrites AS record (target, row_id, part, new_hash, original)
            SELECT %1$L, row_id, part, md5(document::text)::uuid,
                CASE WHEN pg_temp.scfd_document(%1$L, part, document, true) IS DISTINCT FROM stored THEN stored END
            FROM renamed
            WHERE document IS DISTINCT FROM stored
            ON CONFLICT (target, row_id, part) DO UPDATE SET new_hash = excluded.new_hash, original = excluded.original
            $sql$, item.target, split_part(item.target, '.', 1), split_part(item.target, '.', 2), item.id_column, item.part);
    END LOOP;
    SET LOCAL enable_hashjoin TO DEFAULT;
    SET LOCAL enable_mergejoin TO DEFAULT;
END
$$;
