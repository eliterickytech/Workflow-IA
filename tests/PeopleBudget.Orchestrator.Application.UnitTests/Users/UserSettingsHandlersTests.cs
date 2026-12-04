using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Shared.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

// Cobre UpdateMySettingsCommandHandler, GetMySettingsQueryHandler e
// TestConnectionCommandHandler: cifra de PAT, manter/substituir por secao,
// validacao de provider/usuario e teste de conexao com PAT informado/armazenado.
public class UserSettingsHandlersTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly ISecretProtector _secretProtector = Substitute.For<ISecretProtector>();
  private readonly IConnectionTester _tester = Substitute.For<IConnectionTester>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IIntegrationCredentialProvider _credentials =
    Substitute.For<IIntegrationCredentialProvider>();

  public UserSettingsHandlersTests()
  {
    _secretProtector.Protect(Arg.Any<string>()).Returns(ci => "enc:" + ci.Arg<string>());
  }

  private void StubRestrictedProfile() => _currentUser.Profile.Returns(ERbacProfile.Developer);

  private UpdateMySettingsCommandHandler NewUpdateHandler() => new(_repository, _secretProtector, _currentUser);
  private GetMySettingsQueryHandler NewGetHandler() => new(_repository);
  private TestConnectionCommandHandler NewTestHandler() => new(_credentials, _tester);

  /// <summary>Credencial que o resolvedor unico devolveria para o cadastro do usuario.</summary>
  private void Resolves(string kind, string role, string secret)
    => _credentials.GetAsync(kind, Arg.Any<Guid>(), Arg.Any<Guid?>(), role, Arg.Any<CancellationToken>())
      .Returns(new IntegrationCredentialValues(kind, "https://host", secret, Role: role));

  private static UserAggregate UserWithSettings(
    MembershipSettings? settings,
    IEnumerable<SubProjectPath>? paths = null)
  {
    var m = UserProjectMembership.Create(ProjectId.CreateNew(), "user@x.com", "hash", null, "Usuario");
    if (settings != null) m.UpdateSettings(settings);
    // Caminhos de subprojeto vivem no vinculo (nao em Settings) pos-refactor.
    if (paths != null) m.SetSubProjectPaths(paths);
    return UserAggregate.CreateWithMembership(m);
  }

  private static MembershipSettings SettingsWith(
    TrackerCredentials? tracker = null,
    RepositoryCredentials? repository = null)
    => MembershipSettings.Create(tracker, repository);

  private static TrackerCredentials ExistingTracker(ETrackerProvider provider = ETrackerProvider.Jira)
    => TrackerCredentials.Create(provider, "u", null, null, null, "encExisting", "1234");

  private static RepositoryCredentials ExistingRepo(ERepositoryProvider provider = ERepositoryProvider.GitHub)
    => RepositoryCredentials.Create(provider, "u", null, null, "encExistingR", "5678");

  // ── UpdateMySettings ───────────────────────────────────────────────────────

  [Theory]
  [InlineData("api")]
  [InlineData("cli")]
  public async Task Update_PersistsGenerationPreference_WithoutReplacingCredentials(string channel)
  {
    var user = UserWithSettings(null);
    var id = AiProviderId.CreateNew();
    var reference = UserLlmProviderRef.Create(id, "encExisting");
    reference.SetReadiness(true, true, null);
    user.Projects.First().SetLlmProviders([reference]);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var response = await NewUpdateHandler().Handle(new UpdateMySettingsCommand(
      user.Id.Value.ToString(), new UpdateUserSettingsRequest(LlmProviders:
        [new LlmProviderSettingInput(id.Value.ToString(), PreferredChannel: channel)])), CancellationToken.None);

    Assert.Equal(channel, Assert.Single(response.LlmProviders).PreferredChannel);
    Assert.Equal("encExisting", reference.ApiTokenEncrypted);
    Assert.True(reference.CliReady);
    var reread = await NewGetHandler().Handle(new GetMySettingsQuery(user.Id.Value.ToString()), CancellationToken.None);
    Assert.Equal(channel, Assert.Single(reread.LlmProviders).PreferredChannel);
  }

  [Fact]
  public async Task Update_InvalidGenerationChannel_DoesNotSave()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    await Assert.ThrowsAsync<DomainException>(() => NewUpdateHandler().Handle(new UpdateMySettingsCommand(
      user.Id.Value.ToString(), new UpdateUserSettingsRequest(LlmProviders:
        [new LlmProviderSettingInput(Guid.NewGuid().ToString(), PreferredChannel: "other")])), CancellationToken.None));
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-188 (nao-escalacao): o self-service de settings NUNCA altera
  /// roles/squads do vinculo — o perfil e admin-only.</summary>
  [Fact]
  public async Task Update_NeverTouchesRolesOrSquads()
  {
    var roleId = RoleId.CreateNew();
    var squadId = SquadId.CreateNew();
    var user = UserWithSettings(null);
    var membership = user.Projects.First();
    membership.SetRoles(new[] { roleId });
    membership.SetSquads(new[] { squadId });
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    await NewUpdateHandler().Handle(
      new UpdateMySettingsCommand(
        user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(
          Tracker: new TrackerSettingsInput("Jira", "usuario", Pat: "pat-novo"))),
      CancellationToken.None);

    Assert.Equal(new[] { roleId }, membership.RoleIds.ToArray());
    Assert.Equal(new[] { squadId }, membership.SquadIds.ToArray());
  }

  /// <summary>RIC-188 (regra do modelo-alvo): perfil restrito NAO se auto-concede
  /// LLM — nem via <c>Ensure</c>, nem informando token de provider nao liberado.</summary>
  [Fact]
  public async Task Update_RestrictedCannotSelfGrantLlm()
  {
    StubRestrictedProfile();
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var newProvider = Guid.NewGuid().ToString();

    await Assert.ThrowsAsync<DomainException>(() =>
      NewUpdateHandler().Handle(
        new UpdateMySettingsCommand(
          user.Id.Value.ToString(),
          new UpdateUserSettingsRequest(
            LlmProviders: new[] { new LlmProviderSettingInput(newProvider, Ensure: true) })),
        CancellationToken.None));

    await Assert.ThrowsAsync<DomainException>(() =>
      NewUpdateHandler().Handle(
        new UpdateMySettingsCommand(
          user.Id.Value.ToString(),
          new UpdateUserSettingsRequest(
            LlmProviders: new[] { new LlmProviderSettingInput(newProvider, ApiToken: "sk-x") })),
        CancellationToken.None));

    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Perfil restrito SEGUE configurando token das LLMs ja liberadas pelo
  /// administrador (RIC-149) — o corte e so na auto-concessao.</summary>
  [Fact]
  public async Task Update_RestrictedConfiguresTokenOfGrantedLlm()
  {
    StubRestrictedProfile();
    var granted = AiProviderId.CreateNew();
    var user = UserWithSettings(null);
    user.Projects.First().SetLlmProviders(new[] { UserLlmProviderRef.Create(granted) });
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    await NewUpdateHandler().Handle(
      new UpdateMySettingsCommand(
        user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(
          LlmProviders: new[] { new LlmProviderSettingInput(granted.Value.ToString(), ApiToken: "sk-ok") })),
      CancellationToken.None);

    var providerRef = Assert.Single(user.Projects.First().LlmProviders);
    Assert.Equal("enc:sk-ok", providerRef.ApiTokenEncrypted);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  /// <summary>Perfil NAO restrito (Administrador/Global) mantem o self-service de
  /// Ensure do wizard. Desde a RIC-107 perfil desconhecido (null) tambem e restrito,
  /// por isso o stub explicito de Administrador.</summary>
  [Fact]
  public async Task Update_UnrestrictedEnsureStillAddsLlm()
  {
    _currentUser.Profile.Returns(ERbacProfile.Administrator);
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var providerId = Guid.NewGuid();

    await NewUpdateHandler().Handle(
      new UpdateMySettingsCommand(
        user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(
          LlmProviders: new[] { new LlmProviderSettingInput(providerId.ToString(), Ensure: true) })),
      CancellationToken.None);

    Assert.Contains(user.Projects.First().LlmProviders, r => r.LlmProviderId.Value == providerId);
  }

  [Fact]
  public async Task Update_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewUpdateHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UpdateMySettingsCommand("nao-e-guid", new UpdateUserSettingsRequest()), CancellationToken.None));
  }

  [Fact]
  public async Task Update_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UpdateMySettingsCommand(Guid.NewGuid().ToString(), new UpdateUserSettingsRequest()),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_UserWithoutMembership_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UpdateMySettingsCommand(Guid.NewGuid().ToString(), new UpdateUserSettingsRequest()),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_NewPatsAndPaths_EncryptsAndPersists()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var subId = Guid.NewGuid().ToString();
    var req = new UpdateUserSettingsRequest(
      SubProjectPaths: new[]
      {
        new SubProjectPathInput(subId, "C:/repo"),
        new SubProjectPathInput(null, "  "), // path em branco -> descartado
      },
      Tracker: new TrackerSettingsInput("jira", "tracker-user", Pat: "trackpat"),
      Repository: new RepositorySettingsInput("github", "repo-user", Pat: "repopat"));
    var handler = NewUpdateHandler();

    var dto = await handler.Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Single(dto.SubProjectPaths);
    Assert.Equal(subId, dto.SubProjectPaths[0].SubProjectId);
    Assert.Equal("C:/repo", dto.SubProjectPaths[0].Path);
    Assert.NotNull(dto.Tracker);
    Assert.Equal("jira", dto.Tracker!.Provider);
    Assert.True(dto.Tracker.PatConfigured);
    Assert.Equal("kpat", dto.Tracker.PatLast4);
    Assert.NotNull(dto.Repository);
    Assert.Equal("github", dto.Repository!.Provider);
    Assert.Equal("opat", dto.Repository.PatLast4);
    _secretProtector.Received().Protect("trackpat");
    _secretProtector.Received().Protect("repopat");
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  /// <summary>Azure DevOps e uma credencial so: ligar o Boards sem digitar PAT usa o do Repos.</summary>
  [Fact]
  public async Task Update_AzureDevOpsComoRastreador_AproveitaOPatDoRepositorio()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();
    await handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(), new UpdateUserSettingsRequest(
      Repository: new RepositorySettingsInput("azuredevops", "dev", Organization: "totvstfs", Pat: "pat-azure"))), CancellationToken.None);

    var dto = await handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(), new UpdateUserSettingsRequest(
      Tracker: new TrackerSettingsInput("azuredevops", "dev", Organization: "totvstfs", Project: "HR"))), CancellationToken.None);

    Assert.Equal("azuredevops", dto.Tracker!.Provider);
    Assert.Equal("ure", dto.Tracker.PatLast4[1..]);
    Assert.True(dto.Tracker.PatConfigured);
  }

  [Fact]
  public async Task Update_GitLabComoRepositorio()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var dto = await NewUpdateHandler().Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(), new UpdateUserSettingsRequest(
      Repository: new RepositorySettingsInput("gitlab", "dev", Pat: "glpat-x"))), CancellationToken.None);

    Assert.Equal("gitlab", dto.Repository!.Provider);
  }

  [Fact]
  public async Task Update_RemoveDefaultProvider_ThrowsDomain()
  {
    var providerId = AiProviderId.CreateNew();
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "user@x.com", "hash", null, "Usuario");
    membership.SetLlmProviders(new[] { UserLlmProviderRef.Create(providerId) });
    var user = UserAggregate.CreateWithMembership(membership);
    user.SetDefaultLlmProvider(providerId);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var req = new UpdateUserSettingsRequest(
      LlmProviders: new[] { new LlmProviderSettingInput(providerId.Value.ToString(), Remove: true) });

    await Assert.ThrowsAsync<DomainException>(() =>
      NewUpdateHandler().Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(), req), CancellationToken.None));

    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_EnsureWithoutToken_AddsTokenlessRefToProfile()
  {
    _currentUser.Profile.Returns(ERbacProfile.Administrator);
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var providerId = Guid.NewGuid().ToString();
    var req = new UpdateUserSettingsRequest(
      LlmProviders: new[] { new LlmProviderSettingInput(providerId, Ensure: true) });

    var dto = await NewUpdateHandler().Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(), req), CancellationToken.None);

    var entry = Assert.Single(dto.LlmProviders);
    Assert.Equal(providerId, entry.LlmProviderId);
    Assert.False(entry.Configured);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_EnsureKeepsExistingToken()
  {
    var providerId = AiProviderId.CreateNew();
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "user@x.com", "hash", null, "Usuario");
    membership.SetLlmProviders(new[] { UserLlmProviderRef.Create(providerId, "encExisting") });
    var user = UserAggregate.CreateWithMembership(membership);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var req = new UpdateUserSettingsRequest(
      LlmProviders: new[] { new LlmProviderSettingInput(providerId.Value.ToString(), Ensure: true) });

    var dto = await NewUpdateHandler().Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(), req), CancellationToken.None);

    var entry = Assert.Single(dto.LlmProviders);
    Assert.True(entry.Configured);
  }

  [Fact]
  public async Task Update_WithProjectId_TargetsThatMembership_NotFirst()
  {
    // Usuario com 2 vinculos; o comando escopa pelo SEGUNDO projeto.
    var firstProject = ProjectId.CreateNew();
    var secondProject = ProjectId.CreateNew();
    var m1 = UserProjectMembership.Create(firstProject, "user@x.com", "hash", null, "Usuario");
    var m2 = UserProjectMembership.Create(secondProject, "user@x.com", "hash", null, "Usuario");
    var user = UserAggregate.CreateWithMembership(m1);
    user.AddMembership(m2);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    var subId = Guid.NewGuid().ToString();
    var req = new UpdateUserSettingsRequest(
      SubProjectPaths: new[] { new SubProjectPathInput(subId, "C:/second") });

    await handler.Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(), req, secondProject.Value.ToString()),
      CancellationToken.None);

    // Escreveu no segundo vinculo, nao no primeiro.
    Assert.Empty(m1.SubProjectPaths);
    Assert.Single(m2.SubProjectPaths);
    Assert.Equal("C:/second", m2.SubProjectPaths.First().Path);
    Assert.Equal(subId, m2.SubProjectPaths.First().SubProjectId!.Value.ToString());
  }

  [Fact]
  public async Task Update_AllSectionsNull_KeepsExisting()
  {
    var existing = SettingsWith(ExistingTracker(), ExistingRepo());
    var user = UserWithSettings(existing, new[] { SubProjectPath.Create(null, "C:/a") });
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    var dto = await handler.Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(), new UpdateUserSettingsRequest()),
      CancellationToken.None);

    Assert.Single(dto.SubProjectPaths);
    Assert.Equal("jira", dto.Tracker!.Provider);
    Assert.Equal("1234", dto.Tracker.PatLast4);
    Assert.Equal("github", dto.Repository!.Provider);
    _secretProtector.DidNotReceive().Protect(Arg.Any<string>());
  }

  [Fact]
  public async Task Update_AllNullNoExisting_CreatesEmptySettings()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    var dto = await handler.Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(), new UpdateUserSettingsRequest()),
      CancellationToken.None);

    Assert.Empty(dto.SubProjectPaths);
    Assert.Null(dto.Tracker);
    Assert.Null(dto.Repository);
  }

  [Fact]
  public async Task Update_TrackerInvalidProvider_ThrowsDomain()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("invalido", "u", Pat: "p"))),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_TrackerEmptyUser_ThrowsDomain()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("jira", "  ", Pat: "p"))),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_TrackerNoPatSameProvider_KeepsExistingEncrypted()
  {
    var existing = SettingsWith(tracker: ExistingTracker(ETrackerProvider.Jira));
    var user = UserWithSettings(existing);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    var dto = await handler.Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("jira", "u"))),
      CancellationToken.None);

    Assert.Equal("1234", dto.Tracker!.PatLast4);
    _secretProtector.DidNotReceive().Protect(Arg.Any<string>());
  }

  [Fact]
  public async Task Update_TrackerNoPatNoExisting_ThrowsDomain()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("jira", "u"))),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_TrackerNoPatDifferentProvider_ThrowsDomain()
  {
    var existing = SettingsWith(tracker: ExistingTracker(ETrackerProvider.Jira));
    var user = UserWithSettings(existing);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("linear", "u"))),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_RepositoryInvalidProvider_ThrowsDomain()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Repository: new RepositorySettingsInput("invalido", "u", Pat: "p"))),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_RepositoryEmptyUser_ThrowsDomain()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Repository: new RepositorySettingsInput("github", "", Pat: "p"))),
        CancellationToken.None));
  }

  [Fact]
  public async Task Update_ShortPat_UsesFullPatAsLast4()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewUpdateHandler();

    var dto = await handler.Handle(
      new UpdateMySettingsCommand(user.Id.Value.ToString(),
        new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("jira", "u", Pat: "ab"))),
      CancellationToken.None);

    Assert.Equal("ab", dto.Tracker!.PatLast4);
  }

  [Fact]
  public async Task Get_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewGetHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new GetMySettingsQuery("nao-e-guid"), CancellationToken.None));
  }

  [Fact]
  public async Task Get_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewGetHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new GetMySettingsQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Get_UserWithoutMembership_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = NewGetHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new GetMySettingsQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Get_NoSettings_ReturnsEmptyDto()
  {
    var user = UserWithSettings(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewGetHandler();

    var dto = await handler.Handle(new GetMySettingsQuery(user.Id.Value.ToString()), CancellationToken.None);

    Assert.Empty(dto.SubProjectPaths);
    Assert.Null(dto.Tracker);
    Assert.Null(dto.Repository);
  }

  [Fact]
  public async Task Get_WithSettings_ReturnsMappedDto()
  {
    var user = UserWithSettings(SettingsWith(tracker: ExistingTracker()));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewGetHandler();

    var dto = await handler.Handle(new GetMySettingsQuery(user.Id.Value.ToString()), CancellationToken.None);

    Assert.NotNull(dto.Tracker);
    Assert.Equal("jira", dto.Tracker!.Provider);
    Assert.True(dto.Tracker.PatConfigured);
    Assert.Equal("1234", dto.Tracker.PatLast4);
  }

  // ── TestConnection ─────────────────────────────────────────────────────────

  [Fact]
  public async Task Test_PatProvided_CallsTesterWithoutLookup()
  {
    _tester.TestAsync(Arg.Any<ConnectionTestInput>(), Arg.Any<CancellationToken>())
      .Returns(new TestConnectionResult(true, "ok"));
    var handler = NewTestHandler();

    var result = await handler.Handle(
      new TestConnectionCommand(Guid.NewGuid().ToString(),
        new TestConnectionRequest("tracker", "jira", "u", Pat: "  mypat  ")),
      CancellationToken.None);

    Assert.True(result.Ok);
    await _tester.Received(1).TestAsync(Arg.Is<ConnectionTestInput>(i => i.Pat == "mypat"), Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Test_NoPatInvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewTestHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new TestConnectionCommand("nao-e-guid",
        new TestConnectionRequest("tracker", "jira", "u")), CancellationToken.None));
  }

  [Fact]
  public async Task Test_NoStoredPat_ReturnsNotConfigured()
  {
    var result = await NewTestHandler().Handle(
      new TestConnectionCommand(Guid.NewGuid().ToString(), new TestConnectionRequest("tracker", "jira", "u")),
      CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("Nenhum PAT configurado", result.Message);
    await _tester.DidNotReceive().TestAsync(Arg.Any<ConnectionTestInput>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Test_UnknownProvider_ReturnsMessageWithoutCallingTester()
  {
    var result = await NewTestHandler().Handle(
      new TestConnectionCommand(Guid.NewGuid().ToString(), new TestConnectionRequest("tracker", "trello", "u")),
      CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("Provider desconhecido", result.Message);
    await _tester.DidNotReceive().TestAsync(Arg.Any<ConnectionTestInput>(), Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// A credencial guardada vem do RESOLVEDOR UNICO, e nao de uma leitura propria do banco:
  /// este handler era mais uma copia da mesma busca.
  /// </summary>
  [Fact]
  public async Task Test_StoredTrackerPat_ComesFromTheSingleResolver()
  {
    Resolves(IntegrationEnvironment.Jira, IntegrationRoles.Tracker, "decrypted-pat");
    _tester.TestAsync(Arg.Any<ConnectionTestInput>(), Arg.Any<CancellationToken>())
      .Returns(new TestConnectionResult(true, "ok"));

    var result = await NewTestHandler().Handle(
      new TestConnectionCommand(Guid.NewGuid().ToString(), new TestConnectionRequest("tracker", "jira", "u")),
      CancellationToken.None);

    Assert.True(result.Ok);
    await _tester.Received(1).TestAsync(
      Arg.Is<ConnectionTestInput>(i => i.Pat == "decrypted-pat"), Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Test_StoredRepositoryPat_AsksTheResolverForTheRepositoryRole()
  {
    Resolves(IntegrationEnvironment.GitHub, IntegrationRoles.Repository, "decrypted-repo-pat");
    _tester.TestAsync(Arg.Any<ConnectionTestInput>(), Arg.Any<CancellationToken>())
      .Returns(new TestConnectionResult(true, "ok"));
    var handler = NewTestHandler();

    var result = await handler.Handle(
      new TestConnectionCommand(Guid.NewGuid().ToString(), new TestConnectionRequest("repository", "github", "u")),
      CancellationToken.None);

    Assert.True(result.Ok);
    await _tester.Received(1).TestAsync(
      Arg.Is<ConnectionTestInput>(i => i.Pat == "decrypted-repo-pat"), Arg.Any<CancellationToken>());
  }
}
