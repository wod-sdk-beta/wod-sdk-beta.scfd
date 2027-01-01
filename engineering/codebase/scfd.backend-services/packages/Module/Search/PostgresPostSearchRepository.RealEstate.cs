using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed partial class PostgresPostSearchRepository
{
    /// <summary>Holds the condition that the listing facts row <c>doc</c> states fit the search.</summary>
    private const string StatedListingAllowed = """
        (doc.listing_type IS NULL OR doc.listing_type = @listingType OR @listingType = 'commercial')
        AND (@transaction IS NULL OR doc.transaction_types IS NULL OR @transaction = ANY(doc.transaction_types))
        """;

    // The answer joins on PostContent's hash; the facts the post states outrank it, the rest are read once per row.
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
                   coalesce(doc.transaction_types, CASE listing_kind.answer->>'offerType'
                       WHEN 'sale' THEN ARRAY['sale'] WHEN 'rent' THEN ARRAY['rent']
                       WHEN 'rent-or-sale' THEN ARRAY['rent','sale']
                       WHEN 'exchange' THEN ARRAY['exchange'] ELSE ARRAY[]::text[] END) AS transactions,
                   listing_kind.answer->>'invalidReasonType' AS invalid
            FROM (
                SELECT coalesce(doc.listing_type, CASE estate.answer->>'propertyType'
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
        command.Parameters.AddWithValue("listingType", NpgsqlDbType.Text, (object?)ToWireName(filter?.Type) ?? DBNull.Value);
        command.Parameters.AddWithValue("transaction", NpgsqlDbType.Text, (object?)ToWireName(filter?.TransactionType) ?? DBNull.Value);
        command.Parameters.AddWithValue("propertyUse", NpgsqlDbType.Text, (object?)ToWireName(filter?.PropertyUseType) ?? DBNull.Value);
    }

    private static string? ToWireName<T>(T? value) where T : struct, Enum
    {
        return value is { } present ? JsonNamingPolicy.CamelCase.ConvertName(present.ToString()) : null;
    }

    private ListingSearchFacts? ReadListing(
        NpgsqlDataReader reader,
        PostEnvelope post,
        string url)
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
