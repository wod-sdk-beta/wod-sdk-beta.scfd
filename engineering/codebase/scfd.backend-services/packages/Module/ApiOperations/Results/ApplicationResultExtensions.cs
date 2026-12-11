using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;

internal static class ApplicationResultExtensions
{
    internal static AppResult<T> ToAppResult<T>(this Result<T> result) where T : notnull
    {
        return result.Match(value => AppResult<T>.Ok(value), error => AppResult<T>.Fail(error));
    }
}
