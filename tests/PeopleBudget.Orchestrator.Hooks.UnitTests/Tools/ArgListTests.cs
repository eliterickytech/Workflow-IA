using PeopleBudget.Orchestrator.Hooks.Application.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

public class ArgListTests
{
  [Fact]
  public void Parses_command_options_and_switches()
  {
    var args = new ArgList(["request-approval", "--issue", "RIC-76", "--poll-interval", "1.0", "--force"]);

    Assert.Equal("request-approval", args.Command);
    Assert.Equal("RIC-76", args.Get("issue"));
    Assert.Equal(1.0, args.GetDouble("poll-interval", -1));
    Assert.True(args.Flag("force"));
    Assert.True(args.Has("issue"));
    Assert.False(args.Flag("summary"));
  }

  [Fact]
  public void Missing_option_returns_null_and_fallback()
  {
    var args = new ArgList(["--page", "3"]);

    Assert.Null(args.Get("missing"));
    Assert.Equal("def", args.GetOr("missing", "def"));
    Assert.Equal(3, args.GetInt("page", 1));
    Assert.Equal(1, args.GetInt("page-size", 1));
    Assert.Null(args.Command);
  }

  [Fact]
  public void Switch_before_option_is_treated_as_flag()
  {
    var args = new ArgList(["--table", "--status", "AwaitingApproval"]);

    Assert.True(args.Flag("table"));
    Assert.Equal("AwaitingApproval", args.Get("status"));
  }
}
