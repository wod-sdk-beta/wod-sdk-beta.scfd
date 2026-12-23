#!/usr/bin/env bash
# Restores the packed nupkgs in a throwaway consumer, as a product would take them, and compiles a composition root
# that wires both forms behind the contract plus the test kit, names a type of the registry-neutral Collection
# contract and checks that the registry sync API ships in Scfd.Module. A private packages folder keeps the local
# versions out of the machine's NuGet cache.
#
#   pack-smoke.sh <artifact-dir> <version>
set -euo pipefail

artifacts=$(cd "${1:?usage: pack-smoke.sh <artifact-dir> <version>}" && pwd)
version=${2:?pass the packed version}
backend=$(cd "$(dirname "$0")/../codebase/scfd.backend-services" && pwd)
files_version=$(dotnet msbuild "$backend/packages/Module/WoD.Sdk.Beta.Be.Scfd.Module.csproj" -nologo -getProperty:FilesSdkVersion)
: "${files_version:?FilesSdkVersion is missing from the backend package pins}"

consumer=$(mktemp -d)
trap 'rm -rf "$consumer"' EXIT

cat > "$consumer/nuget.config" <<XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$artifacts" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="wod-sdk-beta" value="https://nuget.pkg.github.com/wod-sdk-beta/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <wod-sdk-beta>
      <add key="Username" value="wod" />
      <add key="ClearTextPassword" value="%WOD_PACKAGES_TOKEN%" />
    </wod-sdk-beta>
  </packageSourceCredentials>
  <packageSourceMapping>
    <packageSource key="local">
      <package pattern="WoD.Sdk.Beta.Be.Scfd.*" />
    </packageSource>
    <packageSource key="wod-sdk-beta">
      <package pattern="WoD.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
XML

cat > "$consumer/Consumer.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="WoD.Sdk.Beta.Be.Files.Testing" Version="[$files_version]" />
    <PackageReference Include="WoD.Sdk.Beta.Be.Scfd.Module" Version="[$version]" />
    <PackageReference Include="WoD.Sdk.Beta.Be.Scfd.Hosting" Version="[$version]" />
    <PackageReference Include="WoD.Sdk.Beta.Be.Scfd.Client" Version="[$version]" />
    <PackageReference Include="WoD.Sdk.Beta.Be.Scfd.Testing" Version="[$version]" />
    <PackageReference Include="WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions" Version="[$version]" />
  </ItemGroup>
</Project>
XML

cat > "$consumer/Program.cs" <<CS
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Runs;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

// Bind the public sync entry point without opening a database connection.
Func<IServiceProvider, CancellationToken, Task<Result<ContentPackageSyncSummary>>> sync =
    ScfdContentPackageSyncStartupExtensions.SyncScfdContentPackagesAsync;
var module = typeof(ScfdModuleAssembly).Assembly;
if (sync.Method.Module.Assembly != module || typeof(ContentPackageSyncSummary).Assembly != module)
    throw new InvalidOperationException("Scfd.Module must own content package sync and its summary.");

var formOne = new ServiceCollection().AddLogging();
formOne.AddFakeFiles();
formOne.AddScfd().Configure(options => options.ConnectionString = "Host=localhost;Database=harvest");
formOne.AddScfdFetching();
formOne.AddScfdReaders();
formOne.AddScfdExtraction();
formOne.AddScfdPosts();
formOne.AddScfdDelivery();
formOne.AddScfdEngine();

var formThree = new ServiceCollection();
formThree.AddScfdClient(options => options.BaseAddress = new Uri("https://service.example.test/"));
formThree.AddScfdDataClient();
formThree.AddScfdRunClient();

foreach (var collection in new[] { formOne, formThree })
{
    using var provider = collection.BuildServiceProvider(validateScopes: true);
    using var scope = provider.CreateScope();
    scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    scope.ServiceProvider.GetRequiredService<IRunBroker>();
    scope.ServiceProvider.GetRequiredService<IPostBroker>();
    scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
}

Console.WriteLine(\$"pack smoke: {nameof(RegistrationBrokerConformance)}, {nameof(PostDeliveryBrokerConformance)} and {nameof(RunBrokerConformance)}; all brokers resolve in both packed forms over the Collection contract ({nameof(ICaptureReader)})");
CS

# No HTTP cache: a core version published minutes ago must resolve, not a cached index that predates it.
dotnet restore "$consumer/Consumer.csproj" --configfile "$consumer/nuget.config" \
  --packages "$consumer/packages" --no-http-cache -v quiet
dotnet build "$consumer/Consumer.csproj" --no-restore -nologo -v quiet
dotnet "$consumer/bin/Debug/net11.0/Consumer.dll"
