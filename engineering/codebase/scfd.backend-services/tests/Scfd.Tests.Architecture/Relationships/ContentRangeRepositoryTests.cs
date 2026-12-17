using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace Scfd.Tests.Architecture.Relationships;

/// <summary>The content repositories offer one range upsert each, which returns stored ids.</summary>
public sealed class ContentRangeRepositoryTests
{
    public static TheoryData<Type, Type> Pairings => new()
    {
        { typeof(IContentPublisherRepository), typeof(IUpsertRangeRepository<ContentPublisherEntity, Guid>) },
        { typeof(IContentSourceRepository), typeof(IUpsertRangeRepository<ContentSourceEntity, Guid>) },
        { typeof(IContentSourceCategoryRepository), typeof(IUpsertRangeRepository<ContentSourceCategoryEntity, Guid>) },
    };

    [Theory]
    [MemberData(nameof(Pairings))]
    public void Repository_ShouldOfferOnlyTheIdProjection(Type repository, Type projection)
    {
        var projections = repository.GetInterfaces().Where(contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IUpsertRangeRepository<,>));

        Assert.Equal([projection], projections);
    }

    [Fact]
    public void Aggregates_ShouldReachTheRangeContractWithoutAStore()
    {
        var references = typeof(IContentPublisherRepository).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name).ToArray();

        Assert.Contains("WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract", references);
        Assert.DoesNotContain(references, name =>
            name is "WoD.Sdk.Beta.Be.Scfd.Module" or "Npgsql" or "Microsoft.EntityFrameworkCore"
                or "Microsoft.EntityFrameworkCore.Relational");
    }
}
