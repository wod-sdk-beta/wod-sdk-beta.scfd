using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace Scfd.Tests.Unit.Search;

/// <summary>Pins which requests share a saved ranking: equal hashes let one caller read another's order.</summary>
public sealed class PostSearchRequestHashTests
{
    private static readonly Guid Tenant = new("0199a1b2-0000-7000-8000-000000000001");

    [Fact]
    public void Create_ShouldGiveEqualRequestsTheSameHash()
    {
        Hash(Criteria(), Tenant, 5, Configuration(1)).Should().Equal(Hash(Criteria(), Tenant, 5, Configuration(1)));
    }

    [Fact]
    public void Create_ShouldChangeTheHash_WhenAnyPartOfTheRequestChanges()
    {
        var criteria = Criteria();
        var id = new Guid("0199a1b2-0000-7000-8000-000000000002");
        (string Part, byte[] Hash)[] changed =
        [
            ("search text", Hash(criteria with { SearchText = "pottery" }, Tenant, 5, Configuration(1))),
            ("mode", Hash(criteria with { ModeType = PostSearchModeType.Text }, Tenant, 5, Configuration(1))),
            ("included sources", Hash(criteria with { IncludeContentSourceIds = [id] }, Tenant, 5, Configuration(1))),
            ("excluded sources", Hash(criteria with { ExcludeContentSourceIds = [id] }, Tenant, 5, Configuration(1))),
            ("included publishers", Hash(criteria with { IncludeContentPublisherIds = [id] }, Tenant, 5, Configuration(1))),
            ("excluded publishers", Hash(criteria with { ExcludeContentPublisherIds = [id] }, Tenant, 5, Configuration(1))),
            ("kind", Hash(criteria with { Kind = "event" }, Tenant, 5, Configuration(1))),
            ("tag", Hash(criteria with { Tag = "topic:textile" }, Tenant, 5, Configuration(1))),
            ("date range", Hash(criteria with { DateFilter = new(PostSearchDateType.PostDate, new DateOnly(2026, 10, 17)) },
                Tenant, 5, Configuration(1))),
            ("listing filter", Hash(criteria with { RealEstate = new(RealEstateListingType.Apartment) }, Tenant, 5, Configuration(1))),
            ("tenant", Hash(criteria, null, 5, Configuration(1))),
            ("page size", Hash(criteria, Tenant, 6, Configuration(1))),
            ("prompt version", Hash(criteria, Tenant, 5, Configuration(2))),
            ("ranking without a model", Hash(criteria, Tenant, 5, null)),
        ];
        var unchanged = Convert.ToHexString(Hash(criteria, Tenant, 5, Configuration(1)));

        foreach (var (part, hash) in changed)
            Convert.ToHexString(hash).Should().NotBe(unchanged, $"the {part} is part of the request");
    }

    private static byte[] Hash(
        PostSearchCriteria criteria,
        Guid? tenantId,
        int pageSize,
        AiRankingConfiguration? configuration)
    {
        return PostSearchRequestHash.Create(criteria, tenantId, pageSize, configuration);
    }

    private static PostSearchCriteria Criteria()
    {
        return new() { SearchText = "ceramics", ModeType = PostSearchModeType.Ai };
    }

    private static AiRankingConfiguration Configuration(int promptVersion)
    {
        return new("{}", [new(new("rerank", "fixture", "model", promptVersion), "prompt-hash")]);
    }
}
