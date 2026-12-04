using UserAggregate = global::PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.User;

public class UserResolvedToolPathsTests
{
  [Fact]
  public void Create_StartsWithEmptyResolvedToolPaths()
  {
    var sut = UserAggregate.Create();

    Assert.Empty(sut.ResolvedToolPaths);
  }

  [Fact]
  public void SetResolvedToolPaths_NormalizesKeysToLowercase_AndTrimsValues()
  {
    var sut = UserAggregate.Create();

    sut.SetResolvedToolPaths(new Dictionary<string, string>
    {
      ["COPILOT"] = @"  C:\x\copilot.cmd  ",
      ["Node"] = @"C:\x\node.exe",
    });

    Assert.Equal(@"C:\x\copilot.cmd", sut.ResolvedToolPaths["copilot"]);
    Assert.Equal(@"C:\x\node.exe", sut.ResolvedToolPaths["node"]);
  }

  [Fact]
  public void SetResolvedToolPaths_DropsBlankValues()
  {
    var sut = UserAggregate.Create();

    sut.SetResolvedToolPaths(new Dictionary<string, string>
    {
      ["copilot"] = @"C:\x\copilot.cmd",
      ["gemini"] = "   ",
    });

    Assert.True(sut.ResolvedToolPaths.ContainsKey("copilot"));
    Assert.False(sut.ResolvedToolPaths.ContainsKey("gemini"));
  }

  [Fact]
  public void SetResolvedToolPaths_Replaces_PreviousMap()
  {
    var sut = UserAggregate.Create();

    sut.SetResolvedToolPaths(new Dictionary<string, string> { ["node"] = @"C:\old\node.exe" });
    sut.SetResolvedToolPaths(new Dictionary<string, string> { ["node"] = @"C:\new\node.exe" });

    Assert.Single(sut.ResolvedToolPaths);
    Assert.Equal(@"C:\new\node.exe", sut.ResolvedToolPaths["node"]);
  }
}
