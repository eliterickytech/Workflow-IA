using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>Cobre a composicao pura do PATH aumentado: tool dirs na frente, sem
/// duplicar (case-insensitive), preservando o PATH atual.</summary>
public class UserToolPathsComposeTests
{
  [Fact]
  public void Compose_PrependsToolDirs_ToCurrentPath()
  {
    var result = UserToolPaths.Compose("C:\\Windows;C:\\Windows\\System32", new[] { "C:\\node", "C:\\dotnet" });

    Assert.Equal("C:\\node;C:\\dotnet;C:\\Windows;C:\\Windows\\System32", result);
  }

  [Fact]
  public void Compose_NullCurrentPath_ReturnsToolDirsOnly()
  {
    var result = UserToolPaths.Compose(null, new[] { "C:\\node" });

    Assert.Equal("C:\\node", result);
  }

  [Fact]
  public void Compose_DoesNotDuplicate_WhenAlreadyPresent_CaseInsensitive()
  {
    var result = UserToolPaths.Compose("c:\\node;C:\\Windows", new[] { "C:\\NODE", "C:\\dotnet" });

    Assert.Equal("C:\\dotnet;c:\\node;C:\\Windows", result);
  }

  [Fact]
  public void Compose_EmptyToolDirs_ReturnsCurrentPath()
  {
    var result = UserToolPaths.Compose("C:\\Windows", Array.Empty<string>());

    Assert.Equal("C:\\Windows", result);
  }
}
