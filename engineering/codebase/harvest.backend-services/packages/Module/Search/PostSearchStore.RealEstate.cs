using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

internal sealed partial class PostSearchStore
{
    /// <summary>The source-fields schema of a BirBir ad, whose native fields mark an apartment rental.</summary>
    private const string BirBirSchema = "birbir.ad.v1";

    private static readonly string RealEstateJoin = $$"""
        LEFT JOIN harvest_post_extractions estate_answer ON estate_answer.container_id = p.container_id
            AND estate_answer.post_id = p.id AND estate_answer.content_hash = {{PostTagsContent.SqlHash("p.base")}}
            AND estate_answer.use_case = 'extract-listing' AND estate_answer.status = 'done'
        CROSS JOIN LATERAL (
            SELECT CASE WHEN p.base #>> '{extras,listing,schema}' = '{{PostEnvelopeConstants.ListingSchema}}'
                        THEN p.base #> '{extras,listing}' END AS native,
                   (p.kind = 'listing' AND p.base #>> '{extras,source,schema}' = '{{BirBirSchema}}'
                        AND p.base #>> '{extras,source,fields,propertyType}' = 'apartment'
                        AND p.base #>> '{extras,source,fields,transaction}' = 'rent') AS birbir_rental,
                   estate_answer.answer AS answer
        ) listing_input
        CROSS JOIN LATERAL (
            SELECT coalesce(
                CASE WHEN listing_input.native #>> '{property,kind}' IN (
                    'apartment','house','room','townhouse','cottage','villa','land','office','retail','warehouse','parking')
                     THEN listing_input.native #>> '{property,kind}' END,
                CASE WHEN listing_input.birbir_rental THEN 'apartment' END,
                CASE listing_input.answer->>'propertyKind'
                    WHEN 'commercial' THEN CASE listing_input.answer #>> '{space,commercialKind}'
                        WHEN 'office' THEN 'office' WHEN 'retail' THEN 'retail' WHEN 'warehouse' THEN 'warehouse'
                        WHEN 'industrial' THEN 'industrial' WHEN 'food-service' THEN 'foodService' ELSE 'commercial' END
                    WHEN 'bed-space' THEN 'bedSpace'
                    WHEN 'apartment' THEN 'apartment' WHEN 'house' THEN 'house' WHEN 'room' THEN 'room'
                    WHEN 'land' THEN 'land' WHEN 'basement' THEN 'basement' END) AS kind,
                ARRAY(SELECT DISTINCT offer->>'transaction'
                      FROM jsonb_array_elements(CASE WHEN jsonb_typeof(listing_input.native->'offers') = 'array'
                           THEN listing_input.native->'offers' ELSE '[]'::jsonb END) offer
                      WHERE offer->>'transaction' IN ('sale','rent','exchange','other') ORDER BY 1) AS transactions
        ) listing_kind
        CROSS JOIN LATERAL (
            SELECT listing_kind.kind,
                   coalesce(
                       CASE WHEN listing_input.answer #>> '{space,use}' IN ('commercial','residential','mixed')
                            THEN listing_input.answer #>> '{space,use}' END,
                       CASE WHEN listing_kind.kind IN ('apartment','house','room','townhouse','cottage','villa','bedSpace')
                                THEN 'residential'
                            WHEN listing_kind.kind IN ('commercial','office','retail','warehouse','industrial','foodService')
                                THEN 'commercial' END) AS property_use,
                   CASE WHEN cardinality(listing_kind.transactions) > 0 THEN listing_kind.transactions
                        WHEN listing_input.birbir_rental THEN ARRAY['rent']
                        ELSE CASE listing_input.answer->>'offerType'
                            WHEN 'sale' THEN ARRAY['sale'] WHEN 'rent' THEN ARRAY['rent']
                            WHEN 'rent-or-sale' THEN ARRAY['rent','sale']
                            WHEN 'exchange' THEN ARRAY['exchange'] ELSE ARRAY[]::text[] END END AS transactions
        ) listing
        """;

    private const string RealEstateMatch = """
        AND listing.kind IS NOT NULL AND listing_input.answer->>'invalid' IS NULL
        AND (listing.kind = @listingType OR (@listingType = 'commercial' AND listing.property_use IN ('commercial','mixed')))
        AND (@transaction IS NULL OR @transaction = ANY(listing.transactions))
        AND (@propertyUse IS NULL OR listing.property_use = @propertyUse)
        """;

    private static void AddRealEstateParameters(NpgsqlCommand command, RealEstateSearchFilter? filter)
    {
        command.Parameters.AddWithValue("listingType", NpgsqlDbType.Text, (object?)WireName(filter?.Type) ?? DBNull.Value);
        command.Parameters.AddWithValue("transaction", NpgsqlDbType.Text, (object?)WireName(filter?.Transaction) ?? DBNull.Value);
        command.Parameters.AddWithValue("propertyUse", NpgsqlDbType.Text, (object?)WireName(filter?.PropertyUse) ?? DBNull.Value);
    }

    private static string? WireName<T>(T? value) where T : struct, Enum =>
        value is { } present ? JsonNamingPolicy.CamelCase.ConvertName(present.ToString()) : null;

    private ListingSearchFacts? ReadListing(NpgsqlDataReader reader, PostEnvelope post, string url)
    {
        if (reader.IsDBNull(11) || !Enum.TryParse<RealEstateListingType>(reader.GetString(11), ignoreCase: true, out var kind))
            return null;

        ListingUse? propertyUse = !reader.IsDBNull(12) && Enum.TryParse<ListingUse>(reader.GetString(12), ignoreCase: true, out var use)
            ? use : null;
        var transactions = reader.GetFieldValue<string[]>(13)
            .Select(value => Enum.Parse<ListingTransaction>(value, ignoreCase: true)).ToArray();

        return new(kind, propertyUse, transactions, ListingSchemaMapper.ReadOrProject(post, listingMaps, url));
    }
}
