# WoD.Sdk.Beta.Be.Scfd.Client

Forms 2 and 3 of SCFD: the contract's brokers over the running SCFD service's HTTP API. The product changes form
by configuration with `AddScfdClient(…)` in its composition root.

```bash
dotnet add package WoD.Sdk.Beta.Be.Scfd.Client --prerelease
```

```csharp
services.AddScfdClient(options =>
{
    options.BaseAddress = new Uri("https://scfd.example.com/");
    options.ApiKey = secrets["Scfd:ApiKey"]; // hv_…, scoped to what the product does
});
services.AddScfdDataClient(); // Client.Delivery: IPostBroker, IDeliveryBroker
services.AddScfdRunClient();  // Client.Runs: IRunBroker
services.AddScfdContentSourceClient(); // Client.Sources: IContentSourceOverviewBroker
services.AddScfdSubjectClient(); // Client.Subjects: ISubjectsBroker, under posts:read
```

A service that trusts the same Identity issuer as SCFD sends a client-credentials token instead of an API key:

```csharp
services.AddScfdClient(options =>
{
    options.BaseAddress = new Uri("https://scfd.example.com/");
    options.Identity = new()
    {
        TokenEndpoint = new Uri("https://identity.example.com/connect/token"),
        ClientId = "events",
        ClientSecret = secrets["Scfd:ClientSecret"],
        Scope = "harvest.events-read",
    };
});
services.AddScfdDataClient(); // takes the same token
```

`Identity` takes the be sdk's OAuth2 settings: token endpoint, client id, `ClientSecret` or `ClientPrivateKey` (exactly
one), resource and scope. The client acts as itself with `client_credentials`; the be sdk handler fetches, caches and
renews every token. The resource defaults to `BaseAddress` with its trailing slash, the audience SCFD accepts. Set
`ApiKey` or `Identity`, not both. Take `ApiKey` from a secret store, never from a settings file in a repository.

Every other `AddScfd…Client` call takes the settings and credential of `AddScfdClient`, before or after it.

- `IContentSourceDirectoryBroker` — the sources that are on and their publishers, as search filters. Registered by
  `AddScfdClient` and available with the `posts:read` scope.
- `IRealEstateSearchBroker` — `SearchListingsAsync` on the real-estate host's category routes. Registered by
  `AddScfdRealEstateClient` with its own URL and credential.
- `IRegistrationBroker` — tenants, API keys, sources, publishers, pipelines; sent with the key in
  `X-Api-Key`. It maps the service's problems back onto the contract: 400 `Validation`, 401 `Unauthorized`, 403
  `Forbidden`, 404 `NotFound`, 409 `Conflict`; an unreachable, timed-out or failing service is `ExternalUnavailable`.
  Branch on `error.MessageKey()`, such as `pipelines.not_found`, never on the message: the keys are in the contract's `*ErrorTexts`.
- `IRunBroker` — pipeline executions, what each step of a run did, cancellation, pause controls, host health and a
  source host's reading pace. `GetAllAsync` answers a read outside its bounds as `Validation` without sending it.
- `IContentSourceOverviewBroker` — the console's per-source overview, a source's posts and a post's revisions.
- `IPostBroker` — post queries and operator-only ingestion and merge controls.
- `IDeliveryBroker` — tenant-owned subscriptions and pull cursors; replaying a cursor replays its stable event IDs.
- `ISubjectsBroker` — subjects: the list by page and the search, a subject's timeline, its posts per year,
  the calendar and the subject change feed, whose cursor replays like a pull cursor.
