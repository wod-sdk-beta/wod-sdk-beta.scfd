using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api.Configurations;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Holds the OpenAI processing models to the settings files the host loads last.</summary>
public sealed class ProcessingModelsConfigurationTests
{
    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Target.json")]
    [InlineData("appsettings.Local.json")]
    public void ProcessingModels_ShouldRegister_WhenTheKeyIsInTheTargetSettingsFile(string file)
    {
        var root = Directory.CreateTempSubdirectory("scfd-processing-models-");

        try
        {
            File.WriteAllText(Path.Combine(root.FullName, file),
                """{"Scfd":{"Processing":{"OpenAi":{"ApiKey":"not-a-key","Models":["test-model"]}}}}""");
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(Program).Assembly.GetName().Name, EnvironmentName = "Development", ContentRootPath = root.FullName,
                // The developer's own file is read only when the launch profile asks for it.
                Args = ["--LOCAL_SETTINGS=true"],
            });

            builder.Configure();

            builder.Services.Should().Contain(service => service.ServiceType == typeof(IChatClient) && Equals(service.ServiceKey, "test-model"),
                $"a key in {file} reaches the host");
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
