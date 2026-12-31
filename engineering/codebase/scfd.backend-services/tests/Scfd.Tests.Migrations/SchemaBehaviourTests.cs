using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

namespace Scfd.Tests.Migrations;

/// <summary>What the final schema refuses, fills in and writes by itself, over one filled database.</summary>
/// <remarks>Each test runs in a transaction that is rolled back.</remarks>
public sealed class SchemaBehaviourTests(SchemaBehaviourTests.SeededDatabase seeded)
    : IClassFixture<SchemaBehaviourTests.SeededDatabase>, IAsyncLifetime
{
    private const string Unused = "ff000000-0000-7000-8000-000000000001";
    private const string FlatsSource = "04000000-0000-7000-8000-000000000002";
    private const string PosterSource = "04000000-0000-7000-8000-000000000001";
    private const string HousePost = "10000000-0000-7000-8000-000000000001";
    private const string FairPost = "10000000-0000-7000-8000-000000000003";

    /// <summary>Gets writes the schema refuses, each by the constraint, column or error code that refuses it.</summary>
    public static TheoryData<string, string> Refused => new()
    {
        // Publishers.
        { "ck_content_publishers_name", "UPDATE scfd.content_publishers SET name = '   ' WHERE key = 'afisha'" },
        { "ck_content_publishers_description", "UPDATE scfd.content_publishers SET description = ' ' WHERE key = 'afisha'" },
        { "ck_content_publishers_key", "UPDATE scfd.content_publishers SET key = 'The-Olx' WHERE key = 'olx'" },
        { "ux_content_publishers_name", "UPDATE scfd.content_publishers SET name = 'AFISHA' WHERE key = 'olx'" },
        { "ux_content_publishers_key", "UPDATE scfd.content_publishers SET key = 'afisha' WHERE key = 'olx'" },
        // A publisher's texts in other languages: one per language, named by form, within the publisher's own limits.
        { "pk_content_publisher_texts", "UPDATE scfd.content_publisher_texts SET language = 'uz'" },
        { "ck_content_publisher_texts_language", "UPDATE scfd.content_publisher_texts SET language = 'russian' WHERE language = 'ru'" },
        { "ck_content_publisher_texts_language", "UPDATE scfd.content_publisher_texts SET language = 'uz-cyrl' WHERE language = 'uz'" },
        { "ck_content_publisher_texts_description", "UPDATE scfd.content_publisher_texts SET description = ' '" },
        { "fk_content_publisher_texts_content_publisher", $"UPDATE scfd.content_publisher_texts SET content_publisher_id = '{Unused}'" },
        { "22001", "UPDATE scfd.content_publisher_texts SET description = repeat('a', 1001)" },
        // Sources: the publisher each needs, the bounded strings and the native enums.
        { "content_publisher_id", "UPDATE scfd.content_sources SET content_publisher_id = NULL" },
        { "fk_content_sources_content_publisher", "UPDATE scfd.content_sources SET content_publisher_key = 'olx' WHERE key = 'afisha_uz_website'" },
        { "ck_content_sources_name", "UPDATE scfd.content_sources SET name = ''" },
        { "ck_content_sources_key", "UPDATE scfd.content_sources SET key = 'Afisha.uz' WHERE key = 'afisha_uz_website'" },
        { "ux_content_sources_key", "UPDATE scfd.content_sources SET key = 'olx_uz_website' WHERE key = 'afisha_uz_website'" },
        { "ux_content_sources_address", "UPDATE scfd.content_sources SET url = 'https://www.olx.uz/' WHERE key = 'afisha_uz_website'" },
        { "22001", "UPDATE scfd.content_publishers SET key = repeat('a', 65)" },
        { "22001", "UPDATE scfd.content_publishers SET name = repeat('a', 201)" },
        { "22001", "UPDATE scfd.content_publishers SET description = repeat('a', 1001)" },
        { "22001", "UPDATE scfd.content_sources SET key = repeat('a', 65)" },
        { "22001", "UPDATE scfd.content_sources SET content_publisher_key = repeat('a', 65)" },
        { "22001", "UPDATE scfd.content_sources SET name = repeat('a', 201)" },
        { "22001", "UPDATE scfd.content_sources SET url = repeat('a', 2049)" },
        { "22001", "UPDATE scfd.content_source_settings SET catalog_key = repeat('a', 201)" },
        { "22P02", "UPDATE scfd.content_sources SET platform_instance_type = 'myspace'" },
        { "22P02", "UPDATE scfd.content_sources SET read_method = 'scrape'" },
        { "22P02", "UPDATE scfd.content_source_settings SET robots_policy_type = 'sometimes'" },
        { "22P02", "UPDATE scfd.content_source_settings SET status = 'paused'" },
        // Settings: one row per source.
        { "ux_content_source_settings_content_source", Copy("content_source_settings", $$"""{"id": "{{Unused}}"}""") },
        { "fk_content_source_settings_content_source", $"UPDATE scfd.content_source_settings SET content_source_id = '{Unused}' WHERE catalog_key IS NULL" },
        { "fk_content_source_settings_retention", "UPDATE scfd.content_source_settings SET retention_class = 'forever'" },
        { "ck_content_source_settings_model_processing", "UPDATE scfd.content_source_settings SET model_processing_mode_type = 'always'" },
        // Categories: a member once per source, and a route once per source at commit.
        { "ux_content_source_categories_source_external", Copy("content_source_categories", $$"""{"id": "{{Unused}}", "route": "/other/"}""") },
        { "ux_content_source_categories_source_route",
            Copy("content_source_categories", $$"""{"id": "{{Unused}}", "external_key": "other"}""") + "; SET CONSTRAINTS ALL IMMEDIATE" },
        { "fk_content_source_categories_content_source", "UPDATE scfd.content_source_categories SET content_source_key = 'afisha_uz_website'" },
        // Pipelines and their schedules.
        { "ux_pipelines_identity", Copy("pipelines", $$"""{"id": "{{Unused}}", "target_key": null, "plan": null}""") },
        { "ux_pipelines_content_source_target", Copy("pipelines", $$"""{"id": "{{Unused}}", "scope_key": "other"}""") },
        { "ck_pipelines_target", "UPDATE scfd.pipelines SET target_key = 'Flats' WHERE scope_key = 'flats'" },
        { "ck_pipelines_target", "UPDATE scfd.pipelines SET plan = NULL WHERE scope_key = 'flats'" },
        { "ck_pipelines_auto_off_after", "UPDATE scfd.pipelines SET auto_off_after = 1001" },
        { "ck_pipelines_auto_off_after", "UPDATE scfd.pipelines SET auto_off_after = -1" },
        { "ck_pipelines_pause", "UPDATE scfd.pipelines SET status = 'paused' WHERE scope_key = 'flats'" },
        { "ck_pipelines_pause", "UPDATE scfd.pipelines SET pause_reason_type = 'operator' WHERE scope_key = 'flats'" },
        { "ck_pipelines_status", "UPDATE scfd.pipelines SET status = 'deleted' WHERE scope_key = 'flats'" },
        { "ck_pipelines_ai", "UPDATE scfd.pipelines SET ai_mode_type = 'max'" },
        { "ux_schedules_type", Copy("schedules", $$"""{"id": "{{Unused}}"}""") },
        { "ck_schedules_mode", "UPDATE scfd.schedules SET every_interval = NULL WHERE mode_type = 'adaptive'" },
        { "ck_schedules_window", "UPDATE scfd.schedules SET window_end = NULL WHERE mode_type = 'adaptive'" },
        // Subscriptions.
        { "ck_subscriptions_selector", "UPDATE scfd.subscriptions SET selector_version = NULL WHERE type = 'selector'" },
        { "ck_subscriptions_selector_object", "UPDATE scfd.subscriptions SET selector = '[]' WHERE type = 'selector'" },
        { "ck_subscriptions_channel", "UPDATE scfd.subscriptions SET pipeline_id = NULL WHERE type = 'channel'" },
        { "ck_subscriptions_name", "UPDATE scfd.subscriptions SET name = 'Flats' WHERE type = 'channel'" },
        { "ux_subscriptions_tenant_name", "UPDATE scfd.subscriptions SET name = 'houses' WHERE type = 'channel'" },
        { "ck_subscription_event_matched", "UPDATE scfd.subscription_event SET matched = '[]'" },
        // Subjects and their change feed.
        { "ck_subjects_type", "UPDATE scfd.subjects SET subject_type = 'place'" },
        { "ck_subjects_cadence", "UPDATE scfd.subjects SET cadence_type = 'weekly'" },
        { "ck_subjects_merge", "UPDATE scfd.subjects SET merged_into = id" },
        { "ck_subject_occurrences_certainty", "UPDATE scfd.subject_occurrences SET certainty_type = 'guessed'" },
        { "ck_subject_occurrences_is_predicted", "UPDATE scfd.subject_occurrences SET is_predicted = true" },
        { "ck_subject_relations_role", "UPDATE scfd.subject_relations SET role_type = 'rumour' WHERE updates = '{}'" },
        { "ck_subject_keep_apart_order", "UPDATE scfd.subject_keep_apart SET right_subject_id = left_subject_id" },
        { "ck_subject_events_type", "UPDATE scfd.subject_events SET type = 'post.new'" },
        { "fk_subject_events_subject", $"UPDATE scfd.subject_events SET subject_id = '{Unused}'" },
        // Post processing: one answer per post and content, and the taxonomy it tags against.
        { "pk_post_tags", Copy("post_tags", "{}") },
        { "ck_post_tags_subject_type", "UPDATE scfd.post_tags SET subject_type = 'person'" },
        { "pk_post_extractions", Copy("post_extractions", "{}") },
        { "ck_post_extractions_use_case", "UPDATE scfd.post_extractions SET use_case = 'extract-price'" },
        { "ck_post_extractions_role", "UPDATE scfd.post_extractions SET role = 'rumour'" },
        { "ck_post_work_kind", "UPDATE scfd.post_work SET kind = 'translate'" },
        { "ck_processing_runs_scope", "UPDATE scfd.processing_runs SET scope = 'week'" },
        { "ck_processing_runs_use_cases", "UPDATE scfd.processing_runs SET use_cases = '{}'" },
        { "ck_processing_runs_use_cases", "UPDATE scfd.processing_runs SET use_cases = '{translate}'" },
        { "ck_taxonomy_nodes_parent", "INSERT INTO scfd.taxonomy_nodes (key, parent_key, tier, label, is_extension) VALUES ('textiles', 'style-fashion', 2, 'Textiles', true)" },
        { "pk_taxonomy_node_labels", "UPDATE scfd.taxonomy_node_labels SET language = 'uz' WHERE node_key = 'pets'" },
        { "ck_taxonomy_node_labels_language", "UPDATE scfd.taxonomy_node_labels SET language = 'RU' WHERE language = 'ru'" },
        { "ck_taxonomy_node_labels_label", "UPDATE scfd.taxonomy_node_labels SET label = '' WHERE node_key = 'pets'" },
        { "fk_taxonomy_node_labels_node", "INSERT INTO scfd.taxonomy_node_labels (node_key, language, label) VALUES ('textiles', 'ru', 'Ткани')" },
        // Catalog entries and source images.
        { "ck_catalog_sources_key", "UPDATE scfd.catalog_sources SET key = ''" },
        { "ck_catalog_sources_updated_by", "UPDATE scfd.catalog_sources SET updated_by = repeat('a', 201)" },
        { "ck_source_assets_kind", "UPDATE scfd.source_assets SET kind = 'video'" },
        { "ck_source_assets_bytes", "UPDATE scfd.source_assets SET bytes = -1" },
        { "ux_source_assets_favicon", "UPDATE scfd.source_assets SET kind = 'favicon' WHERE kind = 'image'" },
    };

    /// <summary>Gets writes the schema takes, beside the refusals they stand next to.</summary>
    public static TheoryData<string, string> Taken => new()
    {
        { "one sync may swap two routes", """
            UPDATE scfd.content_source_categories SET route = CASE external_key WHEN 'transport' THEN '/flats/' ELSE '/transport/' END;
            SET CONSTRAINTS ALL IMMEDIATE
            """ },
        { "another source has its own members and routes",
            Copy("content_source_categories", $$"""{"id": "{{Unused}}", "content_source_id": "{{PosterSource}}", "content_source_key": "afisha_uz_website"}""") },
        { "an archived subscription frees its name", """
            UPDATE scfd.subscriptions SET status = 'archived' WHERE type = 'selector';
            UPDATE scfd.subscriptions SET name = 'houses' WHERE type = 'channel'
            """ },
        { "a tag answer may be unsure", "UPDATE scfd.post_tags SET subject_type = 'unsure'" },
        { "extraction and subject work queue beside tagging", """
            UPDATE scfd.post_work SET kind = 'extract-event';
            UPDATE scfd.post_work SET kind = 'extract-listing';
            UPDATE scfd.post_work SET kind = 'subject-resolve'
            """ },
        { "a text may name a script of its language", """
            INSERT INTO scfd.content_publisher_texts (content_publisher_id, language, description)
                SELECT id, 'uz-Cyrl', 'Нашриёт.' FROM scfd.content_publishers WHERE key = 'afisha';
            INSERT INTO scfd.taxonomy_node_labels (node_key, language, label) VALUES ('pets', 'uz-Cyrl', 'Уй ҳайвонлари')
            """ },
        { "a node of our own goes under its parent",
            "INSERT INTO scfd.taxonomy_nodes (key, parent_key, tier, label, is_extension) VALUES ('style-fashion/textiles', 'style-fashion', 2, 'Textiles', true)" },
    };

    /// <summary>Gets rows given their required columns alone, each with what the schema filled in.</summary>
    public static TheoryData<string, string> Defaults => new()
    {
        { "active|f", "tenants (id, slug, name, created_at) VALUES (gen_random_uuid(), 'b', 'B', now()) RETURNING concat_ws('|', status, is_platform_credentials_allowed)" },
        { "t", "catalog_sources (key, is_turned_on, updated_by) VALUES ('example.b', true, 'operator') RETURNING concat_ws('|', updated_at = now())" },
        { "{}|2000|2000|0|t", "host_state (host_key) VALUES ('b.example') RETURNING concat_ws('|', robots, min_delay_ms, adaptive_delay_ms, consecutive_failures, next_allowed_at = now())" },
        { "{}|{}|{}|off|f", $"pipelines (id, content_source_id, scope_key, status, state_since, created_at) VALUES ('{Unused}', '{PosterSource}', 'b', 'proposed', now(), now()) RETURNING concat_ws('|', scope, limits, step_overrides, ai_mode_type, is_pinned)" },
        { "Asia/Tashkent|t", "schedules (id, pipeline_id, type, mode_type, created_at) VALUES (gen_random_uuid(), '08000000-0000-7000-8000-000000000001', 'check', 'manual', now()) RETURNING concat_ws('|', time_zone, is_enabled)" },
        { "{}|{}|1|live|pending|0", "posts (id, kind, state_since, first_seen_at, last_updated_at) VALUES (gen_random_uuid(), 'listing', now(), now(), now()) RETURNING concat_ws('|', base, field_prov, revision, status, dedup_state, relist_count)" },
        { "primary|full|live|0", $"post_links (id, post_id, content_source_id, external_key, url, url_key, state_since, first_seen_at, last_updated_at) VALUES (gen_random_uuid(), '{HousePost}', '{FlatsSource}', 'b', 'u', decode(repeat('0d', 16), 'hex'), now(), now(), now()) RETURNING concat_ws('|', role_type, check_capability, status, relist_count)" },
        { "{}|1|queued|[]|[]|f|0|0.0000", "runs (id, pipeline_id, type, trigger_type, scheduled_for, queued_at) VALUES (gen_random_uuid(), '08000000-0000-7000-8000-000000000002', 'capture', 'manual', now(), now()) RETURNING concat_ws('|', frozen, revision, status, steps, errors, is_cancellation_requested, discovered + captured + unchanged + skipped + failed + gone + pages + requests + bytes, cost_usd_est)" },
        { "{}|default|3|queued|0", "work_item (id, run_id, pipeline_id, step, target, host_key, due_at, not_before, created_at) VALUES (gen_random_uuid(), '13000000-0000-7000-8000-000000000002', '08000000-0000-7000-8000-000000000001', 'detail', 'b', 'www.olx.uz', now(), now(), now()) RETURNING concat_ws('|', plan_ref, lane, priority, state, attempts)" },
        { "t|0|0|0", "link_schedule (link_id) VALUES ('11000000-0000-7000-8000-000000000002') RETURNING concat_ws('|', is_due, check_count, fail_count, consecutive_missing)" },
        { "[]|f|live|{}|active|healthy", "subscriptions (id, tenant_id, type, mode_type, created_at) VALUES (gen_random_uuid(), '01000000-0000-7000-8000-000000000001', 'tag', 'pull', now()) RETURNING concat_ws('|', rules, is_ai_wanted, backfill_mode_type, context, status, endpoint_state)" },
        { "pending|0|t", "subscription_event (subscription_id, event_id, item_id, type, occurred_at) VALUES ('1d000000-0000-7000-8000-000000000002', gen_random_uuid(), 'item-2', 'post.new', now()) RETURNING concat_ws('|', delivery_state, attempts, tx = pg_current_xact_id())" },
        { "{}|t", "subject_events (event_id, type, subject_id, subject_type, occurred_at) VALUES (gen_random_uuid(), 'subject.updated', '1b000000-0000-7000-8000-000000000001', 'event', now()) RETURNING concat_ws('|', payload, tx = pg_current_xact_id())" },
        { "{}|{}|{}|active|unknown|0.000", "subjects (id, subject_type, name, name_key, first_seen_at, last_seen_at, created_at, updated_at) VALUES (gen_random_uuid(), 'event', 'B', 'b', now(), now(), now(), now()) RETURNING concat_ws('|', aliases, alias_keys, facts, status, cadence_type, cadence_confidence)" },
    };

    private NpgsqlConnection _connection = null!;
    private NpgsqlTransaction _transaction = null!;

    public async Task InitializeAsync()
    {
        _connection = new NpgsqlConnection(seeded.ConnectionString);
        await _connection.OpenAsync();
        _transaction = await _connection.BeginTransactionAsync();
    }

    public async Task DisposeAsync()
    {
        await _transaction.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Write_ShouldBeRefused_WhenItBreaksARuleOfTheStore(string rule, string sql)
    {
        var refusal = (await FluentActions.Awaiting(() => ExecuteAsync(sql)).Should().ThrowAsync<PostgresException>()).Which;

        (refusal.ConstraintName ?? refusal.ColumnName ?? refusal.SqlState).Should().Be(rule, refusal.MessageText);
    }

    [Theory]
    [MemberData(nameof(Taken))]
    public async Task Write_ShouldBeTaken_WhenTheRulesAllowIt(string rule, string sql) =>
        (await ExecuteAsync(sql)).Should().BePositive(rule);

    [Theory]
    [MemberData(nameof(Defaults))]
    public async Task Insert_ShouldTakeTheDefaults_WhenItGivesTheRequiredColumnsAlone(string filled, string insert) =>
        (await ScalarAsync<string>("INSERT INTO scfd." + insert)).Should().Be(filled);

    [Fact]
    public async Task Settings_ShouldStateEveryPolicy_WithNoColumnDefault() =>
        (await ScalarAsync<string>("""
            SELECT string_agg(column_name, ',') FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = 'content_source_settings' AND (column_default IS NOT NULL OR is_nullable = 'YES')
            """)).Should().Be("catalog_key");

    [Fact]
    public async Task Texts_ShouldGoWithTheirOwner_WhenAPublisherAndANodeAreDeleted()
    {
        await ExecuteAsync("""
            INSERT INTO scfd.content_publishers (id, key, name, description, logo_file_id, created_at, updated_at)
            VALUES ('ff000000-0000-7000-8000-000000000001', 'gone', 'Gone', 'A publisher.', gen_random_uuid(), now(), now());
            INSERT INTO scfd.content_publisher_texts VALUES ('ff000000-0000-7000-8000-000000000001', 'ru', 'Издатель.');
            DELETE FROM scfd.content_publishers WHERE key = 'gone';
            DELETE FROM scfd.taxonomy_nodes WHERE key = 'attractions/bazaars-of-ours'
            """);

        (await ScalarAsync<string>("""
            SELECT concat_ws('|',
                (SELECT count(*) FROM scfd.content_publisher_texts WHERE content_publisher_id = 'ff000000-0000-7000-8000-000000000001'),
                (SELECT count(*) FROM scfd.taxonomy_node_labels WHERE node_key = 'attractions/bazaars-of-ours'))
            """)).Should().Be("0|0");
    }

    [Fact]
    public async Task KeyCopies_ShouldFollow_WhenAPublisherAndASourceTakeNewKeys()
    {
        await ExecuteAsync("""
            UPDATE scfd.content_publishers SET key = 'olx_group' WHERE key = 'olx';
            UPDATE scfd.content_sources SET key = 'olx_uz' WHERE key = 'olx_uz_website'
            """);

        (await ScalarAsync<string>($"""
            SELECT string_agg(DISTINCT s.content_publisher_key || ':' || c.content_source_key, ',')
            FROM scfd.content_sources s JOIN scfd.content_source_categories c ON c.content_source_id = s.id WHERE s.id = '{FlatsSource}'
            """)).Should().Be("olx_group:olx_uz");
    }

    [Fact]
    public async Task SearchTerms_ShouldHoldWhatEachSearchablePostIsFoundBy_AndFollowEachWrite()
    {
        const string Rows = """
            SELECT string_agg(right(post_id::text, 2) || ':' || coalesce(title, '-') || ':' || coalesce(listing_type, '-') || ':'
                || coalesce(array_to_string(transaction_types, '+'), '-') || ':' || (terms @@ 'дом'), ',' ORDER BY post_id)
            FROM scfd.post_search_terms WHERE post_id::text LIKE 'aa%'
            """;
        const string Post = "aa000000-0000-7000-8000-0000000000";
        await ExecuteAsync("""
            INSERT INTO scfd.posts (id, kind, status, state_since, first_seen_at, last_updated_at, purged_at, base)
            SELECT CAST('<post>' || n AS uuid), kind, status, now(), now(), now(), CASE WHEN n = 'a5' THEN now() END, CAST(base AS jsonb)
            FROM (VALUES
                ('a1', 'listing', 'live', '{"title": " Уютный Дом ", "extras": {"listing": {"schema": "wod.listing.v1", "property": {"type": "house"},
                    "offers": [{"transactionType": "sale"}, {"transactionType": "rent"}, {"transactionType": "odd"}]}}}'),
                ('a2', 'listing', 'live', '{"title": "Квартира", "text": "рядом дом",
                    "extras": {"source": {"schema": "birbir.ad.v1", "fields": {"propertyType": "apartment", "transactionType": "rent"}}}}'),
                ('a3', 'event', 'live', '{"text": "концерт", "extras": {"listing": {"schema": "other", "property": {"type": "house"}}}}'),
                ('a4', 'listing', 'gone', '{"title": "Ушедший дом"}'),
                ('a5', 'listing', 'live', '{"title": "Стёртый дом"}'),
                ('a6', 'listing', 'live', '{"title": "Слитый дом"}')) seed (n, kind, status, base);
            UPDATE scfd.posts SET merged_into = '<post>a1' WHERE id = '<post>a6';
            """.Replace("<post>", Post));

        // A search returns neither a gone, a purged nor a merged post.
        (await ScalarAsync<string>(Rows)).Should().Be("a1:уютный дом:house:rent+sale:true,a2:квартира:apartment:rent:true,a3:-:-:-:false");

        const string Version = $"SELECT ctid::text FROM scfd.post_search_terms WHERE post_id = '{Post}a1'";
        var version = await ScalarAsync<string>(Version);
        await ExecuteAsync($"UPDATE scfd.posts SET base = jsonb_set(base, '{{media}}', '[]'), status = status, revision = revision + 1 WHERE id = '{Post}a1'");
        (await ScalarAsync<string>(Version)).Should().Be(version, "a write that keeps the words leaves the row alone");

        await ExecuteAsync($$"""
            UPDATE scfd.posts SET status = 'gone' WHERE id = '{{Post}}a1';
            UPDATE scfd.posts SET status = 'live' WHERE id = '{{Post}}a4';
            UPDATE scfd.posts SET merged_into = NULL WHERE id = '{{Post}}a6';
            UPDATE scfd.posts SET kind = 'event', base = jsonb_set(base, '{title}', '"Дом культуры"') WHERE id = '{{Post}}a2';
            DELETE FROM scfd.posts WHERE id = '{{Post}}a3';
            """);
        (await ScalarAsync<string>(Rows)).Should().Be("a2:дом культуры:-:-:true,a4:ушедший дом:-:-:true,a6:слитый дом:-:-:true");

        await ExecuteAsync($"UPDATE scfd.posts SET purged_at = now() WHERE id = '{Post}a4'");
        (await ScalarAsync<string>(Rows)).Should().Be("a2:дом культуры:-:-:true,a6:слитый дом:-:-:true");
    }

    [Fact]
    public async Task SubjectNames_ShouldHoldEveryStoredName_AndFollowEachWrite()
    {
        const string Fair = "bb000000-0000-7000-8000-0000000000a1", Keyless = "bb000000-0000-7000-8000-0000000000a2";
        const string Names = """
            SELECT string_agg(right(subject_id::text, 2) || ':' || is_key || ':' || name, ',' ORDER BY subject_id, is_key, name COLLATE "C")
            FROM scfd.subject_names WHERE subject_id::text LIKE 'bb%'
            """;
        await ExecuteAsync($"""
            INSERT INTO scfd.subjects (id, subject_type, name, name_key, aliases, alias_keys, first_seen_at, last_seen_at, created_at, updated_at) VALUES
                ('{Fair}', 'event', 'Book Fair', 'book fair', ARRAY['Книжная Ярмарка', 'BOOK FAIR'], ARRAY['fair knijnaya'], now(), now(), now(), now()),
                ('{Keyless}', 'listing', '2026', '', ARRAY[]::text[], ARRAY[]::text[], now(), now(), now(), now())
            """);

        (await ScalarAsync<string>(Names)).Should().Be("a1:false:book fair,a1:false:книжная ярмарка,a1:true:book fair,a1:true:fair knijnaya,a2:false:2026");

        const string Versions = $"SELECT string_agg(ctid::text, ',' ORDER BY ctid) FROM scfd.subject_names WHERE subject_id = '{Fair}'";
        var versions = await ScalarAsync<string>(Versions);
        await ExecuteAsync($"UPDATE scfd.subjects SET name = name, status = 'withdrawn', updated_at = now() WHERE id = '{Fair}'");
        (await ScalarAsync<string>(Versions)).Should().Be(versions, "a write that keeps the names leaves their rows alone");

        await ExecuteAsync($"""
            UPDATE scfd.subjects SET aliases = ARRAY['Kitob'], alias_keys = ARRAY['kitob'] WHERE id = '{Fair}';
            DELETE FROM scfd.subjects WHERE id = '{Keyless}';
            """);
        (await ScalarAsync<string>(Names)).Should().Be("a1:false:book fair,a1:false:kitob,a1:true:book fair,a1:true:kitob");
    }

    [Theory]
    [InlineData("posts", "revision = revision + 1", false)]
    [InlineData("posts", "base = jsonb_set(base, '{title}', '\"x\"')", false)]
    [InlineData("posts", "base = jsonb_set(base, '{media}', '[{}]')", true)]
    [InlineData("posts", "status = 'suspect'", true)]
    [InlineData("posts", $"merged_into = '{FairPost}'", true)]
    [InlineData("post_links", "url = 'https://www.olx.uz/d/moved', status = 'suspect'", false)]
    [InlineData("post_links", $"post_id = '{FairPost}'", true)]
    [InlineData("post_links", $"content_source_id = '{PosterSource}'", true)]
    [InlineData("post_links", "first_seen_at = first_seen_at - interval '1 day'", true)]
    [InlineData("post_links", "retired_at = now(), retired_reason = 'moved'", true)]
    public async Task ImageStamp_ShouldNameTheWritingTransaction_OnlyWhenWhatTheImageQueueReadsChanges(
        string table,
        string set,
        bool isStamped)
    {
        // The seeded rows carry the stamp of the transaction that seeded them.
        var id = table == "posts" ? HousePost : "11000000-0000-7000-8000-000000000001";

        (await ScalarAsync<bool>($"UPDATE scfd.{table} SET {set} WHERE id = '{id}' RETURNING images_tx = pg_current_xact_id()")).Should().Be(isStamped);
    }

    [Fact]
    public async Task ImageStamp_ShouldNameTheWritingTransaction_WhenAPostAndALinkArrive()
    {
        (await ScalarAsync<bool>($"""
            INSERT INTO scfd.posts (id, kind, state_since, first_seen_at, last_updated_at)
            VALUES ('{Unused}', 'listing', now(), now(), now()) RETURNING images_tx = pg_current_xact_id()
            """)).Should().BeTrue();
        (await ScalarAsync<bool>($"""
            INSERT INTO scfd.post_links (id, post_id, content_source_id, external_key, url, url_key, state_since, first_seen_at, last_updated_at)
            VALUES (gen_random_uuid(), '{Unused}', '{FlatsSource}', 'b', 'u', decode(repeat('0d', 16), 'hex'), now(), now(), now())
            RETURNING images_tx = pg_current_xact_id()
            """)).Should().BeTrue();
    }

    [Theory]
    [InlineData("2026", false, "2026-01-01")]
    [InlineData("2026", true, "2026-12-31")]
    [InlineData("2026-02", true, "2026-02-28")]
    [InlineData("2026-02-03T10:00", true, "2026-02-03")]
    [InlineData("2026-02-30", false, "")]
    [InlineData("soon", false, "")]
    public async Task SearchDate_ShouldSpanTheWholeStatedPeriod_AndBeNothingWhenNoDate(
        string value,
        bool isUpperBound,
        string day) =>
        (await ScalarAsync<string>($"SELECT concat_ws('|', scfd.search_date_boundary('{value}', {isUpperBound}))")).Should().Be(day);

    [Theory]
    [InlineData("""[{"roleType": "start", "value": "2026-03"}, {"roleType": "end", "value": "2026-05-02"}]""", "2026-03-01 2026-05-02")]
    // Without a start the source states, the occurrences extraction read stand in; an estimated one does not count.
    [InlineData("[]", "2027-01-01 2027-12-31")]
    public async Task SearchEventSpans_ShouldPreferTheDatesTheSourceStated(string sourceDates, string spans)
    {
        const string Extracted = """[{"starts": "2027", "certaintyType": "stated"}, {"starts": "2028-01-01", "certaintyType": "estimated"}]""";

        (await ScalarAsync<string>($"""
            SELECT string_agg(concat_ws(' ', starts, ends), ',' ORDER BY starts) FROM scfd.search_event_spans('{sourceDates}', '{Extracted}')
            """)).Should().Be(spans);
    }

    [Theory]
    [InlineData("ix_posts_last_updated", "(last_updated_at DESC, id DESC) WHERE (merged_into IS NULL)")]
    [InlineData("ix_link_readings_match_key", "(match_key)")]
    [InlineData("ix_subject_names_key", "USING gin (name gin_trgm_ops) WHERE is_key")]
    [InlineData("ix_subject_relations_offer", "(((offer ->> 'contentSourceId'::text)), ((offer ->> 'externalKey'::text))) WHERE (offer IS NOT NULL)")]
    // A claim takes the open queue in this order.
    [InlineData("ix_work_item_open", "(priority DESC, due_at, id) WHERE (state = ANY (ARRAY['queued'::text, 'running'::text]))")]
    [InlineData("ix_runs_pipeline_keyset", "(pipeline_id, queued_at DESC, id DESC)")]
    [InlineData("ix_runs_pipeline_type_keyset", "(pipeline_id, type, queued_at DESC, id DESC)")]
    [InlineData("ix_runs_pipeline_outcome_keyset", "(pipeline_id, queued_at DESC, id DESC) WHERE (fetch_outcome_type IS NOT NULL)")]
    [InlineData("ix_subject_events_cursor", "(tx, id)")]
    [InlineData("ix_subscription_event_cursor", "(subscription_id, tx, id)")]
    public async Task ReadIndex_ShouldHoldTheKeyItsReadTakes(string index, string key) =>
        (await ScalarAsync<string>($"SELECT pg_get_indexdef('scfd.{index}'::regclass)")).Should().EndWith(key);

    [Fact]
    public async Task PostYearIndex_ShouldHoldEveryPost() =>
        // A partial one would let every lookup of surviving posts start from all of them.
        (await ScalarAsync<bool>("""
            SELECT indpred IS NULL AND pg_get_indexdef(indexrelid) LIKE '%postedAt%' FROM pg_index WHERE indexrelid = 'scfd.ix_posts_year'::regclass
            """)).Should().BeTrue();

    [Fact]
    public async Task ReadSections_ShouldAnswerNone_WhenNoListingWasRecorded()
    {
        (await PostgresRunRepository.ReadSectionsAsync(_connection, Guid.Parse("13000000-0000-7000-8000-000000000002"), CancellationToken.None))
            .Should().BeNull();
        (await PostgresRunRepository.ReadSectionsAsync(_connection, Guid.Parse("13000000-0000-7000-8000-000000000001"), CancellationToken.None))
            .Should().ContainSingle("the other run's item names its listing");
    }

    [Fact]
    public async Task ReadListingByLink_ShouldTakeTheListingFromTheOfferIndex_WhenManyOffersStand()
    {
        const int Offers = 3000;
        static string Id(string key) => $"md5('{key}' || i)::uuid";
        // The plan is sent when the statement's portal closes, which a commit does, so this test has a database of its own.
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("listing_plan");
        await using var own = new NpgsqlConnection(database);
        await own.OpenAsync();
        await own.ExecuteAsync(null, $$"""
            INSERT INTO scfd.posts (id, kind, state_since, first_seen_at, last_updated_at)
            SELECT {{Id("post")}}, 'listing', now(), now(), now() FROM generate_series(1, {{Offers}}) i;
            INSERT INTO scfd.subjects (id, subject_type, name, name_key, first_seen_at, last_seen_at, created_at, updated_at)
            SELECT {{Id("subject")}}, 'listing', 'Flat ' || i, 'flat ' || i, now(), now(), now(), now() FROM generate_series(1, {{Offers}}) i;
            INSERT INTO scfd.subject_relations (post_id, subject_id, content_hash, use_case, role_type, offer, confidence, created_at, updated_at)
            SELECT {{Id("post")}}, {{Id("subject")}}, sha256('a'), 'extract-listing', 'announcement',
                jsonb_build_object('contentSourceId', '{{FlatsSource}}', 'externalKey', 'ad-' || i), 1, now(), now() FROM generate_series(1, {{Offers}}) i;
            ANALYZE scfd.posts, scfd.subjects, scfd.subject_relations;
            """, CancellationToken.None);
        var expected = await own.ScalarAsync(null, "SELECT md5('subject7')::uuid", CancellationToken.None);
        await using var reading = await own.BeginTransactionAsync();
        // The server sends back the plan of the statement the repository itself runs.
        await own.ExecuteAsync(reading, "LOAD 'auto_explain'; SET LOCAL auto_explain.log_min_duration = 0; SET LOCAL auto_explain.log_level = 'notice'",
            CancellationToken.None);
        var plans = new List<string>();
        own.Notice += (_, received) => plans.Add(received.Notice.MessageText);

        var found = await PostgresSubjectRepository.ReadListingByLinkAsync(own, reading, Guid.Parse(FlatsSource), "ad-7", Guid.NewGuid(), default);
        await reading.CommitAsync();

        found.Should().Be((Guid)expected!);
        var plan = plans.Should().ContainSingle().Which;
        plan.Should().Contain("ix_subject_relations_offer").And.NotContain("Seq Scan on subject_relations");
        plan.Split('\n').Should().Contain(line => line.Contains("Index Cond:") && line.Contains("'contentSourceId'") && line.Contains("'externalKey'"),
            "the index takes both keys of an offer:\n{0}", plan);
    }

    /// <summary>Copies a table's first seeded row with some of its values replaced.</summary>
    private static string Copy(string table, string values) =>
        $"INSERT INTO scfd.{table} SELECT (jsonb_populate_record(t, '{values}')).* FROM scfd.{table} t ORDER BY t.ctid LIMIT 1";

    private async Task<int> ExecuteAsync(string sql) => await _connection.ExecuteAsync(_transaction, sql, CancellationToken.None);

    /// <summary>Reads the first value a statement answers with; a NULL reads as the type's default.</summary>
    private async Task<T> ScalarAsync<T>(string sql)
    {
        var value = await _connection.ScalarAsync(_transaction, sql, CancellationToken.None);

        return value is null or DBNull ? default! : (T)value;
    }

    /// <summary>Holds one migrated database with the rows that stand under <c>Seeds/</c>.</summary>
    public sealed class SeededDatabase : IAsyncLifetime
    {
        private TestDatabase _database = null!;

        /// <summary>Gets the database's connection string.</summary>
        public string ConnectionString => _database;

        public async Task InitializeAsync()
        {
            _database = await ScfdTestDatabase.CreateMigratedAsync("behaviour");
            await using var connection = new NpgsqlConnection(_database);
            await connection.OpenAsync();
            foreach (var rows in SchemaRollbackTests.RowsAfterApply.Values)
                await connection.ExecuteAsync(null, rows, CancellationToken.None);
        }

        public async Task DisposeAsync() => await _database.DisposeAsync();
    }
}
