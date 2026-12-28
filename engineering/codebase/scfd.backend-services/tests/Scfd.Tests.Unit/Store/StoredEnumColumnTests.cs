using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Unit.Store;

/// <summary>Every enum EF writes as text writes the snake_case name the store's other writers and checks use.</summary>
public sealed class StoredEnumColumnTests
{
    private enum HallExternalType { Hall2Vip = 1, OAuthLobby, TVStand }

    [Fact]
    public void Converters_ShouldWriteAndReadTheStoredText_ForEveryMember()
    {
        using var db = new ScfdDbContext(
            new DbContextOptionsBuilder<ScfdDbContext>()
                .UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Timeout=1", ScfdEnumMappings.MapOnContext)
                .UseSnakeCaseNamingConvention()
                .Options,
            [new ContentSourceCategoryContribution<HallExternalType>(new ContentSourceKey("hall_source"))]);
        var converted = db.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Select(property => (Type: Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType, property.GetTypeMapping().Converter))
            .Where(column => column.Type.IsEnum && column.Converter?.ProviderClrType == typeof(string))
            .DistinctBy(column => column.Type)
            .ToList();

        converted.Select(column => column.Type.Name).Should().BeEquivalentTo(
            "PipelineStatus", "PipelinePauseReasonType", "AiModeType", "WorkType", "ScheduleModeType", "TenantStatus",
            "ModelProcessingModeType", nameof(HallExternalType));

        foreach (var (type, converter) in converted)
        foreach (object member in Enum.GetValues(type))
        {
            string text = SnakeCaseNames.Of(member.ToString()!);

            converter!.ConvertToProvider(member).Should().Be(text);
            converter.ConvertFromProvider(text).Should().Be(member);
        }

        SnakeCaseNames.Of(nameof(HallExternalType.Hall2Vip)).Should().Be("hall_2_vip");
    }
}
