#!/usr/bin/env bash
# Restores the packed nupkgs in a throwaway consumer, as a product would take them, and compiles a composition root
# that wires both forms behind the contract plus the test kit, and names a type of the registry-neutral Collection
# contract the SCFD family builds on. A private packages folder keeps the local versions out of the machine's NuGet
# cache.
#
#   pack-smoke.sh <artifact-dir> <version>
set -euo pipefail

artifacts=$(cd "${1:?usage: pack-smoke.sh <artifact-dir> <version>}" && pwd)
version=${2:?pass the packed version}

consumer=$(mktemp -d)
trap 'rm -rf "$consumer"' EXIT

cat > "$consumer/nuget.config" <<XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$artifacts" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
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
    <PackageReference Include="WoW2.Sdk.Beta.Be.Scfd.Module" Version="$version" />
    <PackageReference Include="WoW2.Sdk.Beta.Be.Scfd.Hosting" Version="$version" />
    <PackageReference Include="WoW2.Sdk.Beta.Be.Scfd.Client" Version="$version" />
    <PackageReference Include="WoW2.Sdk.Beta.Be.Scfd.Testing" Version="$version" />
    <PackageReference Include="WoW2.Sdk.Beta.Be.Scfd.Collection.Abstractions" Version="$version" />
  </ItemGroup>
</Project>
XML

cat > "$consumer/Program.cs" <<CS
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Client;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Readers;

var formOne = new ServiceCollection().AddLogging();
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
dotnet restore "$consumer/Consumer.csproj" --packages "$consumer/packages" --no-http-cache -v quiet
dotnet build "$consumer/Consumer.csproj" --no-restore -nologo -v quiet
dotnet "$consumer/bin/Debug/net11.0/Consumer.dll"
