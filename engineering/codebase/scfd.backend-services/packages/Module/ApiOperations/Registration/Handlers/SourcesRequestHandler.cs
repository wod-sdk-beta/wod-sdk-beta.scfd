using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class SourcesRequestHandler(IRegistrationBroker broker, SourceCapabilitiesResolver capabilities)
    : ICommandHandler<UpdateSourceCommand, AppResult<SourceModel>>,
        ICommandHandler<DeclarePostPublisherCommand, AppResult<PostPublisherModel>>,
        IQueryHandler<ListPostPublishersQuery, AppResult<IReadOnlyList<PostPublisherModel>>>,
        IQueryHandler<GetSourceQuery, AppResult<SourceModel>>,
        IQueryHandler<GetSourceCapabilitiesQuery, AppResult<SourceCapabilitiesModel>>,
        IQueryHandler<ListSourcesQuery, AppResult<IReadOnlyList<SourceModel>>>,
        ICommandHandler<RegisterSourceCommand, AppResult<SourceModel>>
{
    private const string OperatorPosture =
        "Only an operator registers a source that ignores robots.txt or carries a capability policy.";

    public async ValueTask<AppResult<SourceModel>> HandleAsync(UpdateSourceCommand message, CancellationToken ct)
    {
        var (sourceId, update) = message;

        return (await broker.UpdateSourceAsync(sourceId, update, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostPublisherModel>> HandleAsync(DeclarePostPublisherCommand message, CancellationToken ct)
    {
        var declaration = message.Declaration;

        return (await broker.DeclarePostPublisherAsync(declaration, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<PostPublisherModel>>> HandleAsync(ListPostPublishersQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<PostPublisherModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.ListPostPublishersAsync(ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceModel>> HandleAsync(GetSourceQuery message, CancellationToken ct)
    {
        var (sourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<SourceModel>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.GetSourceAsync(sourceId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceCapabilitiesModel>> HandleAsync(GetSourceCapabilitiesQuery message, CancellationToken ct)
    {
        var (sourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<SourceCapabilitiesModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetSourceAsync(sourceId, ct) is not Result<SourceModel>.Success { Value: var source })
            return AppResult<SourceCapabilitiesModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        return AppResult<SourceCapabilitiesModel>.Ok(capabilities.Describe(source));
    }

    public async ValueTask<AppResult<IReadOnlyList<SourceModel>>> HandleAsync(ListSourcesQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<SourceModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.ListSourcesAsync(ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceModel>> HandleAsync(RegisterSourceCommand message, CancellationToken ct)
    {
        var (registration, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<SourceModel>.Fail(AppErrorFactory.Unauthorized());
        if (!caller.IsOperator && (registration.RobotsPolicy != RobotsPolicy.Obey || registration.CapabilityPolicy is not null))
            return AppResult<SourceModel>.Fail(AppErrorFactory.Forbidden(OperatorPosture));

        return (await broker.RegisterSourceAsync(registration, ct)).ToAppResult();
    }
}
