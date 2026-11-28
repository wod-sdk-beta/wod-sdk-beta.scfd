using SCFD.Application.Media.Repositories;
using SCFD.Application.Media.Models;
using SCFD.Application.Media.Commands;
using SCFD.Application.Media.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace SCFD.Infrastructure.Media.Handlers;

internal sealed class SourceImagePolicyRequestHandler(ISourceImagePolicyRepository policies, IConfiguration configuration)
    : IQueryHandler<ReadSourceImagePolicyQuery, AppResult<SourceImagePolicyModel>>,
        ICommandHandler<SaveSourceImagePolicyCommand, AppResult<SourceImagePolicyModel>>
{
    public async ValueTask<AppResult<SourceImagePolicyModel>> HandleAsync(ReadSourceImagePolicyQuery query, CancellationToken ct)
    {
        var presets = await policies.ReadAsync(ct);
        return ToResult(presets);
    }

    public async ValueTask<AppResult<SourceImagePolicyModel>> HandleAsync(SaveSourceImagePolicyCommand command, CancellationToken ct)
    {
        var selection = command.PostPresets!.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var presets = await policies.SaveAsync(selection, ct);

        return ToResult(presets);
    }

    private AppResult<SourceImagePolicyModel> ToResult(string[] presets)
    {
        var filesConfigured = !string.IsNullOrWhiteSpace(configuration["HarvestAssets:Files:BaseAddress"]);
        return AppResult<SourceImagePolicyModel>.Ok(new SourceImagePolicyModel(presets, filesConfigured));
    }
}
