# WoD.Sdk.Beta.Be.Scfd.Hosting

The shared SCFD HTTP host provides API-key access, tenant isolation, controller routes, startup migration and
health. The generic service and the source host both reference this package.

```csharp
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using WoD.Sdk.Beta.Be.Observability.Logging;

ExceptionOutput.ReportCrashesWithoutMessages();

var builder = WebApplication.CreateBuilder(args);
builder.Configure();
// Register named-source packages and configured integration providers here, explicitly.
var app = builder.Build();
await app.ConfigureAsync();
app.Run();
```

The shared host binds HTTP requests, resolves callers and dispatches typed operations to the SCFD module.
Named-source registration runs after `Configure`, so explicit transport bindings take precedence over generic defaults.
The generic web readers are registered and serve no source: a host that wants one calls `BindGenericReaders`
([reader binding](../Module/Engine/engine.md#reader-binding)).

## Startup

- `Configure` lays the SDK boot floor first, before any domain seam; it reads `appsettings.Target.json`, which a
  target mounts, and on a local run `appsettings.Local.json`.
- `Configure(defaults)` applies the host's own SDK API defaults after SCFD's, such as `SpaHosting` for the app bundle it
  serves.
- The connection string is `DB_CONNECTION`, which wins over `DatabaseSettings:ConnectionString`.
- A deployed host verifies the migration levels and the store at startup; a local run migrates the store.
- `Configure` keeps exception messages out of every log and span; `ReportCrashesWithoutMessages` does the same for a
  process that ends on an exception (`engineering/engineering.md` § Exceptions in outputs).
- Declaring a publisher uploads its logo to Files, so `Configure` binds the Files client (`WoD.Sdk.Beta.Be.Files.Client`)
  from `Scfd:Assets:Files` (`BaseAddress`, and `ApiKey` or `Identity`). A host with no Files binding is refused at startup;
  a test host calls `AddFakeFiles()` from `WoD.Sdk.Beta.Be.Files.Testing`.

## Access policies

- `harvest:operator` takes a live operator whatever scopes it holds: the operator key, an operator's console session or
  an operator service grant; no tenant caller satisfies it.
- `harvest:manage-sources` takes `sources:manage` held by the operator; it guards the source writes over HTTP: the catalog
  switches and a host's reading pace.
