using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Web.ErrorMapping;

namespace WoD.Sdk.Beta.Be.Web.ExceptionHandling.Factories;

/// <summary>Creates the standard problem body with each field path in the casing of the JSON body.</summary>
/// <param name="statusMapper">Maps an error to its HTTP status.</param>
/// <param name="messageMapper">Maps an error to its message.</param>
/// <param name="fieldMessageMapper">Maps a field error to its message.</param>
internal sealed partial class FieldPathProblemDetailsFactory(
    IErrorHttpStatusCodeMapper statusMapper,
    IErrorMessageMapper messageMapper,
    IFieldErrorMessageMapper fieldMessageMapper) : IAppErrorProblemDetailsFactory
{
    private const string ErrorsExtension = "errors";

    private readonly AppErrorProblemDetailsFactory _inner = new(statusMapper, messageMapper, fieldMessageMapper);

    /// <inheritdoc />
    public Microsoft.AspNetCore.Mvc.ProblemDetails Create(AppError error, HttpContext httpContext)
    {
        var problem = _inner.Create(error, httpContext);

        if (problem.Extensions.TryGetValue(ErrorsExtension, out var value) && value is IReadOnlyList<FieldError> failures)
        {
            problem.Extensions[ErrorsExtension] = failures
                .Select(failure => failure with { Property = ToWirePath(failure.Property), Params = ToWire(failure.Params) }).ToArray();
            // A caller that reads only the detail still learns what to change.
            problem.Detail = failures.Sentences();
        }

        return problem;
    }

    /// <summary>Returns the operands with each word of its own, an <see cref="ErrorText"/>, as its key.</summary>
    /// <param name="operands">The operands the rule published.</param>
    private static IReadOnlyDictionary<string, object>? ToWire(IReadOnlyDictionary<string, object>? operands)
    {
        return operands is null || !operands.Values.Any(value => value is ErrorText)
            ? operands
            : operands.ToDictionary(entry => entry.Key, entry => entry.Value is ErrorText word ? word.Key : entry.Value, StringComparer.Ordinal);
    }

    /// <summary>Returns a member path in camelCase, such as <c>schedules[0].timeZone</c>.</summary>
    /// <param name="path">The path as the validator or the binder names it.</param>
    internal static string ToWirePath(string path)
    {
        return string.IsNullOrEmpty(path) ? string.Empty : MemberName().Replace(path, member => JsonNamingPolicy.CamelCase.ConvertName(member.Value));
    }

    /// <summary>Matches a member's name; a key in brackets is the caller's own text and stays as sent.</summary>
    [GeneratedRegex(@"(?<=^|\.)[^.\[\]]+(?=$|[.\[])(?![^\[]*\])")]
    private static partial Regex MemberName();
}
