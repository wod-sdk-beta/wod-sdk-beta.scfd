using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Client.Registration;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Delivery;

/// <summary>Sends every SCFD client call and maps the answer onto the contract's result.</summary>
internal static class ScfdDataHttp
{
    internal static async Task<Result<T>> SendAsync<T>(
        HttpClient http,
        HttpMethod method,
        string path,
        object? body,
        CancellationToken ct) where T : notnull
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptionsConstants.Default);
            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
            {
                var envelope = await response.Content.ReadFromJsonAsync<DataEnvelope<T>>(JsonOptionsConstants.Default, ct);

                return envelope is { Data: { } data } ? Result<T>.Ok(data)
                    : Result<T>.Fail(AppErrorFactory.SerializationFailed("The SCFD service answered without data."));
            }

            ProblemBody? problem = null;

            // An unknown charset in the answer's content type throws InvalidOperationException.
            try { problem = await response.Content.ReadFromJsonAsync<ProblemBody>(JsonOptionsConstants.Default, ct); }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException) { }

            var message = problem?.Detail ?? problem?.Title ?? $"The SCFD service answered {(int)response.StatusCode}.";
            var error = response.StatusCode switch
            {
                HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity when Fields(problem) is { Length: > 0 } fields =>
                    ValidationError.From(fields) with { Message = message },
                HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => AppErrorFactory.Validation(message),
                HttpStatusCode.Unauthorized => AppErrorFactory.Unauthorized(message),
                HttpStatusCode.Forbidden => AppErrorFactory.Forbidden(message),
                HttpStatusCode.NotFound => AppErrorFactory.NotFound(message),
                HttpStatusCode.Conflict => AppErrorFactory.Conflict(message),
                _ => AppErrorFactory.ExternalUnavailable(message),
            };

            return Result<T>.Fail(problem?.MessageKey is { Length: > 0 } key ? error.WithMessageKey(key, ProblemParams.Read(problem.Params)) : error);
        }
        catch (HttpRequestException) { return Result<T>.Fail(AppErrorFactory.ExternalUnavailable("The SCFD service is unreachable.")); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Result<T>.Fail(AppErrorFactory.ExternalUnavailable("The SCFD service timed out.")); }
        catch (JsonException exception) { return Result<T>.Fail(AppErrorFactory.SerializationFailed("The SCFD service answered malformed JSON.", exception)); }
    }

    private static FieldError[] Fields(ProblemBody? problem)
    {
        return [.. (problem?.Errors ?? []).OfType<ProblemFieldBody>().Select(field => field.ToFieldError())];
    }
}
