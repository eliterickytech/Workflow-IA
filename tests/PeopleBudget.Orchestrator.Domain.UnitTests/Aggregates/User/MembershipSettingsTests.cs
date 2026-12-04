using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.User;

public class MembershipSettingsTests
{
  private static TrackerCredentials NewTracker()
    => TrackerCredentials.Create(ETrackerProvider.Jira, "u", "h", "o", "p", "enc", "1234");

  private static RepositoryCredentials NewRepository()
    => RepositoryCredentials.Create(ERepositoryProvider.GitHub, "u", "h", "o", "enc", "5678");

  // -- MembershipSettings.Create ------------------------------------------------
  // Os caminhos de subprojetos sairam daqui (viraram projects[].subProjectPaths[]);
  // Settings so guarda credenciais de tracker e repositorio.

  [Fact]
  public void Create_WithNullCredentials_YieldsNulls()
  {
    var sut = MembershipSettings.Create(null, null);

    Assert.Null(sut.Tracker);
    Assert.Null(sut.Repository);
  }

  [Fact]
  public void Create_WithCredentials_KeepsThem()
  {
    var sut = MembershipSettings.Create(NewTracker(), NewRepository());

    Assert.NotNull(sut.Tracker);
    Assert.NotNull(sut.Repository);
  }

  // -- IsComplete (todos os ramos) ----------------------------------------------

  [Fact]
  public void IsComplete_TrueOnlyWhenTrackerAndRepositoryPresent()
  {
    Assert.True(MembershipSettings.Create(NewTracker(), NewRepository()).IsComplete);
  }

  [Fact]
  public void IsComplete_FalseWhenBothMissing()
  {
    Assert.False(MembershipSettings.Create(null, null).IsComplete);
  }

  [Fact]
  public void IsComplete_FalseWhenOnlyTrackerPresent()
  {
    Assert.False(MembershipSettings.Create(NewTracker(), null).IsComplete);
  }

  [Fact]
  public void IsComplete_FalseWhenOnlyRepositoryPresent()
  {
    Assert.False(MembershipSettings.Create(null, NewRepository()).IsComplete);
  }

  // -- TrackerCredentials --------------------------------------------------------

  [Fact]
  public void TrackerCredentials_Create_TrimsAndSetsAllFields()
  {
    var sut = TrackerCredentials.Create(
      ETrackerProvider.AzureDevOps, "  user  ", "  host  ", "  org  ", "  proj  ", "enc", "1234");

    Assert.Equal(ETrackerProvider.AzureDevOps, sut.Provider);
    Assert.Equal("user", sut.User);
    Assert.Equal("host", sut.Host);
    Assert.Equal("org", sut.Organization);
    Assert.Equal("proj", sut.Project);
    Assert.Equal("enc", sut.PatEncrypted);
    Assert.Equal("1234", sut.PatLast4);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void TrackerCredentials_Create_BlankOptionalsBecomeNull(string? blank)
  {
    var sut = TrackerCredentials.Create(
      ETrackerProvider.Linear, "user", blank, blank, blank, "enc", null);

    Assert.Null(sut.Host);
    Assert.Null(sut.Organization);
    Assert.Null(sut.Project);
    Assert.Null(sut.PatLast4);
  }

  // -- RepositoryCredentials -----------------------------------------------------

  [Fact]
  public void RepositoryCredentials_Create_TrimsAndSetsAllFields()
  {
    var sut = RepositoryCredentials.Create(
      ERepositoryProvider.Bitbucket, "  user  ", "  host  ", "  org  ", "enc", "5678");

    Assert.Equal(ERepositoryProvider.Bitbucket, sut.Provider);
    Assert.Equal("user", sut.User);
    Assert.Equal("host", sut.Host);
    Assert.Equal("org", sut.Organization);
    Assert.Equal("enc", sut.PatEncrypted);
    Assert.Equal("5678", sut.PatLast4);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void RepositoryCredentials_Create_BlankOptionalsBecomeNull(string? blank)
  {
    var sut = RepositoryCredentials.Create(
      ERepositoryProvider.GitHub, "user", blank, blank, "enc", null);

    Assert.Null(sut.Host);
    Assert.Null(sut.Organization);
    Assert.Null(sut.PatLast4);
  }
}
