using System.Reflection;
using System.Text.Json;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Architecture.Persistence;

/// <summary>Lists what every jsonb column of <c>scfd</c> holds and how it is read.</summary>
internal static class StoredDocuments
{
    private const string Envelope = "posts.base";
    private const string Unread = "no code reads it";
    private const string ByName = "read by name in code, not by a type";
    private const string Texts = "a list of texts";

    /// <summary>Gets every stored document, one or more for each jsonb column.</summary>
    internal static IReadOnlyList<StoredDocument> All { get; } =
    [
        new(Envelope) { Type = typeof(PostEnvelope) },
        new($"{Envelope} extras.event") { RepeatsNamesOf = Envelope },
        new($"{Envelope} extras.listing") { Type = typeof(ListingProjection) },
        .. SourceFields(),
        new("captures.warnings") { Untyped = Texts },
        new("catalog_pages.payload") { Untyped = "the source's own fields" },
        new("check_policies.policy") { Untyped = Unread },
        new("content_source_settings.capability_policy") { Type = typeof(CapabilityPolicy) },
        new("discoveries.native_fields") { Untyped = "the source's own fields" },
        new("host_policies.content_signals") { Untyped = Unread },
        new("host_state.robots") { Type = typeof(Dictionary<string, RobotsAnswer>) },
        new("link_check_log.evidence") { Untyped = Unread },
        new("link_events.evidence") { Untyped = Unread },
        new("link_readings.contacts") { Type = typeof(PostContact[]) },
        new("link_readings.fields") { Type = typeof(PostEnvelope) },
        new("link_readings.tier_map") { Type = typeof(Dictionary<string, FieldSource>), RepeatsNamesOf = Envelope },
        new("pipelines.limits") { Type = typeof(PipelineLimits) },
        new("pipelines.plan") { Type = typeof(PipelineTargetSpec) },
        new("pipelines.scope") { Type = typeof(PipelineScope) },
        new("pipelines.step_overrides") { Type = typeof(Dictionary<string, StepOverride>) },
        new("post_extractions.answer extract-event") { Type = typeof(ExtractEventAnswer), Options = EvidenceWire.ReadOptions },
        new("post_extractions.answer extract-listing") { Type = typeof(ExtractListingAnswer), Options = EvidenceWire.ReadOptions },
        new("post_extractions.flags") { Type = typeof(PostTagsFlag[]) },
        new("post_tags.domains") { Type = typeof(PostTagsDomain[]) },
        new("post_tags.flags") { Type = typeof(PostTagsFlag[]) },
        new("posts.field_prov") { RepeatsNamesOf = Envelope },
        new("processing_results.result rental-terms") { Type = typeof(RentalTermsAnswer), Options = EvidenceWire.ReadOptions },
        new("processing_results.result saved-reading.listing") { Type = typeof(ListingProjection) },
        new("processing_runs.counts") { Type = typeof(SortedDictionary<string, PostRerunCounts>) },
        new("runs.errors") { Untyped = Unread },
        new("runs.frozen") { Type = typeof(FrozenRun) },
        new("runs.steps") { Untyped = Texts },
        new("schedules.stage_options") { Type = typeof(PipelineStageOptions) },
        new("search_snapshots.criteria") { Type = typeof(PostSearchCriteria) },
        new("search_snapshots.method") { Type = typeof(PostSearchMethod) },
        new("step_attempts.operations") { Type = typeof(RunOperationModel[]) },
        new("stored_member_rewrites.original") { Untyped = "a document as it was before 106" },
        new("subject_events.payload")
        {
            Type = typeof(PostgresSubjectReadRepository).GetNestedType("EventPayload", BindingFlags.NonPublic)!, Options = SubjectJson.Options,
        },
        new("subject_occurrences.history") { Untyped = ByName },
        new("subject_occurrences.place") { Untyped = ByName },
        new("subject_relations.offer") { Untyped = ByName },
        new("subjects.facts event") { Type = typeof(ExtractEventAnswer), Options = EvidenceWire.ReadOptions },
        new("subjects.facts listing") { Untyped = ByName },
        new("subscription_event.matched") { Type = typeof(StoredMatch) },
        new("subscription_event.payload") { Type = typeof(PostModel) },
        new("subscription_selectors.counts") { Untyped = ByName },
        new("subscription_selectors.selector") { Type = typeof(SubscriptionSelector) },
        new("subscriptions.context") { Untyped = "the subscriber's own keys" },
        new("subscriptions.rules") { Untyped = Texts },
        new("subscriptions.selector") { Type = typeof(SubscriptionSelector) },
        new("work_item.payload") { Untyped = ByName },
        new("work_item.plan_ref") { Type = typeof(ResolvedPlan) },
    ];

    /// <summary>Reads the native fields each source keeps under <c>extras.source</c> from its own schema.</summary>
    private static IEnumerable<StoredDocument> SourceFields() => SolutionAssemblies.Read()
        .SelectMany(assembly => assembly.GetTypes())
        .Where(type => type.Name.EndsWith("Fields", StringComparison.Ordinal))
        .Select(type => type.GetProperty("JsonSchema", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null))
        .OfType<JsonElement>()
        .Select(schema => new StoredDocument($"{Envelope} extras.source {SchemaName(schema)}") { Schema = schema })
        .OrderBy(document => document.Name, StringComparer.Ordinal);

    private static string? SchemaName(JsonElement schema) =>
        schema.GetProperty("properties").GetProperty("schema").GetProperty("const").GetString();
}
