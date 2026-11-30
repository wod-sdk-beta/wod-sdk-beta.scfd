using WoW.Two.Sdk.Beta.Be.Harvest.Module.Budget;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Reprocessing;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Processing.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Processing.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace SCFD.Infrastructure.Processing.Handlers;

internal sealed class ProcessingRequestHandler(IPostReprocessingBroker reprocessing, IProcessingBudget budget)
    : IQueryHandler<ReadProcessingRunQuery, AppResult<PostRerunStatusModel>>,
        IQueryHandler<ReadProcessingBudgetQuery, AppResult<BudgetReading>>,
        ICommandHandler<BuildProcessingEvalSetCommand, AppResult<PostEvalSetModel>>,
        ICommandHandler<RerunPostProcessingCommand, AppResult<PostRerunModel>>
{
    public async ValueTask<AppResult<PostRerunStatusModel>> HandleAsync(ReadProcessingRunQuery message, CancellationToken ct)
    {
        var runId = message.RunId;

        return (await reprocessing.GetRunAsync(runId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<BudgetReading>> HandleAsync(ReadProcessingBudgetQuery message, CancellationToken ct)
    {
        return AppResult<BudgetReading>.Ok(await budget.ReadAsync(ct));
    }

    public async ValueTask<AppResult<PostEvalSetModel>> HandleAsync(BuildProcessingEvalSetCommand message, CancellationToken ct)
    {
        var request = message.Request;

        return (await reprocessing.BuildEvalSetAsync(request, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostRerunModel>> HandleAsync(RerunPostProcessingCommand message, CancellationToken ct)
    {
        return (await reprocessing.RerunAsync(message.Request, ct)).ToAppResult();
    }
}
