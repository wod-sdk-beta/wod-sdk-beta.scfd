using Scfd.Application.Media.Repositories;
using Scfd.Application.Media.Models;
using Scfd.Application.Media.Commands;
using Scfd.Application.Media.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Infrastructure.Media.Handlers;

internal sealed class PostSourceImagePolicyRequestHandler(IPostSourceImagePolicyRepository policies, IConfiguration configuration)
    : IQueryHandler<ReadPostSourceImagePolicyQuery, AppResult<PostSourceImagePolicyModel>>,
        ICommandHandler<SavePostSourceImagePolicyCommand, AppResult<PostSourceImagePolicyModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceImagePolicyModel>> HandleAsync(ReadPostSourceImagePolicyQuery query, CancellationToken ct)
    {
        var presets = await policies.ReadAsync(ct);
        return ToResult(presets);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceImagePolicyModel>> HandleAsync(SavePostSourceImagePolicyCommand command, CancellationToken ct)
    {
        var selection = command.PostPresets!.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var presets = await policies.SaveAsync(selection, ct);

        return ToResult(presets);
    }

    private AppResult<PostSourceImagePolicyModel> ToResult(string[] presets)
    {
        var filesConfigured = !string.IsNullOrWhiteSpace(configuration["Scfd:Assets:Files:BaseAddress"]);
        return AppResult<PostSourceImagePolicyModel>.Ok(new PostSourceImagePolicyModel(presets, filesConfigured));
    }
}
