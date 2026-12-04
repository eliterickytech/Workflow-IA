using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.User;

public class UserProjectMembershipTests
{
  private static UserProjectMembership NewMembership(
    string email = "user@x.com",
    string? passwordHash = "hash",
    string? googleId = null,
    string displayName = "User X",
    IEnumerable<RoleId>? roleIds = null,
    IEnumerable<SquadId>? squadIds = null,
    bool isPendingRelease = false)
    => UserProjectMembership.Create(
         ProjectId.CreateNew(), email, passwordHash, googleId, displayName,
         roleIds, squadIds, isPendingRelease);

  [Fact]
  public void SetLlmProviders_DeduplicatesByProviderId_KeepingTokenBearingRef()
  {
    var sut = NewMembership();
    var openai = AiProviderId.CreateNew();
    var copilot = AiProviderId.CreateNew();

    sut.SetLlmProviders(new[]
    {
      UserLlmProviderRef.Create(openai),
      UserLlmProviderRef.Create(copilot),
      UserLlmProviderRef.Create(openai, "enc-token"),
    });

    Assert.Equal(2, sut.LlmProviders.Count);
    Assert.Equal("enc-token", sut.LlmProviders.Single(r => r.LlmProviderId == openai).ApiTokenEncrypted);
    Assert.Contains(sut.LlmProviders, r => r.LlmProviderId == copilot);
  }

  // -- Create -------------------------------------------------------------------

  [Fact]
  public void Create_SetsDefaults_AndNormalizesEmailAndDisplayName()
  {
    var pid = ProjectId.CreateNew();

    var sut = UserProjectMembership.Create(
      pid, "  Person@X.COM  ", "the-hash", "gid", "  Display Name  ");

    Assert.NotEqual(Guid.Empty, sut.Id);
    Assert.Equal(pid, sut.ProjectId);
    Assert.Equal("person@x.com", sut.Email);
    Assert.Equal("Display Name", sut.DisplayName);
    Assert.Equal("the-hash", sut.PasswordHash);
    Assert.Equal("gid", sut.GoogleId);
    Assert.True(sut.IsActive);
    Assert.False(sut.IsPendingRelease);
    Assert.Null(sut.Settings);
    Assert.Null(sut.LastLoginAt);
    Assert.Null(sut.PasswordSetupTokenHash);
    Assert.Null(sut.PasswordSetupTokenExpiresAt);
    Assert.Empty(sut.RoleIds);
    Assert.Empty(sut.SquadIds);
    Assert.True((DateTime.UtcNow - sut.CreatedAt).TotalMinutes < 1);
  }

  [Fact]
  public void Create_WithPendingRelease_SetsFlag()
  {
    var sut = NewMembership(isPendingRelease: true);

    Assert.True(sut.IsPendingRelease);
  }

  [Fact]
  public void Create_DedupesRolesAndSquads()
  {
    var r1 = RoleId.CreateNew();
    var s1 = SquadId.CreateNew();
    var s2 = SquadId.CreateNew();

    var sut = NewMembership(
      roleIds: new[] { r1, r1 },
      squadIds: new[] { s1, s2, s2 });

    Assert.Single(sut.RoleIds);
    Assert.Contains(r1, sut.RoleIds);
    Assert.Equal(2, sut.SquadIds.Count);
    Assert.Contains(s1, sut.SquadIds);
    Assert.Contains(s2, sut.SquadIds);
  }

  // -- Roles / Squads ------------------------------------------------------------

  [Fact]
  public void HasRole_TrueForAssigned_FalseOtherwise()
  {
    var r1 = RoleId.CreateNew();
    var sut = NewMembership(roleIds: new[] { r1 });

    Assert.True(sut.HasRole(r1));
    Assert.False(sut.HasRole(RoleId.CreateNew()));
  }

  [Fact]
  public void SetRoles_ReplacesRoleSet_AndDedupes()
  {
    var r1 = RoleId.CreateNew();
    var r2 = RoleId.CreateNew();
    var sut = NewMembership(roleIds: new[] { r1 });

    sut.SetRoles(new[] { r2, r2 });

    Assert.False(sut.HasRole(r1));
    Assert.True(sut.HasRole(r2));
    Assert.Single(sut.RoleIds);
  }

  [Fact]
  public void SetSquads_ReplacesSquadSet()
  {
    var s1 = SquadId.CreateNew();
    var s2 = SquadId.CreateNew();
    var sut = NewMembership(squadIds: new[] { s1 });

    sut.SetSquads(new[] { s2 });

    Assert.Single(sut.SquadIds);
    Assert.Contains(s2, sut.SquadIds);
    Assert.DoesNotContain(s1, sut.SquadIds);
  }

  // -- UpdateProfile -------------------------------------------------------------

  [Fact]
  public void UpdateProfile_WithValue_TrimsAndSets()
  {
    var sut = NewMembership(displayName: "Old");

    sut.UpdateProfile("  New Name  ");

    Assert.Equal("New Name", sut.DisplayName);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void UpdateProfile_WithNullOrWhitespace_KeepsExisting(string? displayName)
  {
    var sut = NewMembership(displayName: "Keep");

    sut.UpdateProfile(displayName);

    Assert.Equal("Keep", sut.DisplayName);
  }

  // -- Settings / Google / Login / Activation ----------------------------------

  [Fact]
  public void UpdateSettings_ReplacesSettings()
  {
    var sut = NewMembership();
    var settings = MembershipSettings.Create(null, null);

    sut.UpdateSettings(settings);

    Assert.Same(settings, sut.Settings);
  }

  [Fact]
  public void LinkGoogle_SetsGoogleId()
  {
    var sut = NewMembership(googleId: null);

    sut.LinkGoogle("new-gid");

    Assert.Equal("new-gid", sut.GoogleId);
  }

  [Fact]
  public void RecordLogin_SetsLastLoginAt()
  {
    var sut = NewMembership();

    sut.RecordLogin();

    Assert.NotNull(sut.LastLoginAt);
    Assert.True((DateTime.UtcNow - sut.LastLoginAt!.Value).TotalMinutes < 1);
  }

  [Fact]
  public void ActivateAndDeactivate_ToggleIsActive()
  {
    var sut = NewMembership();

    sut.Deactivate();
    Assert.False(sut.IsActive);

    sut.Activate();
    Assert.True(sut.IsActive);
  }

  // -- Password setup / Release flow --------------------------------------------

  [Fact]
  public void StartPasswordSetup_StoresHashAndExpiry()
  {
    var sut = NewMembership();
    var expiry = DateTime.UtcNow.AddHours(1);

    sut.StartPasswordSetup("token-hash", expiry);

    Assert.Equal("token-hash", sut.PasswordSetupTokenHash);
    Assert.Equal(expiry, sut.PasswordSetupTokenExpiresAt);
  }

  [Fact]
  public void Release_ClearsPending_SetsToken_DoesNotTouchIsActive()
  {
    var sut = NewMembership(isPendingRelease: true);
    sut.Deactivate(); // porteiro OFF
    var expiry = DateTime.UtcNow.AddHours(2);

    sut.Release("rel-hash", expiry);

    Assert.False(sut.IsPendingRelease);
    Assert.Equal("rel-hash", sut.PasswordSetupTokenHash);
    Assert.Equal(expiry, sut.PasswordSetupTokenExpiresAt);
    Assert.False(sut.IsActive); // Release nao reativa o porteiro
  }

  [Fact]
  public void IsPasswordSetupTokenValid_WhenNoTokenSet_ReturnsFalse()
  {
    var sut = NewMembership();

    Assert.False(sut.IsPasswordSetupTokenValid("anything", DateTime.UtcNow));
  }

  [Fact]
  public void IsPasswordSetupTokenValid_MatchingAndNotExpired_ReturnsTrue()
  {
    var sut = NewMembership();
    var now = DateTime.UtcNow;
    sut.StartPasswordSetup("hash", now.AddHours(1));

    Assert.True(sut.IsPasswordSetupTokenValid("hash", now));
  }

  [Fact]
  public void IsPasswordSetupTokenValid_WrongHash_ReturnsFalse()
  {
    var sut = NewMembership();
    var now = DateTime.UtcNow;
    sut.StartPasswordSetup("hash", now.AddHours(1));

    Assert.False(sut.IsPasswordSetupTokenValid("other", now));
  }

  [Fact]
  public void IsPasswordSetupTokenValid_Expired_ReturnsFalse()
  {
    var sut = NewMembership();
    var now = DateTime.UtcNow;
    sut.StartPasswordSetup("hash", now.AddHours(-1));

    Assert.False(sut.IsPasswordSetupTokenValid("hash", now));
  }

  [Fact]
  public void CompletePasswordSetup_SetsPassword_ClearsToken_ActivatesAndReleases()
  {
    var sut = NewMembership(passwordHash: null, isPendingRelease: true);
    sut.Deactivate();
    var now = DateTime.UtcNow;
    sut.StartPasswordSetup("hash", now.AddHours(1));

    sut.CompletePasswordSetup("final-hash");

    Assert.Equal("final-hash", sut.PasswordHash);
    Assert.Null(sut.PasswordSetupTokenHash);
    Assert.Null(sut.PasswordSetupTokenExpiresAt);
    Assert.False(sut.IsPendingRelease);
    Assert.True(sut.IsActive);
    Assert.False(sut.IsPasswordSetupTokenValid("hash", now));
  }

  // -- SetPasswordHash guard ----------------------------------------------------

  [Fact]
  public void SetPasswordHash_WithValue_Sets()
  {
    var sut = NewMembership(passwordHash: null);

    sut.SetPasswordHash("new-hash");

    Assert.Equal("new-hash", sut.PasswordHash);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void SetPasswordHash_WithEmptyOrWhitespace_Throws(string value)
  {
    var sut = NewMembership();

    Assert.Throws<ArgumentException>(() => sut.SetPasswordHash(value));
  }
}
