using AwesomeAssertions;
using YamlDotNet.RepresentationModel;

namespace Scfd.Tests.E2E;

/// <summary>The shipped local Compose files and the env example, read without Docker.</summary>
public sealed class LocalComposeFilesTests
{
    [Theory]
    [InlineData("docker-compose.yml")]
    [InlineData("local-lanes/compose.yml")]
    public void ComposeFile_ShouldRequireEverySettingTheHostCannotStartWithout(string file)
    {
        var environment = HostEnvironment(file);

        environment.Should().ContainKeys("DB_CONNECTION", "Scfd__Operator__ApiKey", "Scfd__Assets__Files__BaseAddress", "Scfd__Assets__Files__ApiKey");
        environment["Scfd__Assets__Files__BaseAddress"].Should().StartWith("${SCFD_FILES_URL:?", "an empty address stops Compose with its own message");
        environment["Scfd__Assets__Files__ApiKey"].Should().Be("${SCFD_FILES_KEY:-}");
    }

    [Fact]
    public void EnvExample_ShouldLeaveTheFilesAddressForTheOperatorToSet()
    {
        var settings = File.ReadLines(DeploymentPath(".env.example")).Where(line => line.StartsWith("SCFD_FILES_URL=", StringComparison.Ordinal));

        settings.Should().Equal(["SCFD_FILES_URL="], "a placeholder address names no service, so the host restarts for ever");
    }

    /// <summary>Reads the host service's environment block of a Compose file.</summary>
    private static Dictionary<string, string> HostEnvironment(string file)
    {
        var yaml = new YamlStream();
        using var reader = File.OpenText(DeploymentPath(file));
        yaml.Load(reader);
        var environment = (YamlMappingNode)yaml.Documents[0].RootNode["services"]["scfd"]["environment"];

        return environment.Children.ToDictionary(pair => ((YamlScalarNode)pair.Key).Value!, pair => ((YamlScalarNode)pair.Value).Value!);
    }

    private static string DeploymentPath(string file)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "engineering", "deployment", file);

            if (File.Exists(path))
                return path;
        }

        throw new FileNotFoundException($"engineering/deployment/{file} was not found above the test output.");
    }
}
