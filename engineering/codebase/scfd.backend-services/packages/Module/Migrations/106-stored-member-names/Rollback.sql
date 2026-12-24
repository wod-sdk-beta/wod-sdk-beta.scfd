-- lint-allow: expand-only the rollback gives back the names 106 found; no release reads the record table
-- Restores only what 106 changed: a document scfd.stored_member_rewrites recorded takes its old names again while it is
-- still the document 106 wrote, and the table is dropped. One written since stays, and so does one whose row is gone. A
-- rerun finds no table and changes nothing. The functions are the ones of Apply.sql, called with back.
-- updated_fields are told apart the same way: only a revision 106 recorded is renamed back. One written since is newer
-- code's, where type and formatType mean those members, and no record names it.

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

-- the envelope members a revision names as changed
CREATE OR REPLACE FUNCTION pg_temp.scfd_updated_fields(fields text[], back boolean) RETURNS text[]
    LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN back THEN array_replace(array_replace(fields, 'type', 'kind'), 'formatType', 'eventKind')
        ELSE array_replace(array_replace(fields, 'kind', 'type'), 'eventKind', 'formatType') END
$$;

DO $$
DECLARE
    item record;
BEGIN
    IF to_regclass('scfd.stored_member_rewrites') IS NULL THEN
        RETURN;
    END IF;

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
        IF item.target = 'posts.base' THEN
            UPDATE scfd.post_revisions AS revision
            SET prices_hash = sha256(convert_to(post.old_prices::text, 'UTF8'))
            FROM (SELECT held.id, held.base -> 'prices' AS prices,
                      COALESCE(record.original, pg_temp.scfd_document(record.target, '', held.base, true)) -> 'prices' AS old_prices
                  FROM scfd.posts AS held
                  JOIN scfd.stored_member_rewrites AS record ON record.target = 'posts.base' AND record.row_id = held.id
                  WHERE record.new_hash = md5(held.base::text)::uuid) AS post
            WHERE revision.post_id = post.id AND post.prices IS DISTINCT FROM post.old_prices
                AND revision.prices_hash = sha256(convert_to(post.prices::text, 'UTF8'));
        END IF;

        EXECUTE format($sql$
            UPDATE scfd.%2$I AS held
            SET %3$I = COALESCE(record.original, pg_temp.scfd_document(%1$L, record.part, held.%3$I, true))
            FROM scfd.stored_member_rewrites AS record
            WHERE record.target = %1$L AND held.%4$I = record.row_id AND %5$s = record.part
                AND record.new_hash = md5(held.%3$I::text)::uuid
            $sql$, item.target, split_part(item.target, '.', 1), split_part(item.target, '.', 2), item.id_column, item.part);
    END LOOP;

    UPDATE scfd.post_revisions AS held
    SET updated_fields = CASE WHEN record.original IS NULL THEN pg_temp.scfd_updated_fields(held.updated_fields, true)
        ELSE ARRAY(SELECT jsonb_array_elements_text(record.original)) END
    FROM scfd.stored_member_rewrites AS record
    WHERE record.target = 'post_revisions.updated_fields' AND held.post_id = record.row_id AND held.revision::text = record.part
        AND record.new_hash = md5(held.updated_fields::text)::uuid;
END
$$;

DROP TABLE IF EXISTS scfd.stored_member_rewrites;
