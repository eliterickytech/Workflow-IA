using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AiProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

/// <summary>
/// Cobre o LlmProviderCliStatusService: lista SO os providers LIBERADOS ao usuario
/// (users.projects[].llmProviders[]), CARREGA do banco e sonda a CLI SO na 1a vez
/// (snapshot vazio), persistindo o resultado no proprio vinculo; com snapshot presente NAO
/// sonda nem grava; o reprobe forca nova sondagem + gravacao. O servico nunca cria vinculo.
/// </summary>
public class LlmProviderCliStatusServiceTests
{
  private readonly IAiProviderRepository _providers = Substitute.For<IAiProviderRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ICliToolResolver _cliTools = Substitute.For<ICliToolResolver>();
  private readonly ICliReadinessProbe _probe = Substitute.For<ICliReadinessProbe>();
  private readonly ICliSmokeTester _smoke = Substitute.For<ICliSmokeTester>();
  private readonly IPrerequisiteRepository _prerequisites = Substitute.For<IPrerequisiteRepository>();

  private LlmProviderCliStatusService NewService() =>
    new(_providers, _currentUser, _users, _cliTools, _probe, _smoke, _prerequisites);

  /// <summary>Monta o cenario padrao com o provider LIBERADO ao usuario (vinculo token-less
  /// em <c>llmProviders[]</c>) — a precondicao de tudo: sem concessao o provider nem aparece.
  /// <paramref name="granted"/> false cobre justamente esse caso.</summary>
  private UserAggregate Wire(
    AiProviderAggregate provider, string cliTool, UserLlmProviderRef? seedRef = null, bool granted = true)
  {
    _providers.ListActiveAsync(Arg.Any<CancellationToken>())
      .Returns(new List<AiProviderAggregate> { provider });
    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns(provider);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.UserId.Returns(Guid.NewGuid());
    _cliTools.ResolveToolNameAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns(cliTool);
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite>());

    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "u@x.com", "hash", null, "User");
    var grant = seedRef ?? (granted ? UserLlmProviderRef.Create(provider.Id) : null);
    if (grant is not null) membership.SetLlmProviders(new[] { grant });
    var user = UserAggregate.CreateWithMembership(membership);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    return user;
  }

  [Fact]
  public async Task GetForUser_FirstTime_ProbesOnceAndPersistsSnapshot()
  {
    var provider = AiProviderAggregate.Create("Anthropic", null, false);
    var user = Wire(provider, "claude");
    _probe.ProbeAsync("claude", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, true, null, @"C:\tools\claude.cmd"));

    var rows = await NewService().GetForUserAsync(null);

    var row = Assert.Single(rows);
    Assert.True(row.Installed);
    Assert.True(row.Authenticated);
    Assert.Equal(@"C:\tools\claude.cmd", row.ResolvedPath);
    Assert.NotNull(row.UpdatedAt);
    await _probe.Received(1).ProbeAsync("claude", Arg.Any<CancellationToken>());
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetForUser_WithSnapshot_ReadsFromDb_WithoutProbingOrSaving()
  {
    var provider = AiProviderAggregate.Create("Anthropic", null, false);
    var seed = UserLlmProviderRef.Create(provider.Id);
    seed.SetResolvedPath(@"C:\tools\claude.exe");
    seed.SetReadiness(installed: true, authenticated: false, detail: "sessao nao autenticada");
    var user = Wire(provider, "claude", seed);

    var rows = await NewService().GetForUserAsync(null);

    var row = Assert.Single(rows);
    Assert.True(row.Installed);
    Assert.False(row.Authenticated);
    Assert.Equal("sessao nao autenticada", row.Detail);
    await _probe.DidNotReceive().ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _users.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Reprobe_RunsProbe_AndPersistsFreshSnapshot()
  {
    var provider = AiProviderAggregate.Create("Anthropic", null, false);
    var user = Wire(provider, "claude");
    _probe.ProbeAsync("claude", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, true, null, @"C:\tools\claude.cmd"));

    var dto = await NewService().ReprobeAsync(provider.Id.Value, null);

    Assert.NotNull(dto);
    Assert.True(dto!.Installed);
    Assert.True(dto.Authenticated);
    Assert.NotNull(dto.UpdatedAt);
    await _probe.Received(1).ProbeAsync("claude", Arg.Any<CancellationToken>());
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Reprobe_AuthNotVerifiableButSmokeResponds_MarksAuthenticated()
  {
    var provider = AiProviderAggregate.Create("GitHub Copilot", null, false);
    var user = Wire(provider, "copilot");
    _probe.ProbeAsync("copilot", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, null, "token no credential store — nao verificavel", @"C:\tools\copilot.cmd"));
    _smoke.SmokeAsync("copilot", Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

    var dto = await NewService().ReprobeAsync(provider.Id.Value, null);

    Assert.NotNull(dto);
    Assert.True(dto!.Installed);
    Assert.True(dto.Authenticated);
    await _smoke.Received(1).SmokeAsync("copilot", Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetForUser_AuthNotVerifiable_DoesNotSmoke_StaysNull()
  {
    var provider = AiProviderAggregate.Create("GitHub Copilot", null, false);
    Wire(provider, "copilot");
    _probe.ProbeAsync("copilot", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, null, "nao verificavel", @"C:\tools\copilot.cmd"));

    var rows = await NewService().GetForUserAsync(null);

    var row = Assert.Single(rows);
    Assert.True(row.Installed);
    Assert.Null(row.Authenticated);
    await _smoke.DidNotReceive().SmokeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// REGRESSAO: sondagem sem veredito nao pode apagar autenticacao ja verificada. O probe do
  /// copilot devolve null (token no credential store do Windows) e o smoke pode nao concluir;
  /// gravando esse null por cima, o header passava a acusar "conexao caiu" logo depois de um
  /// teste bem-sucedido. Sem veredito, nao se grava nada.
  /// </summary>
  [Fact]
  public async Task Reprobe_NaoVerificavel_NaoApagaAutenticacaoJaVerificada()
  {
    var provider = AiProviderAggregate.Create("GitHub Copilot", null, false);
    var seed = UserLlmProviderRef.Create(provider.Id);
    seed.SetResolvedPath(@"C:\tools\copilot.cmd");
    seed.SetReadiness(installed: true, authenticated: true, detail: "verificado por teste de conexao");
    var user = Wire(provider, "copilot", seed);
    _probe.ProbeAsync("copilot", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, null, "nao verificavel", @"C:\tools\copilot.cmd"));
    _smoke.SmokeAsync("copilot", Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((bool?)null);

    var dto = await NewService().ReprobeAsync(provider.Id.Value, null);

    Assert.NotNull(dto);
    Assert.True(dto!.Authenticated);
    Assert.Equal("verificado por teste de conexao", dto.Detail);
    Assert.True(user.Projects.First().LlmProviders.First().Authenticated);
    await _users.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Veredito negativo continua valendo: se a CLI respondeu que NAO esta autenticada,
  /// o snapshot verificado e derrubado — a protecao e so contra o desconhecido.</summary>
  [Fact]
  public async Task Reprobe_SmokeNega_DerrubaAutenticacaoVerificada()
  {
    var provider = AiProviderAggregate.Create("GitHub Copilot", null, false);
    var seed = UserLlmProviderRef.Create(provider.Id);
    seed.SetReadiness(installed: true, authenticated: true, detail: null);
    var user = Wire(provider, "copilot", seed);
    _probe.ProbeAsync("copilot", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, null, "nao verificavel", @"C:\tools\copilot.cmd"));
    _smoke.SmokeAsync("copilot", Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

    var dto = await NewService().ReprobeAsync(provider.Id.Value, null);

    Assert.NotNull(dto);
    Assert.False(dto!.Authenticated);
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// Verificacao de FUNDO (pos-login) com autenticacao verificada e recente nao gasta uma
  /// chamada real de LLM: o smoke do copilot leva 12-19s e custa creditos, e rodava a cada
  /// carga de tela.
  /// </summary>
  [Fact]
  public async Task Reprobe_DeFundo_ComVerificacaoRecente_NaoRodaSmoke()
  {
    var provider = AiProviderAggregate.Create("GitHub Copilot", null, false);
    var seed = UserLlmProviderRef.Create(provider.Id);
    seed.SetReadiness(installed: true, authenticated: true, detail: null);
    Wire(provider, "copilot", seed);
    _probe.ProbeAsync("copilot", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, null, "nao verificavel", @"C:\tools\copilot.cmd"));

    var dto = await NewService().ReprobeAsync(provider.Id.Value, null, forceSmoke: false);

    Assert.NotNull(dto);
    Assert.True(dto!.Authenticated);
    await _smoke.DidNotReceive().SmokeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Sem autenticacao verificada, a verificacao de fundo AINDA testa — e assim que o
  /// status se recupera sozinho depois de uma queda real.</summary>
  [Fact]
  public async Task Reprobe_DeFundo_SemVerificacao_RodaSmokeERecupera()
  {
    var provider = AiProviderAggregate.Create("GitHub Copilot", null, false);
    var seed = UserLlmProviderRef.Create(provider.Id);
    seed.SetReadiness(installed: true, authenticated: false, detail: "Teste de conexao falhou");
    Wire(provider, "copilot", seed);
    _probe.ProbeAsync("copilot", Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, null, "nao verificavel", @"C:\tools\copilot.cmd"));
    _smoke.SmokeAsync("copilot", Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

    var dto = await NewService().ReprobeAsync(provider.Id.Value, null, forceSmoke: false);

    Assert.NotNull(dto);
    Assert.True(dto!.Authenticated);
    await _smoke.Received(1).SmokeAsync("copilot", Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Reprobe_UnknownProvider_ReturnsNull()
  {
    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns((AiProviderAggregate?)null);

    var dto = await NewService().ReprobeAsync(Guid.NewGuid(), null);

    Assert.Null(dto);
    await _probe.DidNotReceive().ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// REGRESSAO: bastava abrir a tela para todo provider do escopo virar entrada em
  /// <c>llmProviders[]</c>. Isso apagava a diferenca entre "liberado pelo admin" e "existe no
  /// catalogo" — foi assim que documentos de usuario ficaram com as 4 CLIs, tres delas com
  /// "nao encontrada no PATH". Provider nao liberado nao aparece, nao e sondado e NAO cria
  /// vinculo.
  /// </summary>
  [Fact]
  public async Task GetForUser_ProviderNaoLiberado_NaoApareceNaoSondaENaoCriaVinculo()
  {
    var provider = AiProviderAggregate.Create("Anthropic", null, false);
    var user = Wire(provider, "claude", granted: false);

    var rows = await NewService().GetForUserAsync(null);

    Assert.Empty(rows);
    Assert.Empty(user.Projects.First().LlmProviders);
    await _probe.DidNotReceive().ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _users.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Re-testar/reautenticar um provider nao liberado tambem nao pode conceder por
  /// efeito colateral: devolve null sem sondar.</summary>
  [Fact]
  public async Task Reprobe_ProviderNaoLiberado_ReturnsNullSemSondar()
  {
    var provider = AiProviderAggregate.Create("Anthropic", null, false);
    var user = Wire(provider, "claude", granted: false);

    var dto = await NewService().ReprobeAsync(provider.Id.Value, null);

    Assert.Null(dto);
    Assert.Empty(user.Projects.First().LlmProviders);
    await _probe.DidNotReceive().ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _users.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }
}
