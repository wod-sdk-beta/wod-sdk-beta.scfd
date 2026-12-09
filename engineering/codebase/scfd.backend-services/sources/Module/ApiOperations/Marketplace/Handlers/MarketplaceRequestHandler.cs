using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Queries;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Handlers;

internal sealed class MarketplaceRequestHandler(MarketplaceProvisioner provisioner, MarketplaceListingImporter importer)
    : IQueryHandler<ListMarketplaceProfilesQuery, AppResult<IReadOnlyList<MarketplaceProfile>>>,
        ICommandHandler<SetUpMarketplaceCommand, AppResult<MarketplaceSetup>>,
        IQueryHandler<ReadMarketplaceStatusQuery, AppResult<MarketplaceStatus>>,
        ICommandHandler<ImportMarketplaceListingCommand, AppResult<CaptureSaveResult>>
{
    /// <inheritdoc />
    public ValueTask<AppResult<IReadOnlyList<MarketplaceProfile>>> HandleAsync(ListMarketplaceProfilesQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<IReadOnlyList<MarketplaceProfile>>.Ok(MarketplaceProfiles.All));
    }

    /// <inheritdoc />
    /// <remarks>Choose between issuing and rotating the consumer key when setup includes a key action.</remarks>
    public async ValueTask<AppResult<MarketplaceSetup>> HandleAsync(SetUpMarketplaceCommand message, CancellationToken cancellationToken)
    {
        var (profile, request) = message;

        if (MarketplaceProfiles.Find(profile) is not { } found)
            return AppResult<MarketplaceSetup>.Fail(AppErrorFactory.NotFound($"No marketplace profile {profile}."));

        if (request.ShouldIssueKey && request.ShouldRotateKey)
            return AppResult<MarketplaceSetup>.Fail(AppErrorFactory.Validation("Ask for issueKey or rotateKey, not both."));

        var keys = request.ShouldRotateKey ? MarketplaceKeyActionType.Rotate : request.ShouldIssueKey ? MarketplaceKeyActionType.Issue : MarketplaceKeyActionType.None;

        return (await provisioner.EnsureAsync(found, request.ShouldEnableSchedules, keys, request.IsAiAllowed, request.ModelProcessingModeType, cancellationToken)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<MarketplaceStatus>> HandleAsync(ReadMarketplaceStatusQuery message, CancellationToken cancellationToken)
    {
        var profile = message.Profile;

        return MarketplaceProfiles.Find(profile) is not { } found
            ? AppResult<MarketplaceStatus>.Fail(AppErrorFactory.NotFound($"No marketplace profile {profile}."))
            : (await provisioner.ReadAsync(found, cancellationToken)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CaptureSaveResult>> HandleAsync(ImportMarketplaceListingCommand message, CancellationToken cancellationToken)
    {
        var (profile, search, item) = message;

        return MarketplaceProfiles.Find(profile) is not { } found
            ? AppResult<CaptureSaveResult>.Fail(AppErrorFactory.NotFound($"No marketplace profile {profile}."))
            : (await importer.ImportAsync(found, search, item, cancellationToken)).ToAppResult();
    }
}
