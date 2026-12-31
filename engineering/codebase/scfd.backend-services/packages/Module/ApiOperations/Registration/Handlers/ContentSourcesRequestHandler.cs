using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class ContentSourcesRequestHandler(
    IRegistrationBroker broker,
    ContentSourceCapabilitiesResolver capabilities,
    IContentPublisherTextRepository publisherTexts)
    : IQueryHandler<ContentPublisherGetAllQuery, AppResult<IReadOnlyList<ContentPublisherDto>>>,
        IQueryHandler<GetContentSourceQuery, AppResult<ContentSourceModel>>,
        IQueryHandler<GetContentSourceCapabilitiesQuery, AppResult<ContentSourceCapabilitiesModel>>,
        IQueryHandler<ContentSourceGetAllQuery, AppResult<IReadOnlyList<ContentSourceModel>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<ContentPublisherDto>>> HandleAsync(ContentPublisherGetAllQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<ContentPublisherDto>>.Fail(AppErrorFactory.Unauthorized());

        var listed = await broker.GetAllContentPublishersAsync(ct);
        if (message.Culture is not { } culture || listed is not Result<IReadOnlyList<ContentPublisherDto>>.Success { Value: var publishers })
            return listed.ToAppResult();

        var texts = (await publisherTexts.GetAllAsync(ct)).ToLookup(text => text.ContentPublisherId);

        return AppResult<IReadOnlyList<ContentPublisherDto>>.Ok(
        [
            .. publishers.Select(publisher => publisher with
            {
                Description = new LocalizedText(publisher.Description,
                    texts[publisher.Id].ToDictionary(text => text.Language, text => text.Description)).In(culture),
            }),
        ]);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceModel>> HandleAsync(GetContentSourceQuery message, CancellationToken ct)
    {
        var (contentSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<ContentSourceModel>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.GetContentSourceAsync(contentSourceId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceCapabilitiesModel>> HandleAsync(GetContentSourceCapabilitiesQuery message, CancellationToken ct)
    {
        var (contentSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<ContentSourceCapabilitiesModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetContentSourceAsync(contentSourceId, ct) is not Result<ContentSourceModel>.Success { Value: var source })
            return AppResult<ContentSourceCapabilitiesModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        return AppResult<ContentSourceCapabilitiesModel>.Ok(capabilities.Describe(source));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<ContentSourceModel>>> HandleAsync(ContentSourceGetAllQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<ContentSourceModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.GetAllContentSourcesAsync(ct)).ToAppResult();
    }
}
