using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Factories;

namespace WoD.Sdk.Beta.Be.Web.ExceptionHandling;

/// <summary>Maps what model binding refused to the validation error every other field failure is.</summary>
internal static class ModelStateErrorMapper
{
    private const char JsonRoot = '$';

    /// <summary>Returns the problem response of a request whose model state is invalid.</summary>
    /// <param name="context">The action's context.</param>
    internal static IActionResult ToResult(ActionContext context)
    {
        var problem = context.HttpContext.RequestServices.GetRequiredService<IAppErrorProblemDetailsFactory>()
            .Create(ToError(context), context.HttpContext);

        return new ObjectResult(problem) { StatusCode = problem.Status };
    }

    /// <summary>Returns one field error per refused value; an unreadable body is named once.</summary>
    /// <param name="context">The action's context.</param>
    internal static ValidationError ToError(ActionContext context)
    {
        var parameters = context.ActionDescriptor.Parameters.ToLookup(
            parameter => parameter.BindingInfo?.BindingSource == BindingSource.Body, parameter => parameter.BindingInfo?.BinderModelName ?? parameter.Name);
        var refused = context.ModelState.Where(entry => entry.Value is { Errors.Count: > 0 }).ToList();
        var isBodyNamed = refused.Exists(entry => entry.Key.StartsWith(JsonRoot));
        List<FieldError> failures = [];

        foreach (var (key, entry) in refused)
        {
            var isBody = key.Length == 0 || parameters[true].Contains(key, StringComparer.OrdinalIgnoreCase);

            // The binder repeats an unread body under the name of the action's parameter.
            if (isBody && isBodyNamed)
                continue;

            isBodyNamed |= isBody;
            var isMissing = isBody || (entry!.RawValue is null && parameters[false].Contains(key, StringComparer.OrdinalIgnoreCase));
            var text = isMissing ? RequestErrorTexts.ValueMissing : RequestErrorTexts.ValueInvalid;
            failures.AddRange(entry!.Errors.Select(error => new FieldError
            {
                Property = isBody ? string.Empty : PathOf(key),
                Message = string.IsNullOrEmpty(error.ErrorMessage) ? text.Text : error.ErrorMessage,
                Code = text.Key,
            }));
        }

        return ValidationError.From(failures);
    }

    // A JSON path starts at the body's root: `$.schedules[0].every`.
    private static string PathOf(string key)
    {
        return key.StartsWith(JsonRoot) ? key[1..].TrimStart('.') : key;
    }
}
