using Scfd.Application.Media.Models;
using Scfd.Application.Media.Commands;
using Scfd.Application.Media.Queries;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;

namespace Scfd.Infrastructure.Media.Handlers;

internal sealed class ContentSourceImagePolicyRequestHandler(IContentSourceImagePolicyRepository policies, IConfiguration configuration)
    : IQueryHandler<ReadContentSourceImagePolicyQuery, AppResult<ContentSourceImagePolicyModel>>,
        ICommandHandler<SaveContentSourceImagePolicyCommand, AppResult<ContentSourceImagePolicyModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceImagePolicyModel>> HandleAsync(ReadContentSourceImagePolicyQuery query, CancellationToken ct)
    {
        var presets = await policies.GetPostPresetsAsync(ct);
        return ToResult(presets);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceImagePolicyModel>> HandleAsync(SaveContentSourceImagePolicyCommand command, CancellationToken ct)
    {
        var selection = command.Update.PostPresets!.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var presets = await policies.SaveAsync(selection, ct);

        return ToResult(presets);
    }

    private AppResult<ContentSourceImagePolicyModel> ToResult(string[] presets)
    {
        var filesConfigured = !string.IsNullOrWhiteSpace(configuration["Scfd:Assets:Files:BaseAddress"]);
        return AppResult<ContentSourceImagePolicyModel>.Ok(new ContentSourceImagePolicyModel(presets, filesConfigured));
    }
}
