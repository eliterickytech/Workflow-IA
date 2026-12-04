using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.User;

public class UserArrayRefsTests
{
  [Fact]
  public void MembershipRoleRef_Create_AssignsIdAndRoleId()
  {
    var roleId = RoleId.CreateNew();

    var sut = MembershipRoleRef.Create(roleId);

    Assert.NotEqual(Guid.Empty, sut.Id);
    Assert.Equal(roleId, sut.RoleId);
  }

  [Fact]
  public void MembershipRoleRef_Create_GeneratesDistinctIds()
  {
    var roleId = RoleId.CreateNew();

    var a = MembershipRoleRef.Create(roleId);
    var b = MembershipRoleRef.Create(roleId);

    Assert.NotEqual(a.Id, b.Id);
  }

  [Fact]
  public void MembershipSquadRef_Create_AssignsIdAndSquadId()
  {
    var squadId = SquadId.CreateNew();

    var sut = MembershipSquadRef.Create(squadId);

    Assert.NotEqual(Guid.Empty, sut.Id);
    Assert.Equal(squadId, sut.SquadId);
  }

  [Fact]
  public void UserLlmProviderRef_Create_AssignsIdAndProviderId()
  {
    var providerId = AiProviderId.CreateNew();

    var sut = UserLlmProviderRef.Create(providerId);

    Assert.NotEqual(Guid.Empty, sut.Id);
    Assert.Equal(providerId, sut.LlmProviderId);
  }

  [Fact]
  public void UserLlmProviderRef_ResolveChannel_WithApiToken_ReturnsApiKey()
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew(), "cipher");

    Assert.Equal(ELlmChannel.ApiKey, sut.ResolveChannel());
  }

  [Fact]
  public void UserLlmProviderRef_ResolveChannel_ApiTokenTakesPrecedenceOverCli()
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew(), "cipher");
    sut.SetReadiness(installed: true, authenticated: true,detail: null);

    Assert.Equal(ELlmChannel.ApiKey, sut.ResolveChannel());
  }

  [Fact]
  public void UserLlmProviderRef_ResolveChannel_NoToken_CliAuthenticated_ReturnsCli()
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew());
    sut.SetReadiness(installed: true, authenticated: true,detail: null);

    Assert.Equal(ELlmChannel.Cli, sut.ResolveChannel());
  }

  [Theory]
  [InlineData(true, false)]
  [InlineData(true, null)]
  [InlineData(false, true)]
  public void UserLlmProviderRef_ResolveChannel_NoToken_CliNotReady_ReturnsNone(
    bool installed, bool? authenticated)
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew());
    sut.SetReadiness(installed, authenticated,detail: "x");

    Assert.Equal(ELlmChannel.None, sut.ResolveChannel());
  }

  [Fact]
  public void UserLlmProviderRef_ResolveChannel_NeverProbed_NoToken_ReturnsNone()
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew());

    Assert.Equal(ELlmChannel.None, sut.ResolveChannel());
  }

  /// <summary>Desconhecido nao apaga conhecido: sondagem sem veredito preserva o snapshot
  /// verificado, inclusive o carimbo de tempo (senao a janela de validade nunca vencia).</summary>
  [Fact]
  public void UserLlmProviderRef_TrySetReadiness_NaoVerificavel_PreservaAutenticacaoVerificada()
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew());
    sut.SetReadiness(installed: true, authenticated: true, detail: "verificado");
    var stamp = sut.UpdatedAt;

    var wrote = sut.TrySetReadiness(installed: true, authenticated: null, detail: "nao verificavel");

    Assert.False(wrote);
    Assert.True(sut.Authenticated);
    Assert.Equal("verificado", sut.Detail);
    Assert.Equal(stamp, sut.UpdatedAt);
  }

  [Theory]
  [InlineData(true, true)]
  [InlineData(true, false)]
  [InlineData(false, false)]
  public void UserLlmProviderRef_TrySetReadiness_ComVeredito_Grava(bool installed, bool authenticated)
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew());
    sut.SetReadiness(installed: true, authenticated: true, detail: "verificado");

    var wrote = sut.TrySetReadiness(installed, authenticated, detail: "novo veredito");

    Assert.True(wrote);
    Assert.Equal(authenticated, sut.Authenticated);
    Assert.Equal("novo veredito", sut.Detail);
  }

  [Fact]
  public void UserLlmProviderRef_TrySetReadiness_SemSnapshotVerificado_GravaDesconhecido()
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew());
    sut.SetReadiness(installed: true, authenticated: false, detail: "caiu");

    var wrote = sut.TrySetReadiness(installed: true, authenticated: null, detail: "nao verificavel");

    Assert.True(wrote);
    Assert.Null(sut.Authenticated);
  }

  [Fact]
  public void UserLlmProviderRef_AuthenticationVerifiedWithin_ExpiraForaDaJanela()
  {
    var sut = UserLlmProviderRef.Create(AiProviderId.CreateNew());
    sut.SetReadiness(installed: true, authenticated: true, detail: null);

    Assert.True(sut.AuthenticationVerifiedWithin(TimeSpan.FromHours(12)));
    Assert.False(sut.AuthenticationVerifiedWithin(TimeSpan.Zero));
  }
}
