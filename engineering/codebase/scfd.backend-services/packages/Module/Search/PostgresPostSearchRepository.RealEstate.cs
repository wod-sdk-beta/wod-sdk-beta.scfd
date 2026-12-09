using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed partial class PostgresPostSearchRepository
{
    /// <summary>The source-fields schema of a BirBir ad, whose native fields mark an apartment rental.</summary>
    private const string BirBirSchema = "birbir.ad.v1";

    /// <summary>The listing facts a post states itself, over the detoasted base <c>post_base.base</c> of
    /// <see cref="PostContent"/>: the native projection's kind and offered transactions, else a BirBir apartment rental's.
    /// Null where the post states none, and the current extraction answer fills them in <see cref="RealEstateJoin"/>.</summary>
    private const string StatedListing = $$"""
        SELECT coalesce(
                   CASE WHEN native.kind IN (
                       'apartment','house','room','townhouse','cottage','villa','land','office','retail','warehouse','parking')
                        THEN native.kind END,
                   CASE WHEN native.birbir_rental THEN 'apartment' END) AS kind,
               CASE WHEN cardinality(native.transactions) > 0 THEN native.transactions
                    WHEN native.birbir_rental THEN ARRAY['rent'] END AS transactions
        FROM (
            SELECT listing_input.native #>> '{property,type}' AS kind,
                   ARRAY(SELECT DISTINCT offer->>'transactionType'
                         FROM jsonb_array_elements(CASE WHEN jsonb_typeof(listing_input.native->'offers') = 'array'
                              THEN listing_input.native->'offers' ELSE '[]'::jsonb END) offer
                         WHERE offer->>'transactionType' IN ('sale','rent','exchange','other') ORDER BY 1) AS transactions,
                   listing_input.birbir_rental
            FROM (
                SELECT CASE WHEN post_base.base #>> '{extras,listing,schema}' = '{{PostEnvelopeConstants.ListingSchema}}'
                            THEN post_base.base #> '{extras,listing}' END AS native,
                       (p.kind = 'listing' AND post_base.base #>> '{extras,source,schema}' = '{{BirBirSchema}}'
                            AND post_base.base #>> '{extras,source,fields,propertyType}' = 'apartment'
                            AND post_base.base #>> '{extras,source,fields,transactionType}' = 'rent') AS birbir_rental
                OFFSET 0
            ) listing_input
            OFFSET 0
        ) native
        OFFSET 0
        """;

    // The answer joins on the hash PostContent computed. The facts the post states outrank it; the rest come from one
    // detoasted copy of the answer, each computed once per row behind its OFFSET 0.
    private const string RealEstateJoin = """
        LEFT JOIN scfd.post_extractions estate_answer ON estate_answer.post_id = p.id AND estate_answer.content_hash = content.hash
            AND estate_answer.use_case = 'extract-listing' AND estate_answer.status = 'done'
        CROSS JOIN LATERAL (
            SELECT listing_kind.kind,
                   coalesce(
                       CASE WHEN listing_kind.answer #>> '{space,useType}' IN ('commercial','residential','mixed')
                            THEN listing_kind.answer #>> '{space,useType}' END,
                       CASE WHEN listing_kind.kind IN ('apartment','house','room','townhouse','cottage','villa','bedSpace')
                                THEN 'residential'
                            WHEN listing_kind.kind IN ('commercial','office','retail','warehouse','industrial','foodService')
                                THEN 'commercial' END) AS property_use,
                   coalesce(content.listing_transactions, CASE listing_kind.answer->>'offerType'
                       WHEN 'sale' THEN ARRAY['sale'] WHEN 'rent' THEN ARRAY['rent']
                       WHEN 'rent-or-sale' THEN ARRAY['rent','sale']
                       WHEN 'exchange' THEN ARRAY['exchange'] ELSE ARRAY[]::text[] END) AS transactions,
                   listing_kind.answer->>'invalidReasonType' AS invalid
            FROM (
                SELECT coalesce(content.listing_kind, CASE estate.answer->>'propertyType'
                           WHEN 'commercial' THEN CASE estate.answer #>> '{space,commercialType}'
                               WHEN 'office' THEN 'office' WHEN 'retail' THEN 'retail' WHEN 'warehouse' THEN 'warehouse'
                               WHEN 'industrial' THEN 'industrial' WHEN 'food-service' THEN 'foodService' ELSE 'commercial' END
                           WHEN 'bed-space' THEN 'bedSpace'
                           WHEN 'apartment' THEN 'apartment' WHEN 'house' THEN 'house' WHEN 'room' THEN 'room'
                           WHEN 'land' THEN 'land' WHEN 'basement' THEN 'basement' END) AS kind,
                       estate.answer
                FROM (SELECT estate_answer.answer #> '{}' AS answer OFFSET 0) estate
                OFFSET 0
            ) listing_kind
            OFFSET 0
        ) listing
        """;

    private const string RealEstateMatch = """
        AND listing.kind IS NOT NULL AND listing.invalid IS NULL
        AND (listing.kind = @listingType OR (@listingType = 'commercial' AND listing.property_use IN ('commercial','mixed')))
        AND (@transaction IS NULL OR @transaction = ANY(listing.transactions))
        AND (@propertyUse IS NULL OR listing.property_use = @propertyUse)
        """;

    private static void AddRealEstateParameters(NpgsqlCommand command, RealEstateSearchFilter? filter)
    {
        command.Parameters.AddWithValue("listingType", NpgsqlDbType.Text, (object?)WireName(filter?.Type) ?? DBNull.Value);
        command.Parameters.AddWithValue("transaction", NpgsqlDbType.Text, (object?)WireName(filter?.TransactionType) ?? DBNull.Value);
        command.Parameters.AddWithValue("propertyUse", NpgsqlDbType.Text, (object?)WireName(filter?.PropertyUseType) ?? DBNull.Value);
    }

    private static string? WireName<T>(T? value) where T : struct, Enum =>
        value is { } present ? JsonNamingPolicy.CamelCase.ConvertName(present.ToString()) : null;

    private ListingSearchFacts? ReadListing(NpgsqlDataReader reader, PostEnvelope post, string url)
    {
        if (reader.IsDBNull(11) || !Enum.TryParse<RealEstateListingType>(reader.GetString(11), ignoreCase: true, out var kind))
            return null;

        ListingUseType? propertyUse = !reader.IsDBNull(12) && Enum.TryParse<ListingUseType>(reader.GetString(12), ignoreCase: true, out var use)
            ? use : null;
        var transactions = reader.GetFieldValue<string[]>(13)
            .Select(value => Enum.Parse<ListingTransactionType>(value, ignoreCase: true)).ToArray();

        return new(kind, propertyUse, transactions, ListingSchemaMapper.ReadOrProject(post, listingMaps, url));
    }
}
