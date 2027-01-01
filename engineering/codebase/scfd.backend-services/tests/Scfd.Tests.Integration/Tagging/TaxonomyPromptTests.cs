using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Integration.Tagging;

/// <summary>The taxonomy the tagging prompt carries.</summary>
public sealed class TaxonomyPromptTests
{
    /// <summary>Holds the hash of the text the stored answers were asked with.</summary>
    private const string RenderedHash = "2cc9b9ceff9603bad092b12ad54a235ae6c4425f236de4c23b0d4b7305d6bb6d";

    [Fact]
    public async Task Taxonomy_ShouldRenderTheSameBytes_WhenReadFromTheSeededStore()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("taxonomy_prompt");
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        var taxonomy = await PostgresPostTagsRepository.ReadTaxonomyAsync(dataSource, CancellationToken.None);

        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(taxonomy.Rendered)))
            .Should().Be(RenderedHash, "every stored answer names the prompt it was asked with");
    }
}
