using System.Security.Cryptography;
using System.Text;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

internal static class PostSearchRequestHash
{
    // Change the version when ranking rules change so different deployments do not reuse each other's rankings.
    private const int RankingVersion = 1;

    internal static byte[] Create(
        PostSearchCriteria criteria,
        Guid? tenantId,
        int pageSize,
        AiRankingConfiguration? aiConfiguration)
    {
        var canonical = StoreJson.Write(new
        {
            RankingVersion,
            Criteria = criteria,
            criteria.SearchText,
            TenantId = tenantId,
            PageSize = pageSize,
            AiConfiguration = aiConfiguration,
        });

        return SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
    }
}
