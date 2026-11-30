using System.Security.Cryptography;
using System.Text;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Persistence;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

internal static class PostSearchRequestHash
{
    // Change the version when ranking rules change so different deployments do not reuse each other's rankings.
    private const int RankingVersion = 1;

    internal static byte[] Create(PostSearchCriteria criteria, Guid? tenantId, int pageSize, string? embeddings, AiRankingConfiguration? aiConfiguration)
    {
        var canonical = StoreJson.Write(new
        {
            RankingVersion,
            Criteria = criteria,
            criteria.SearchText,
            TenantId = tenantId,
            PageSize = pageSize,
            Embeddings = embeddings,
            AiConfiguration = aiConfiguration,
        });

        return SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
    }
}
