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

internal sealed class PostSourcesRequestHandler(IRegistrationBroker broker, PostSourceCapabilitiesResolver capabilities)
    : ICommandHandler<UpdatePostSourceCommand, AppResult<PostSourceModel>>,
        ICommandHandler<DeclarePostPublisherCommand, AppResult<PostPublisherModel>>,
        IQueryHandler<ListPostPublishersQuery, AppResult<IReadOnlyList<PostPublisherModel>>>,
        IQueryHandler<GetPostSourceQuery, AppResult<PostSourceModel>>,
        IQueryHandler<GetPostSourceCapabilitiesQuery, AppResult<PostSourceCapabilitiesModel>>,
        IQueryHandler<ListPostSourcesQuery, AppResult<IReadOnlyList<PostSourceModel>>>,
        ICommandHandler<RegisterPostSourceCommand, AppResult<PostSourceModel>>
{
    private const string OperatorPosture =
        "Only an operator registers a source that ignores robots.txt or carries a capability policy.";

    private const string OperatorPublisher =
        "Only an operator names a source's publisher; omit postPublisherId and the source takes its site's.";

    public async ValueTask<AppResult<PostSourceModel>> HandleAsync(UpdatePostSourceCommand message, CancellationToken ct)
    {
        var (postSourceId, update) = message;

        return (await broker.UpdatePostSourceAsync(postSourceId, update, ct)).ToAppResult();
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

    public async ValueTask<AppResult<PostSourceModel>> HandleAsync(GetPostSourceQuery message, CancellationToken ct)
    {
        var (postSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<PostSourceModel>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.GetPostSourceAsync(postSourceId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostSourceCapabilitiesModel>> HandleAsync(GetPostSourceCapabilitiesQuery message, CancellationToken ct)
    {
        var (postSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<PostSourceCapabilitiesModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetPostSourceAsync(postSourceId, ct) is not Result<PostSourceModel>.Success { Value: var source })
            return AppResult<PostSourceCapabilitiesModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        return AppResult<PostSourceCapabilitiesModel>.Ok(capabilities.Describe(source));
    }

    public async ValueTask<AppResult<IReadOnlyList<PostSourceModel>>> HandleAsync(ListPostSourcesQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<PostSourceModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.ListPostSourcesAsync(ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostSourceModel>> HandleAsync(RegisterPostSourceCommand message, CancellationToken ct)
    {
        var (registration, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<PostSourceModel>.Fail(AppErrorFactory.Unauthorized());
        if (!caller.IsOperator && (registration.RobotsPolicy != RobotsPolicy.Obey || registration.CapabilityPolicy is not null))
            return AppResult<PostSourceModel>.Fail(AppErrorFactory.Forbidden(OperatorPosture));
        if (!caller.IsOperator && registration.PostPublisherId is not null)
            return AppResult<PostSourceModel>.Fail(AppErrorFactory.Forbidden(OperatorPublisher));

        return (await broker.RegisterPostSourceAsync(registration, ct)).ToAppResult();
    }
}
