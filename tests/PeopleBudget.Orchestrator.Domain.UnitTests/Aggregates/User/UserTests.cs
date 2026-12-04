using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

// O segmento de namespace `User` colide com a classe `User`; usamos alias
// global para referenciar o aggregate sem ambiguidade.
using UserAggregate = global::PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.User;

public class UserTests
{
  private static UserProjectMembership NewMembership(
    ProjectId? projectId = null,
    string email = "user@x.com",
    string? passwordHash = "hash",
    string? googleId = null,
    string displayName = "User X")
    => UserProjectMembership.Create(
         projectId ?? ProjectId.CreateNew(), email, passwordHash, googleId, displayName);

  // -- Factories --------------------------------------------------------------

  [Fact]
  public void Create_SetsIdAndCreatedAt_AndEmptyState()
  {
    var sut = UserAggregate.Create();

    Assert.NotNull(sut.Id);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.True((DateTime.UtcNow - sut.CreatedAt).TotalMinutes < 1);
    Assert.Empty(sut.Projects);
    // Os provedores LLM sao por vinculo (projects[].llmProviders[]), nao mais no
    // nivel pessoa; no User so resta a preferencia DefaultLlmProviderId.
    Assert.Null(sut.DefaultLlmProviderId);
    Assert.Equal(0, sut.MembershipCount);
    Assert.Equal(string.Empty, sut.PrimaryEmail);
    Assert.Equal(string.Empty, sut.PrimaryDisplayName);
    Assert.False(sut.AnyActive);
  }

  [Fact]
  public void CreateWithMembership_AddsTheMembership()
  {
    var membership = NewMembership();

    var sut = UserAggregate.CreateWithMembership(membership);

    Assert.Single(sut.Projects);
    Assert.Contains(membership, sut.Projects);
    Assert.Equal(1, sut.MembershipCount);
  }

  [Fact]
  public void CreateLocal_BuildsLocalMembership()
  {
    var sut = UserAggregate.CreateLocal("Local@X.com", "Local Name", "the-hash");

    var m = Assert.Single(sut.Projects);
    Assert.Equal("local@x.com", m.Email);
    Assert.Equal("Local Name", m.DisplayName);
    Assert.Equal("the-hash", m.PasswordHash);
    Assert.Null(m.GoogleId);
    Assert.Equal("local@x.com", sut.PrimaryEmail);
    Assert.Equal("Local Name", sut.PrimaryDisplayName);
  }

  [Fact]
  public void CreateGoogle_BuildsGoogleMembership_NoPassword()
  {
    var sut = UserAggregate.CreateGoogle("google-123", "G@X.com", "Google Name");

    var m = Assert.Single(sut.Projects);
    Assert.Equal("google-123", m.GoogleId);
    Assert.Null(m.PasswordHash);
    Assert.Equal("g@x.com", m.Email);
  }

  // -- Membership management ----------------------------------------------------

  [Fact]
  public void AddMembership_AppendsMembership()
  {
    var sut = UserAggregate.Create();

    sut.AddMembership(NewMembership());
    sut.AddMembership(NewMembership(email: "b@x.com"));

    Assert.Equal(2, sut.MembershipCount);
  }

  [Fact]
  public void MembershipByEmail_FindsCaseInsensitive_AndTrims()
  {
    var sut = UserAggregate.CreateWithMembership(NewMembership(email: "Person@X.com"));

    var found = sut.MembershipByEmail("  PERSON@x.COM  ");

    Assert.NotNull(found);
    Assert.Equal("person@x.com", found!.Email);
  }

  [Fact]
  public void MembershipByEmail_WhenAbsent_ReturnsNull()
  {
    var sut = UserAggregate.CreateWithMembership(NewMembership(email: "a@x.com"));

    Assert.Null(sut.MembershipByEmail("missing@x.com"));
  }

  [Fact]
  public void MembershipByProject_FindsByProjectId()
  {
    var pid = ProjectId.CreateNew();
    var sut = UserAggregate.CreateWithMembership(NewMembership(projectId: pid));

    var found = sut.MembershipByProject(pid);

    Assert.NotNull(found);
    Assert.Equal(pid, found!.ProjectId);
  }

  [Fact]
  public void MembershipByProject_WhenAbsent_ReturnsNull()
  {
    var sut = UserAggregate.CreateWithMembership(NewMembership());

    Assert.Null(sut.MembershipByProject(ProjectId.CreateNew()));
  }

  [Fact]
  public void MembershipByGoogleId_FindsAndMissingReturnsNull()
  {
    var sut = UserAggregate.CreateWithMembership(NewMembership(googleId: "gid-1"));

    Assert.NotNull(sut.MembershipByGoogleId("gid-1"));
    Assert.Null(sut.MembershipByGoogleId("gid-2"));
  }

  // -- MembershipForProjectOrFirst (todos os ramos) -----------------------------

  [Fact]
  public void MembershipForProjectOrFirst_ValidId_Found_ReturnsThatMembership()
  {
    var p1 = ProjectId.CreateNew();
    var p2 = ProjectId.CreateNew();
    var sut = UserAggregate.Create();
    sut.AddMembership(NewMembership(projectId: p1, email: "a@x.com"));
    sut.AddMembership(NewMembership(projectId: p2, email: "b@x.com"));

    var found = sut.MembershipForProjectOrFirst(p2.Value.ToString());

    Assert.Equal(p2, found!.ProjectId);
  }

  [Fact]
  public void MembershipForProjectOrFirst_ValidId_NotFound_FallsBackToFirst()
  {
    var p1 = ProjectId.CreateNew();
    var sut = UserAggregate.Create();
    sut.AddMembership(NewMembership(projectId: p1, email: "a@x.com"));

    var found = sut.MembershipForProjectOrFirst(Guid.NewGuid().ToString());

    Assert.Equal(p1, found!.ProjectId);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("not-a-guid")]
  public void MembershipForProjectOrFirst_InvalidOrEmptyId_FallsBackToFirst(string? projectId)
  {
    var p1 = ProjectId.CreateNew();
    var sut = UserAggregate.Create();
    sut.AddMembership(NewMembership(projectId: p1, email: "a@x.com"));

    var found = sut.MembershipForProjectOrFirst(projectId);

    Assert.Equal(p1, found!.ProjectId);
  }

  [Fact]
  public void MembershipForProjectOrFirst_NoMemberships_ReturnsNull()
  {
    var sut = UserAggregate.Create();

    Assert.Null(sut.MembershipForProjectOrFirst(Guid.NewGuid().ToString()));
    Assert.Null(sut.MembershipForProjectOrFirst(null));
  }

  // -- Remove membership --------------------------------------------------------

  [Fact]
  public void RemoveMembershipByProject_WhenPresent_RemovesAndReturnsTrue()
  {
    var pid = ProjectId.CreateNew();
    var sut = UserAggregate.CreateWithMembership(NewMembership(projectId: pid));

    var removed = sut.RemoveMembershipByProject(pid);

    Assert.True(removed);
    Assert.Equal(0, sut.MembershipCount);
  }

  [Fact]
  public void RemoveMembershipByProject_WhenAbsent_ReturnsFalse()
  {
    var sut = UserAggregate.CreateWithMembership(NewMembership());

    var removed = sut.RemoveMembershipByProject(ProjectId.CreateNew());

    Assert.False(removed);
    Assert.Equal(1, sut.MembershipCount);
  }

  // -- Identidade representativa / AnyActive ------------------------------------

  [Fact]
  public void AnyActive_TrueWhenAnyMembershipActive_FalseWhenAllInactive()
  {
    var m = NewMembership();
    var sut = UserAggregate.CreateWithMembership(m);
    Assert.True(sut.AnyActive);

    m.Deactivate();

    Assert.False(sut.AnyActive);
  }

  [Fact]
  public void PrimaryEmailAndDisplayName_ReflectFirstMembership()
  {
    var sut = UserAggregate.Create();
    sut.AddMembership(NewMembership(email: "first@x.com", displayName: "First"));
    sut.AddMembership(NewMembership(email: "second@x.com", displayName: "Second"));

    Assert.Equal("first@x.com", sut.PrimaryEmail);
    Assert.Equal("First", sut.PrimaryDisplayName);
  }

  [Fact]
  public void ResolveDefaultLlmChannel_NoDefaultProvider_ReturnsNone()
  {
    var sut = UserAggregate.CreateWithMembership(NewMembership());

    Assert.Null(sut.DefaultLlmProviderRef);
    Assert.Equal(ELlmChannel.None, sut.ResolveDefaultLlmChannel());
  }

  [Fact]
  public void ResolveDefaultLlmChannel_DefaultCliAuthenticatedNoToken_ReturnsCli()
  {
    var providerId = AiProviderId.CreateNew();
    var sut = UserAggregate.CreateWithMembership(NewMembership());
    var cliRef = UserLlmProviderRef.Create(providerId);
    cliRef.SetReadiness(installed: true, authenticated: true,detail: null);
    sut.Projects.First().SetLlmProviders(new[] { cliRef });
    sut.SetDefaultLlmProvider(providerId);

    Assert.Equal(ELlmChannel.Cli, sut.ResolveDefaultLlmChannel());
  }

  [Fact]
  public void ResolveDefaultLlmChannel_DefaultHasApiToken_ReturnsApiKey()
  {
    var providerId = AiProviderId.CreateNew();
    var sut = UserAggregate.CreateWithMembership(NewMembership());
    sut.Projects.First().SetLlmProviders(new[] { UserLlmProviderRef.Create(providerId, "cipher") });
    sut.SetDefaultLlmProvider(providerId);

    Assert.Equal(ELlmChannel.ApiKey, sut.ResolveDefaultLlmChannel());
  }

  [Fact]
  public void ResolveDefaultLlmChannel_DefaultProviderNotAmongRefs_ReturnsNone()
  {
    var sut = UserAggregate.CreateWithMembership(NewMembership());
    var otherRef = UserLlmProviderRef.Create(AiProviderId.CreateNew(), "cipher");
    sut.Projects.First().SetLlmProviders(new[] { otherRef });
    sut.SetDefaultLlmProvider(AiProviderId.CreateNew());

    Assert.Null(sut.DefaultLlmProviderRef);
    Assert.Equal(ELlmChannel.None, sut.ResolveDefaultLlmChannel());
  }
}
