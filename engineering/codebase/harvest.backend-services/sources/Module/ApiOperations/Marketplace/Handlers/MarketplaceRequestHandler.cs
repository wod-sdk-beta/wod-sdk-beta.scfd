using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Marketplace;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Queries;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Handlers;

internal sealed class MarketplaceRequestHandler(MarketplaceProvisioner provisioner, MarketplaceListingImporter importer)
    : IQueryHandler<ListMarketplaceProfilesQuery, AppResult<IReadOnlyList<MarketplaceProfile>>>,
        ICommandHandler<SetUpMarketplaceCommand, AppResult<MarketplaceSetup>>,
        IQueryHandler<ReadMarketplaceStatusQuery, AppResult<MarketplaceStatus>>,
        ICommandHandler<ImportMarketplaceListingCommand, AppResult<CaptureSaveResult>>
{
    public ValueTask<AppResult<IReadOnlyList<MarketplaceProfile>>> HandleAsync(ListMarketplaceProfilesQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<IReadOnlyList<MarketplaceProfile>>.Ok(MarketplaceProfiles.All));
    }

    public async ValueTask<AppResult<MarketplaceSetup>> HandleAsync(SetUpMarketplaceCommand message, CancellationToken cancellationToken)
    {
        var (profile, request) = message;

        if (MarketplaceProfiles.Find(profile) is not { } found)
            return AppResult<MarketplaceSetup>.Fail(AppErrorFactory.NotFound($"No marketplace profile {profile}."));

        if (request.IssueKey && request.RotateKey)
            return AppResult<MarketplaceSetup>.Fail(AppErrorFactory.Validation("Ask for issueKey or rotateKey, not both."));

        var keys = request.RotateKey ? MarketplaceKeyAction.Rotate : request.IssueKey ? MarketplaceKeyAction.Issue : MarketplaceKeyAction.None;

        return (await provisioner.EnsureAsync(found, request.EnableSchedules, keys, request.AllowAi, request.ModelProcessing, cancellationToken)).ToAppResult();
    }

    public async ValueTask<AppResult<MarketplaceStatus>> HandleAsync(ReadMarketplaceStatusQuery message, CancellationToken cancellationToken)
    {
        var profile = message.Profile;

        return MarketplaceProfiles.Find(profile) is not { } found
            ? AppResult<MarketplaceStatus>.Fail(AppErrorFactory.NotFound($"No marketplace profile {profile}."))
            : (await provisioner.ReadAsync(found, cancellationToken)).ToAppResult();
    }

    public async ValueTask<AppResult<CaptureSaveResult>> HandleAsync(ImportMarketplaceListingCommand message, CancellationToken cancellationToken)
    {
        var (profile, search, item) = message;

        return MarketplaceProfiles.Find(profile) is not { } found
            ? AppResult<CaptureSaveResult>.Fail(AppErrorFactory.NotFound($"No marketplace profile {profile}."))
            : (await importer.ImportAsync(found, search, item, cancellationToken)).ToAppResult();
    }
}
