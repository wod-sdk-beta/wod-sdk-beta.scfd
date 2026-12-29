-- Rows that fill every table and every column once the 19 files have applied; SchemaRollbackTests asks the catalog.
-- A later file runs over them. An id's first pair names its table; the behaviour tests address rows by these ids.

INSERT INTO scfd.tenants (id, slug, name, status, is_platform_credentials_allowed, created_at)
VALUES ('01000000-0000-7000-8000-000000000001', 'events', 'Events', 'active', true, '2026-12-01Z');

INSERT INTO scfd.api_keys (id, tenant_id, rotated_from, name, prefix, hash, scopes, created_at, expires_at, last_used_at, revoked_at)
VALUES ('02000000-0000-7000-8000-000000000001', '01000000-0000-7000-8000-000000000001', NULL, 'first', 'test_a', 'hash-a',
        '{read}', '2026-12-01Z', '2027-12-01Z', '2026-12-02Z', '2026-12-03Z'),
       ('02000000-0000-7000-8000-000000000002', '01000000-0000-7000-8000-000000000001', '02000000-0000-7000-8000-000000000001',
        'second', 'test_b', 'hash-b', '{read}', '2026-12-03Z', NULL, NULL, NULL);

INSERT INTO scfd.content_publishers (id, key, name, description, logo_file_id, created_at, updated_at)
VALUES ('03000000-0000-7000-8000-000000000001', 'afisha', 'Afisha', 'A publisher.', '03000000-0000-7000-8000-0000000000f1', '2026-12-01Z', '2026-12-01Z'),
       ('03000000-0000-7000-8000-000000000002', 'olx', 'OLX', 'A publisher.', '03000000-0000-7000-8000-0000000000f2', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.content_publisher_texts (content_publisher_id, language, description)
VALUES ('03000000-0000-7000-8000-000000000001', 'ru', 'Издатель.'),
       ('03000000-0000-7000-8000-000000000001', 'uz', 'Nashriyot.');

INSERT INTO scfd.content_sources (id, key, content_publisher_id, content_publisher_key, name, platform_instance_type, url, read_method, created_at, updated_at)
VALUES ('04000000-0000-7000-8000-000000000001', 'afisha_uz_website', '03000000-0000-7000-8000-000000000001', 'afisha', 'Afisha.uz',
        'other', 'https://www.afisha.uz/', 'sitemap', '2026-12-01Z', '2026-12-01Z'),
       ('04000000-0000-7000-8000-000000000002', 'olx_uz_website', '03000000-0000-7000-8000-000000000002', 'olx', 'OLX.uz',
        'other', 'https://www.olx.uz/', 'page', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.content_source_settings (id, content_source_id, catalog_key, retention_class, robots_policy_type, model_processing_mode_type,
    capability_policy, status, state_since, created_at, updated_at)
VALUES ('05000000-0000-7000-8000-000000000001', '04000000-0000-7000-8000-000000000001', 'example.afisha', 'standard', 'obey', 'manual',
        '{}', 'active', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z'),
       ('05000000-0000-7000-8000-000000000002', '04000000-0000-7000-8000-000000000002', NULL, 'standard', 'obey', 'off',
        '{}', 'active', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.content_source_categories (id, content_source_id, content_source_key, category_set_key, external_key, route, created_at, updated_at)
VALUES ('06000000-0000-7000-8000-000000000001', '04000000-0000-7000-8000-000000000002', 'olx_uz_website', 'categories', 'transport', '/transport/', '2026-12-01Z', '2026-12-01Z'),
       ('06000000-0000-7000-8000-000000000002', '04000000-0000-7000-8000-000000000002', 'olx_uz_website', 'categories', 'flats', '/flats/', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.catalog_sources (key, is_turned_on, updated_at, updated_by)
VALUES ('example.afisha', true, '2026-12-01Z', 'operator');

UPDATE scfd.source_image_policy SET collect_after = '2026-12-01Z';

INSERT INTO scfd.source_assets (id, content_source_id, kind, origin_url, post_id, file_id, bytes, outcome, retry_at, finished_at)
VALUES ('07000000-0000-7000-8000-000000000001', '04000000-0000-7000-8000-000000000001', 'image', 'https://www.afisha.uz/a.jpg',
        '10000000-0000-7000-8000-000000000001', '07000000-0000-7000-8000-0000000000f1', 1024, 'stored', '2026-12-01Z', '2026-12-01Z'),
       ('07000000-0000-7000-8000-000000000002', '04000000-0000-7000-8000-000000000001', 'favicon', 'https://www.afisha.uz/favicon.ico',
        NULL, NULL, NULL, NULL, '2026-12-01Z', NULL);

INSERT INTO scfd.host_state (host_key, robots, crawl_delay_s, min_delay_ms, adaptive_delay_ms, next_allowed_at, retry_after_until,
    consecutive_failures, paused_until, pause_reason, pause_challenge_type, updated_at)
VALUES ('www.olx.uz', '{"https://www.olx.uz": {}}', 5, 2000, 4000, '2026-12-01Z', '2026-12-01Z', 1, '2026-12-02Z', 'challenge', 'captcha', '2026-12-01Z');

INSERT INTO scfd.host_lane (host_key, lane, consecutive_failures, last_challenge_type, paused_until, recovered_at, updated_at)
VALUES ('www.olx.uz', 'static', 1, 'captcha', '2026-12-02Z', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.fetch_validators (url, etag, last_modified, content_type, body, updated_at)
VALUES ('https://www.olx.uz/', '"v1"', '2026-12-01Z', 'text/html', '\x3c68', '2026-12-01Z');

INSERT INTO scfd.pipelines (id, content_source_id, scope_key, target_key, plan, name, scope, limits, step_overrides, ai_mode_type, is_pinned,
    status, state_since, pause_reason_type, auto_off_after, failures_since, auto_off_at, auto_off_failures, auto_off_reason, auto_off_run_id,
    created_at, created_by)
VALUES ('08000000-0000-7000-8000-000000000001', '04000000-0000-7000-8000-000000000002', 'flats', 'flats', '{"key": "flats"}', 'Flats',
        '{"url": "https://www.olx.uz/flats/"}', '{}', '{}', 'gaps', true, 'active', '2026-12-01Z', NULL, 3, '2026-12-01Z', NULL, NULL, NULL, NULL,
        '2026-12-01Z', 'operator'),
       ('08000000-0000-7000-8000-000000000002', '04000000-0000-7000-8000-000000000001', '*', NULL, NULL, 'Posters',
        '{}', '{}', '{}', 'off', false, 'paused', '2026-12-01Z', 'operator', 5, '2026-12-01Z', '2026-12-02Z', 5, 'refused',
        '13000000-0000-7000-8000-000000000001', '2026-12-01Z', 'operator');

INSERT INTO scfd.schedules (id, pipeline_id, type, mode_type, every_interval, max_interval, cron, time_zone, window_start, window_end,
    stage_options, is_enabled, turned_off_at, next_due_at, last_queued_at, created_at)
VALUES ('09000000-0000-7000-8000-000000000001', '08000000-0000-7000-8000-000000000001', 'capture', 'adaptive', '1 hour', '1 day', NULL,
        'Asia/Tashkent', '08:00', '22:00', '{"batchSize": 4}', true, NULL, '2026-12-02Z', '2026-12-01Z', '2026-12-01Z'),
       ('09000000-0000-7000-8000-000000000002', '08000000-0000-7000-8000-000000000002', 'refresh', 'cron', NULL, NULL, '0 * * * *',
        'Asia/Tashkent', NULL, NULL, NULL, false, '2026-12-01Z', NULL, NULL, '2026-12-01Z');

INSERT INTO scfd.posts (id, kind, base, field_prov, revision, status, state_since, dedup_state, merged_into, relist_count,
    published_at, first_seen_at, last_updated_at, purged_at)
VALUES ('10000000-0000-7000-8000-000000000001', 'listing',
        '{"title": "Уютный дом", "text": "дом у парка", "language": {"code": "ru"}, "postedAt": {"value": "2026-12-01"}, "media": [], "extras": {"listing": {"schema": "wod.listing.v1", "property": {"type": "house"}, "offers": [{"transactionType": "sale"}]}}}',
        '{"title": "11000000-0000-7000-8000-000000000001"}', 2, 'live', '2026-12-01Z', 'settled', NULL, 1,
        '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', NULL),
       ('10000000-0000-7000-8000-000000000002', 'listing', '{"title": "A copy of the house"}', '{}', 1, 'live', '2026-12-01Z', 'pending',
        '10000000-0000-7000-8000-000000000001', 0, NULL, '2026-12-01Z', '2026-12-01Z', NULL),
       ('10000000-0000-7000-8000-000000000003', 'event', '{"title": "Book Fair"}', '{}', 1, 'gone', '2026-12-01Z', 'settled', NULL, 0,
        '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-02Z');

INSERT INTO scfd.post_links (id, post_id, content_source_id, external_key, url, url_key, origin_key, role_type, locale, check_capability,
    status, state_since, relist_count, latest_capture_id, latest_captured_at, latest_content_hash, first_seen_at, last_updated_at, gone_at,
    retired_at, retired_reason)
VALUES ('11000000-0000-7000-8000-000000000001', '10000000-0000-7000-8000-000000000001', '04000000-0000-7000-8000-000000000002', 'ad-1',
        'https://www.olx.uz/d/ad-1', decode(repeat('05', 16), 'hex'), 'https://www.olx.uz/d/ad-1', 'primary', 'ru', 'full', 'live', '2026-12-01Z', 1,
        '16000000-0000-7000-8000-000000000001', '2026-12-02Z', decode(repeat('06', 32), 'hex'), '2026-12-01Z', '2026-12-01Z', NULL, NULL, NULL),
       ('11000000-0000-7000-8000-000000000002', '10000000-0000-7000-8000-000000000002', '04000000-0000-7000-8000-000000000001', 'post-2',
        'https://www.afisha.uz/post-2', decode(repeat('07', 16), 'hex'), NULL, 'copy', NULL, 'weak', 'gone', '2026-12-01Z', 0,
        NULL, NULL, NULL, '2026-12-01Z', '2026-12-01Z', '2026-12-02Z', '2026-12-02Z', 'moved');

INSERT INTO scfd.post_link_pipelines (link_id, pipeline_id, is_imported, first_seen_at)
VALUES ('11000000-0000-7000-8000-000000000001', '08000000-0000-7000-8000-000000000001', true, '2026-12-01Z');

INSERT INTO scfd.post_texts (post_id, locale, link_id, title, body, match_text, text_norm_hash, num_sig, updated_at)
VALUES ('10000000-0000-7000-8000-000000000001', 'ru', '11000000-0000-7000-8000-000000000001', 'Уютный дом', 'дом у парка', 'uyutnyy dom',
        decode(repeat('01', 16), 'hex'), decode(repeat('02', 16), 'hex'), '2026-12-01Z');

INSERT INTO scfd.post_revisions (post_id, revision, updated_fields, content_hash, prices_hash, at)
VALUES ('10000000-0000-7000-8000-000000000001', 2, '{title}', decode(repeat('03', 32), 'hex'), decode(repeat('04', 32), 'hex'), '2026-12-01Z');

INSERT INTO scfd.post_duplicates (link_id, reference_link_id, match, similarity, matched_at)
VALUES ('11000000-0000-7000-8000-000000000002', '11000000-0000-7000-8000-000000000001', 'similar', 0.9, '2026-12-01Z');

INSERT INTO scfd.post_merges (id, survivor_id, loser_id, link_ids, created_at, undone_at)
VALUES ('12000000-0000-7000-8000-000000000001', '10000000-0000-7000-8000-000000000001', '10000000-0000-7000-8000-000000000002',
        '{11000000-0000-7000-8000-000000000002}', '2026-12-01Z', '2026-12-02Z');

INSERT INTO scfd.post_keep_apart (left_post_id, right_post_id, created_at)
VALUES ('10000000-0000-7000-8000-000000000001', '10000000-0000-7000-8000-000000000003', '2026-12-01Z');

INSERT INTO scfd.runs (id, pipeline_id, schedule_id, type, trigger_type, scheduled_for, frozen, revision, status, stage, steps, message,
    message_key, message_args, errors, completion_reason_type, fetch_outcome_type, is_cancellation_requested, lease_owner, lease_until,
    discovered, captured, unchanged, skipped, failed, gone, new_posts, pages, requests, bytes, cost_usd_est, queued_at, started_at, finished_at)
VALUES ('13000000-0000-7000-8000-000000000001', '08000000-0000-7000-8000-000000000001', '09000000-0000-7000-8000-000000000001', 'capture',
        'schedule', '2026-12-01Z', '{"batchSize": 4}', 2, 'completed', 'detail', '[]', 'done',
        'runs.done', '{"count": 3}', '[]', 'exhausted', 'ok', false, 'worker-1', '2026-12-01Z', 3, 2, 1, 0, 0, 0,
        2, 1, 4, 2048, 0.01, '2026-12-01Z', '2026-12-01Z', '2026-12-01Z'),
       ('13000000-0000-7000-8000-000000000002', '08000000-0000-7000-8000-000000000001', NULL, 'refresh',
        'manual', '2026-12-01Z', '{}', 1, 'queued', NULL, '[]', NULL, NULL, NULL, '[]', NULL, NULL, false, NULL,
        NULL, 0, 0, 0, 0, 0, 0, NULL, 0, 0, 0, 0, '2026-12-01Z', NULL, NULL);

-- The first item was queued for a listing; the second records none.
INSERT INTO scfd.work_item (id, run_id, pipeline_id, step, target, section_url, payload, plan_ref, host_key, lane, route, priority, state,
    attempts, outcome, last_error, lease_owner, lease_until, due_at, not_before, created_at, finished_at)
VALUES ('14000000-0000-7000-8000-000000000001', '13000000-0000-7000-8000-000000000001', '08000000-0000-7000-8000-000000000001', 'detail',
        'https://www.olx.uz/d/ad-1', 'https://www.olx.uz/flats/', '{}', '{}', 'www.olx.uz', 'static', 'static', 3, 'done', 1, 'ok', 'none',
        'worker-1', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z'),
       ('14000000-0000-7000-8000-000000000002', '13000000-0000-7000-8000-000000000002', '08000000-0000-7000-8000-000000000001', 'detail',
        'https://www.olx.uz/d/ad-2', NULL, NULL, '{}', 'www.olx.uz', 'default', NULL, 3, 'queued', 0, NULL, NULL,
        NULL, NULL, '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', NULL);

INSERT INTO scfd.step_attempts (work_item_id, attempt, run_id, operations, outcome, http_status, message, message_key, message_args,
    discovered, observed_category_path, started_at, finished_at, retry_at)
VALUES ('14000000-0000-7000-8000-000000000001', 1, '13000000-0000-7000-8000-000000000001', '[]', 'ok', 200, 'read', 'steps.read',
        '{"count": 3}', 1, 'real-estate/flats', '2026-12-01Z', '2026-12-01Z', '2026-12-02Z');

INSERT INTO scfd.catalog_pages (pipeline_id, target_key, entry_url, target, payload, queued_at, completed_at)
VALUES ('08000000-0000-7000-8000-000000000001', 'flats', 'https://www.olx.uz/flats/', 'https://www.olx.uz/flats/?page=2', '{}',
        '2026-12-01Z', '2026-12-02Z');

INSERT INTO scfd.discoveries (id, content_source_id, external_key, link_id, url, title, native_fields, revision, detail_state, detail_attempts,
    next_detail_at, reserved_run_id, refused_at, published_at, source_modified_at, first_seen_at, last_seen_at)
VALUES ('15000000-0000-7000-8000-000000000001', '04000000-0000-7000-8000-000000000002', 'ad-1', '11000000-0000-7000-8000-000000000001',
        'https://www.olx.uz/d/ad-1', 'Уютный дом', '{}', 1, 'captured', 1, '2026-12-02Z', '13000000-0000-7000-8000-000000000001',
        '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.discovery_scopes (pipeline_id, discovery_id, catalog_url, section_url, first_seen_at, last_seen_at)
VALUES ('08000000-0000-7000-8000-000000000001', '15000000-0000-7000-8000-000000000001', 'https://www.olx.uz/flats/',
        'https://www.olx.uz/flats/', '2026-12-01Z', '2026-12-01Z');

-- One capture in a month partition and one in the default.
SELECT scfd.ensure_capture_partitions(1, '2026-12-01Z');

INSERT INTO scfd.captures (id, captured_at, content_source_id, link_id, run_id, request_url, final_url, route, provider, http_status, outcome,
    content_type, raw_hash, content_hash, body_inline, body_bytes, warnings, retention_class, expires_at, scrubbed_at, scrub_reason)
VALUES ('16000000-0000-7000-8000-000000000001', '2026-12-02Z', '04000000-0000-7000-8000-000000000002', '11000000-0000-7000-8000-000000000001',
        '13000000-0000-7000-8000-000000000001', 'https://www.olx.uz/d/ad-1', 'https://www.olx.uz/d/ad-1', 'static', 'direct', 200, 'ok',
        'text/html', decode(repeat('08', 32), 'hex'), decode(repeat('06', 32), 'hex'), '\x3c68', 2, '[]', 'standard', '2027-01-31Z', NULL, NULL),
       ('16000000-0000-7000-8000-000000000002', '2025-01-01Z', '04000000-0000-7000-8000-000000000002', '11000000-0000-7000-8000-000000000001',
        NULL, 'https://www.olx.uz/d/ad-1', 'https://www.olx.uz/d/ad-1', NULL, NULL, 200, 'ok',
        'text/html', decode(repeat('09', 32), 'hex'), decode(repeat('0a', 32), 'hex'), NULL, 2, '[]', 'standard', '2025-03-02Z', '2025-03-03Z', 'expired');

INSERT INTO scfd.link_readings (link_id, capture_id, captured_at, extractor_version, locale, title, body, fields, tier_map, contacts, updated_at)
VALUES ('11000000-0000-7000-8000-000000000001', '16000000-0000-7000-8000-000000000001', '2026-12-02Z', '1', 'ru', 'Уютный дом', 'дом у парка',
        '{}', '{}', '[]', '2026-12-02Z');

INSERT INTO scfd.processing_results (capture_id, processor, link_id, run_id, result, next_ready_at, processed_at)
VALUES ('16000000-0000-7000-8000-000000000001', 'saved-reading', '11000000-0000-7000-8000-000000000001', '13000000-0000-7000-8000-000000000001',
        '{}', '2026-12-02Z', '2026-12-02Z');

INSERT INTO scfd.link_schedule (link_id, is_due, next_check_at, last_checked_at, last_outcome, check_count, fail_count, consecutive_missing,
    last_seen_at, last_read_at)
VALUES ('11000000-0000-7000-8000-000000000001', true, '2026-12-03Z', '2026-12-02Z', 'ok', 1, 0, 0, '2026-12-02Z', '2026-12-02Z');

INSERT INTO scfd.link_check_log (id, link_id, run_id, work_item_id, method, outcome, http_status, evidence, checked_at)
VALUES ('17000000-0000-7000-8000-000000000001', '11000000-0000-7000-8000-000000000001', '13000000-0000-7000-8000-000000000001',
        '14000000-0000-7000-8000-000000000001', 'direct_fetch', 'ok', 200, '{}', '2026-12-02Z');

INSERT INTO scfd.link_events (id, link_id, run_id, from_state, to_state, reason, actor, evidence, at)
VALUES ('18000000-0000-7000-8000-000000000001', '11000000-0000-7000-8000-000000000002', '13000000-0000-7000-8000-000000000001', 'live', 'gone',
        'direct_404', 'check', '{}', '2026-12-02Z');

INSERT INTO scfd.search_snapshots (id, tenant_id, request_hash, criteria, method, page_size, is_candidate_limit_reached, reusable_until, expires_at)
VALUES ('19000000-0000-7000-8000-000000000001', '01000000-0000-7000-8000-000000000001', decode(repeat('0b', 32), 'hex'), '{}', '{}', 10, false,
        '2026-12-02Z', '2026-12-03Z');

INSERT INTO scfd.search_matches (search_id, position, post_id, link_id, revision, closeness)
VALUES ('19000000-0000-7000-8000-000000000001', 1, '10000000-0000-7000-8000-000000000001', '11000000-0000-7000-8000-000000000001', 2, 0.5);

INSERT INTO scfd.taxonomy_nodes (key, parent_key, tier, label, is_extension)
VALUES ('attractions/bazaars-of-ours', 'attractions', 2, 'Bazaars of ours', true);

INSERT INTO scfd.taxonomy_node_labels (node_key, language, label)
VALUES ('attractions/bazaars-of-ours', 'ru', 'Наши базары');

INSERT INTO scfd.processing_runs (id, scope, use_cases, post_ids, content_source_ids, since, prompt_before, counts, requested_by, created_at)
VALUES ('1a000000-0000-7000-8000-000000000001', 'posts', '{post-tags}', '{10000000-0000-7000-8000-000000000001}',
        '{04000000-0000-7000-8000-000000000002}', '2026-12-01Z', 2, '{}', 'operator', '2026-12-02Z');

INSERT INTO scfd.post_work (post_id, kind, content_hash, run_id, is_explicit, attempts, last_error, lease_owner, lease_until, not_before, queued_at)
VALUES ('10000000-0000-7000-8000-000000000001', 'post-tags', decode(repeat('03', 32), 'hex'), '1a000000-0000-7000-8000-000000000001', true, 1,
        'timeout', 'worker-1', '2026-12-02Z', '2026-12-02Z', '2026-12-02Z');

INSERT INTO scfd.post_tags (post_id, content_hash, revision, status, subject_type, timeframe_type, domains, topics, language, title_en, about,
    items, confidence, flags, error, inference_id, model, prompt_version, prompt_hash, created_at)
VALUES ('10000000-0000-7000-8000-000000000001', decode(repeat('03', 32), 'hex'), 2, 'done', 'listing', 'ongoing', '[]', '{houses}', 'ru',
        'A cosy house', 'A house for sale.', 1, 0.9, '[]', 'none', '1a000000-0000-7000-8000-0000000000f1', 'example/model', 1, 'p1', '2026-12-02Z');

INSERT INTO scfd.post_extractions (post_id, content_hash, use_case, revision, status, role, answer, flags, error, attempts, inference_id, model,
    prompt_version, prompt_hash, created_at, updated_at)
VALUES ('10000000-0000-7000-8000-000000000001', decode(repeat('03', 32), 'hex'), 'extract-listing', 2, 'done', 'announcement', '{}', '[]',
        'none', 1, '1a000000-0000-7000-8000-0000000000f2', 'example/model', 1, 'p1', '2026-12-02Z', '2026-12-02Z');

INSERT INTO scfd.subjects (id, subject_type, name, name_key, aliases, alias_keys, primary_domain, facts, status, cadence_type,
    cadence_confidence, merged_into, first_seen_at, last_seen_at, created_at, updated_at)
VALUES ('1b000000-0000-7000-8000-000000000001', 'event', 'Book Fair', 'book fair', '{Kitob}', '{kitob}', 'books-and-literature', '{}', 'active',
        'annual', 0.8, NULL, '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z'),
       ('1b000000-0000-7000-8000-000000000002', 'listing', 'House by the park', 'house park', '{}', '{}', NULL, '{}', 'active',
        'unknown', 0, NULL, '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z'),
       ('1b000000-0000-7000-8000-000000000003', 'listing', 'The same house', 'house same', '{}', '{}', NULL, '{}', 'sold',
        'unknown', 0, '1b000000-0000-7000-8000-000000000002', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.subject_occurrences (id, subject_id, label, starts, ends, precision_level, certainty_type, is_predicted, status, place, history,
    created_at, updated_at)
VALUES ('1c000000-0000-7000-8000-000000000001', '1b000000-0000-7000-8000-000000000001', '2026', '2026-10-01', '2026-10-05', 'day', 'stated',
        false, 'scheduled', '{}', '[]', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.subject_relations (post_id, subject_id, occurrence_id, role_type, updates, offer, confidence, content_hash, use_case,
    created_at, updated_at)
VALUES ('10000000-0000-7000-8000-000000000003', '1b000000-0000-7000-8000-000000000001', '1c000000-0000-7000-8000-000000000001', 'announcement',
        '{}', NULL, 0.9, decode(repeat('0c', 32), 'hex'), 'extract-event', '2026-12-01Z', '2026-12-01Z'),
       ('10000000-0000-7000-8000-000000000001', '1b000000-0000-7000-8000-000000000002', NULL, 'update', '{price}',
        '{"contentSourceId": "04000000-0000-7000-8000-000000000002", "externalKey": "ad-1"}', 0.8, decode(repeat('03', 32), 'hex'),
        'extract-listing', '2026-12-01Z', '2026-12-01Z');

INSERT INTO scfd.subject_keep_apart (left_subject_id, right_subject_id, created_at)
VALUES ('1b000000-0000-7000-8000-000000000001', '1b000000-0000-7000-8000-000000000002', '2026-12-01Z');

INSERT INTO scfd.subject_flags (post_id, content_hash, use_case, field, reason, candidate_id, confidence, created_at, resolved_at)
VALUES ('10000000-0000-7000-8000-000000000001', decode(repeat('03', 32), 'hex'), 'extract-listing', 'match', 'weak',
        '1b000000-0000-7000-8000-000000000002', 0.4, '2026-12-01Z', '2026-12-02Z');

INSERT INTO scfd.subject_events (event_id, type, subject_id, subject_type, domain, occurrence_id, post_id, payload, occurred_at)
VALUES ('1c000000-0000-7000-8000-0000000000f1', 'occurrence.added', '1b000000-0000-7000-8000-000000000001', 'event', 'books-and-literature',
        '1c000000-0000-7000-8000-000000000001', '10000000-0000-7000-8000-000000000003', '{}', '2026-12-01Z');

INSERT INTO scfd.subscriptions (id, tenant_id, type, name, pipeline_id, selector, selector_version, filter_key, rules, schema, is_ai_wanted,
    max_staleness, backfill_mode_type, backfill_since, mode_type, webhook_url, webhook_secret, context, status, endpoint_state, created_at, last_read_at)
VALUES ('1d000000-0000-7000-8000-000000000001', '01000000-0000-7000-8000-000000000001', 'channel', 'flats',
        '08000000-0000-7000-8000-000000000001', NULL, NULL, 'flats-only', '[]', 'wod.post.v1', true, '1 hour', 'since', '2026-11-01Z', 'both',
        'https://example.org/hook', 'not-a-secret', '{}', 'active', 'healthy', '2026-12-01Z', '2026-12-02Z'),
       ('1d000000-0000-7000-8000-000000000002', '01000000-0000-7000-8000-000000000001', 'selector', 'houses',
        NULL, '{"tags": ["type:house"]}', 1, NULL, '[]', NULL, false, NULL, 'live', NULL, 'pull',
        NULL, NULL, '{}', 'active', 'healthy', '2026-12-01Z', NULL);

INSERT INTO scfd.subscription_selectors (subscription_id, version, selector, window_since, counts, updated_by, created_at)
VALUES ('1d000000-0000-7000-8000-000000000002', 1, '{"tags": ["type:house"]}', '2026-11-01Z', '{}', 'operator', '2026-12-01Z');

INSERT INTO scfd.subscription_event (subscription_id, event_id, item_id, type, reason, post_id, post_key, revision, link_id, capture_id, run_id,
    payload, matched, delivery_state, attempts, next_attempt_at, last_status, last_error, occurred_at, delivered_at)
VALUES ('1d000000-0000-7000-8000-000000000001', '1d000000-0000-7000-8000-0000000000f1', 'item-1', 'post.new', 'ingest',
        '10000000-0000-7000-8000-000000000001', 'ad-1', 2, '11000000-0000-7000-8000-000000000001', '16000000-0000-7000-8000-000000000001',
        '13000000-0000-7000-8000-000000000001', '{}', '{}', 'retrying', 1, '2026-12-02Z', 500, 'unavailable', '2026-12-01Z', '2026-12-02Z');

INSERT INTO scfd.resource_usage (id, at, resource, units, usd_estimated, source, tenant_id, pipeline_id, run_id, work_item_id, host_key, lane)
VALUES ('1e000000-0000-7000-8000-000000000001', '2026-12-01Z', 'requests', 4, 0.001, 'estimate', '01000000-0000-7000-8000-000000000001',
        '08000000-0000-7000-8000-000000000001', '13000000-0000-7000-8000-000000000001', '14000000-0000-7000-8000-000000000001',
        'www.olx.uz', 'static');
