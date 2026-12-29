using System.Data.Common;
using System.Text;
using System.Text.Json;
using Scfd.Api.Configurations;
using Scfd.Api.Subscriptions.Models;
using Scfd.Api.Subscriptions.Services;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace Scfd.Api.Subscriptions;

/// <summary>Answers <c>subscriptions</c>: lists, changes, previews, diffs, explains and adopts selectors.</summary>
/// <remarks>Described in <c>scfd.backend-services/service/Scfd.Api/Subscriptions/subscriptions.md</c>.</remarks>
public static class SubscriptionsVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "subscriptions";

    private const int ResultLineLimit = 16 * 1024;

    private const string Usage = """
        Usage: subscriptions list [--tenant <slug>]
               subscriptions show --subscription <id|name> [--tenant <slug>]
               subscriptions selector --subscription <id|name> [--tenant <slug>] [--set '<selector json>'] [--since <yyyy-mm-dd>] [--by <who>]
               subscriptions state --subscription <id|name> [--tenant <slug>] --state <active|suspended|archived>
               subscriptions preview --subscription <id|name> [--tenant <slug>] [--since <date>] [--samples <n>]
               subscriptions diff --subscription <id|name> [--tenant <slug>] --against <filter key> [--since <date>] [--limit <n>] [--counts-only] [--pending]
               subscriptions explain --subscription <id|name> [--tenant <slug>] --post <id>
               subscriptions adopt --into <id|name> --from <id>[,<id>...] [--tenant <slug>] [--dry-run]
        """;

    /// <summary>Runs the verb over the host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb's name.</param>
    /// <param name="output">Standard output: the result line only.</param>
    /// <param name="error">Standard error: the report.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> arguments, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!SubscriptionsRequest.TryParse(arguments, out var request, out var problem))
        {
            if (problem is not null)
                await error.WriteLineAsync("subscriptions: " + problem);
            await error.WriteLineAsync(Usage);

            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var lookup = new SubscriptionLookupService(delivery, scope.ServiceProvider.GetRequiredService<IRegistrationBroker>(), ct);

        try
        {
            object result = await DispatchAsync(request, scope.ServiceProvider, delivery, lookup, error, ct);
            await WriteResultAsync(result, output, error);

            return 0;
        }
        catch (VerbRefusal refusal)
        {
            await error.WriteLineAsync($"subscriptions {request.Command}: {refusal.Message}");

            return 1;
        }
        catch (DbException)
        {
            await error.WriteLineAsync("The store could not be reached. Check the SCFD migrations.");

            return 1;
        }
    }

    /// <summary>Runs the command in its subject's service; every command but list names a subscription.</summary>
    private static async Task<object> DispatchAsync(SubscriptionsRequest request, IServiceProvider services, IDeliveryBroker delivery,
        SubscriptionLookupService lookup, TextWriter error, CancellationToken ct)
    {
        var records = new SubscriptionRecordVerbService(delivery, lookup, error, ct);
        if (request.Command == "list")
            return await records.ListAsync(request);

        var tenant = await lookup.FindTenantAsync(request.Tenant);
        var subscription = await lookup.FindAsync(request.Subscription!, tenant);
        var selectors = new SubscriptionSelectorVerbService(services, delivery, error, ct);
        switch (request.Command)
        {
            case "show":
                return await records.ShowAsync(subscription);
            case "state":
                return await records.StateAsync(subscription, request.Status!.Value);
            case "adopt":
                return await selectors.AdoptAsync(subscription, request);
        }

        var selector = SubscriptionLookupService.RequireSelector(subscription);
        var verdicts = new SubscriptionVerdictVerbService(services, error, ct);

        return request.Command switch
        {
            "selector" => await selectors.SelectorAsync(subscription, selector, request),
            "preview" => await verdicts.PreviewAsync(subscription, selector, request),
            "diff" => await verdicts.DiffAsync(subscription, request),
            _ => await verdicts.ExplainAsync(subscription, request.Post!.Value),
        };
    }

    private static async Task WriteResultAsync(object result, TextWriter output, TextWriter error)
    {
        string line = JsonSerializer.Serialize(result, JsonOptionsConstants.Default);
        int bytes = Encoding.UTF8.GetByteCount(line);
        if (bytes > ResultLineLimit)
            await error.WriteLineAsync($"The result line is {bytes} bytes; Wheelhouse keeps a last line whole only up to {ResultLineLimit / 1024} KiB. Lower --limit or --samples.");
        await output.WriteLineAsync(line);
    }
}
