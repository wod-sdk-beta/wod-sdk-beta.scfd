using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Caches <see cref="ScfdDbContext"/>'s model per set of contributions, not per context type alone.</summary>
internal sealed class ScfdModelCacheKeyFactory : IModelCacheKeyFactory
{
    /// <inheritdoc />
    public object Create(DbContext context, bool designTime) =>
        (context.GetType(), (context as ScfdDbContext)?.ContributionKeys, designTime);
}
