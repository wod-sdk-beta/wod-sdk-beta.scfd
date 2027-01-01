using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Models;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Queries;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Handlers;

internal sealed class MarketplaceRequestHandler(
    MarketplaceProvisioner provisioner,
    MarketplaceListingImporter importer,
    IValidator<MarketplaceSetupRequest> setupValidator)
    : IQueryHandler<MarketplaceProfileGetAllQuery, AppResult<IReadOnlyList<MarketplaceProfile>>>,
        ICommandHandler<SetUpMarketplaceCommand, AppResult<MarketplaceSetup>>,
        IQueryHandler<ReadMarketplaceStatusQuery, AppResult<MarketplaceStatus>>,
        ICommandHandler<ImportMarketplaceListingCommand, AppResult<CaptureSaveResult>>
{
    /// <inheritdoc />
    public ValueTask<AppResult<IReadOnlyList<MarketplaceProfile>>> HandleAsync(MarketplaceProfileGetAllQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<IReadOnlyList<MarketplaceProfile>>.Ok(MarketplaceProfiles.All));
    }

    /// <inheritdoc />
    /// <remarks>Choose between issuing and rotating the consumer key when setup includes a key action.</remarks>
    public async ValueTask<AppResult<MarketplaceSetup>> HandleAsync(SetUpMarketplaceCommand message, CancellationToken cancellationToken)
    {
        var (profile, request) = message;

        if (MarketplaceProfiles.Find(profile) is not { } found)
            return AppResult<MarketplaceSetup>.Fail(ProfileNotFound(profile));

        if (setupValidator.Check(request) is { } invalid)
            return AppResult<MarketplaceSetup>.Fail(invalid);

        var keys = request.ShouldRotateKey ? MarketplaceKeyActionType.Rotate : request.ShouldIssueKey ? MarketplaceKeyActionType.Issue : MarketplaceKeyActionType.None;

        return (await provisioner.EnsureAsync(found, request.ShouldEnableSchedules, keys, cancellationToken: cancellationToken)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<MarketplaceStatus>> HandleAsync(ReadMarketplaceStatusQuery message, CancellationToken cancellationToken)
    {
        var profile = message.Profile;

        return MarketplaceProfiles.Find(profile) is not { } found
            ? AppResult<MarketplaceStatus>.Fail(ProfileNotFound(profile))
            : (await provisioner.ReadAsync(found, cancellationToken)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CaptureSaveResult>> HandleAsync(ImportMarketplaceListingCommand message, CancellationToken cancellationToken)
    {
        var (profile, search, item) = message;

        return MarketplaceProfiles.Find(profile) is not { } found
            ? AppResult<CaptureSaveResult>.Fail(ProfileNotFound(profile))
            : (await importer.ImportAsync(found, search, item, cancellationToken)).ToAppResult();
    }

    private static AppError ProfileNotFound(string profile)
    {
        return MarketplaceErrorTexts.ProfileNotFound.ToError(AppErrorType.NotFound, [("profile", profile)]);
    }
}
