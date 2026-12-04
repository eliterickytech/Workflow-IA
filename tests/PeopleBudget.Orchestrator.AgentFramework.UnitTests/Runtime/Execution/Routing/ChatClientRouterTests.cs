using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Routing;

public class ChatClientRouterTests
{
  [Fact]
  public async Task Resolve_ReloadsPreambleEditedInPortalAndInterpolatesOnlyTemplateTokens()
  {
    var template = PromptTemplateFixture.CreateTemplate();
    _templates.GetByNameAsync(template.Name, Arg.Any<CancellationToken>()).Returns(template);
    var router = CreateRouter();
    template.Update(template.Name, "VERSAO UM {{AgentName}} {{Activity}}", Guid.NewGuid(), version: "v2");
    var request = Request("anthropic") with { Activity = "Texto com {{AgentName}} literal" };
    var first = PreambleOf(await router.ResolveAsync(request));
    Assert.Contains("VERSAO UM", first);
    Assert.Contains(request.Agent.Name, first);
    Assert.Contains("Texto com {{AgentName}} literal", first);

    template.Update(template.Name, "EDITADO NO PORTAL {{ExecutionId}}", Guid.NewGuid(), version: "v3");
    var second = PreambleOf(await router.ResolveAsync(request));
    Assert.StartsWith("EDITADO NO PORTAL", second);
    Assert.DoesNotContain("VERSAO UM", second);
    await _templates.Received(2).GetByNameAsync(template.Name, Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("missing")]
  [InlineData("inactive")]
  [InlineData("empty")]
  [InlineData("unknown-placeholder")]
  [InlineData("foreign-project")]
  public async Task Resolve_InvalidPreambleStopsCli(string condition)
  {
    var template = PromptTemplateFixture.CreateTemplate();
    if (condition == "inactive") template.Deactivate(Guid.NewGuid());
    if (condition == "empty") template.Update(template.Name, " ", Guid.NewGuid());
    if (condition == "unknown-placeholder") template.Update(template.Name, "{{Desconhecido}}", Guid.NewGuid());
    if (condition == "foreign-project") template.AssignProject(Guid.NewGuid(), Guid.NewGuid());
    _templates.GetByNameAsync(template.Name, Arg.Any<CancellationToken>()).Returns(condition == "missing" ? null : template);
    await Assert.ThrowsAsync<InvalidOperationException>(() => CreateRouter().ResolveAsync(Request("anthropic")));
  }

  [Fact]
  public async Task Resolve_ApiDoesNotLoadCliPreamble()
  {
    await CreateRouter(new ExecutionRouteOptions { Mode = ExecutionRouteModes.Api }).ResolveAsync(Request("anthropic"));
    await _templates.DidNotReceive().GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  private readonly ICliSessionManager _sessions = Substitute.For<ICliSessionManager>();
  private readonly IAgentConnectionInfoResolver _connectionResolver =
    Substitute.For<IAgentConnectionInfoResolver>();
  private readonly IOpenAIChatClientFactory _openAiFactory =
    Substitute.For<IOpenAIChatClientFactory>();
  private readonly PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IPromptTemplateRepository _templates = PromptTemplateFixture.CreateRepository();
  private readonly IChatClient _apiClient = Substitute.For<IChatClient>();

  /// <summary>Request com provider resolvido em LlmConfig.ProviderName (M106) —
  /// o campo denormalizado agent.LlmProviderName nao existe mais.</summary>
  [Fact]
  public async Task Resolve_KiroAutomationKey_DoesNotSelectOpenAiApi()
  {
    var route = await CreateRouter(new ExecutionRouteOptions { PreferApiWhenTokenPresent = true })
      .ResolveAsync(Request("kiro", "fake-kiro-key"));
    Assert.True(route.IsCli);
    Assert.Equal("kiro", route.CliToolName);
    _openAiFactory.DidNotReceive().Create(Arg.Any<AgentConnectionInfo>());
  }

  [Fact]
  public async Task Resolve_KiroExplicitApi_ReportsUnhomologatedChannel()
  {
    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
      CreateRouter(new ExecutionRouteOptions { Mode = ExecutionRouteModes.Api }).ResolveAsync(Request("kiro", "fake-key")));
    Assert.Contains("API de inferencia nao homologada", exception.Message);
    _openAiFactory.DidNotReceive().Create(Arg.Any<AgentConnectionInfo>());
  }

  [Fact]
  public async Task Resolve_KiroUsesAuthorizedEnvelopeFromExecutionRoot_EvenWhenCwdIsRepository()
  {
    var root = CreateTempDirectory();
    var repository = CreateTempDirectory();
    try
    {
      var envelope = Substitute.For<IAgentWorkspaceEnvelope>();
      var request = Request("kiro") with { Workspace = new ExecutionWorkspaceInfo(root, repository, repository, "branch", root, root), ProjectId = Guid.NewGuid() };
      request.Agent.AssignSkill(PeopleBudget.Orchestrator.Domain.ValueObjects.SkillId.CreateNew());
      var approved = new CliSkillResource("portal-read", "d", "CURRENT_PORTAL", []);
      envelope.MaterializeResourcesAsync(request.Agent, root, request.ProjectId, Arg.Any<CancellationToken>()).Returns(new[] { approved });
      var route = await CreateRouter(workspaceEnvelope: envelope).ResolveAsync(request);
      var field = typeof(CliChatClient).GetField("_resources", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
      var context = Assert.IsType<CliAgentResources>(field.GetValue(route.Client));
      Assert.Same(approved, Assert.Single(context.Skills));
      await envelope.Received(1).MaterializeResourcesAsync(request.Agent, root, request.ProjectId, Arg.Any<CancellationToken>());
    }
    finally { Directory.Delete(root, true); Directory.Delete(repository, true); }
  }

  [Fact]
  public async Task Resolve_KiroWithAssignedSkillsAndNoEnvelope_DoesNotUsePersonalResources()
  {
    var request = Request("kiro");
    request.Agent.AssignSkill(PeopleBudget.Orchestrator.Domain.ValueObjects.SkillId.CreateNew());
    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateRouter().ResolveAsync(request));
    Assert.Contains("Envelope das skills Kiro indisponivel", exception.Message);
    await _sessions.DidNotReceiveWithAnyArgs().RunToCompletionAsync(default!, default!, default!, default!);
  }

  private static AgentExecutionRequest Request(string? providerName = null, string apiKey = "")
    => ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig(apiKey, "gpt-4o-mini", null, "unit-test", providerName));

  private ChatClientRouter CreateRouter(
    ExecutionRouteOptions? route = null,
    AgentProviderKind providerKind = AgentProviderKind.OpenAI,
    IAgentWorkspaceEnvelope? workspaceEnvelope = null)
  {
    _connectionResolver
      .Resolve(Arg.Any<AgentExecutionRequest>())
      .Returns(new AgentConnectionInfo(
        providerKind, "key", "https://endpoint/", "gpt-4o-mini", "agent", "desc", "instr"));
    _openAiFactory.Create(Arg.Any<AgentConnectionInfo>()).Returns(_apiClient);

    var options = new AgentFrameworkOptions { ExecutionRoute = route ?? new ExecutionRouteOptions() };

    return new ChatClientRouter(
      _sessions,
      _connectionResolver,
      _openAiFactory,
      MsOptions.Create(options),
      MsOptions.Create(new CliLauncherOptions()),
      NullLoggerFactory.Instance, promptTemplates: _templates, workspaceEnvelope: workspaceEnvelope);
  }

  [Theory]
  [InlineData("anthropic", "claude")]
  [InlineData("openai", "codex")]
  [InlineData("google", "gemini")]
  [InlineData("github", "copilot")]
  public async Task Resolve_ProviderComCliSemApiKey_ShouldRotearParaCli(
    string providerName, string expectedTool)
  {
    var router = CreateRouter();

    var route = await router.ResolveAsync(Request(providerName));

    Assert.True(route.IsCli);
    Assert.Equal(expectedTool, route.CliToolName);
    Assert.Equal($"cli:{expectedTool}", route.RouteName);
    Assert.IsType<CliChatClient>(route.Client);
    _openAiFactory.DidNotReceive().Create(Arg.Any<AgentConnectionInfo>());
  }

  [Fact]
  public async Task Resolve_ProviderCliComTokenSemPreferencia_ShouldManterCli()
  {
    // Economia flat-rate: a presenca de token NAO inverte a rota sozinha.
    var router = CreateRouter(new ExecutionRouteOptions { PreferApiWhenTokenPresent = false });

    var route = await router.ResolveAsync(Request("anthropic", apiKey: "sk-token"));

    Assert.True(route.IsCli);
    Assert.Equal("cli:claude", route.RouteName);
  }

  [Fact]
  public async Task Resolve_ProviderCliComTokenEPreferApi_ShouldRotearParaApi()
  {
    var router = CreateRouter(new ExecutionRouteOptions { PreferApiWhenTokenPresent = true });

    var route = await router.ResolveAsync(Request("anthropic", apiKey: "sk-token"));

    Assert.False(route.IsCli);
    Assert.Equal("api:openai", route.RouteName);
    Assert.Same(_apiClient, route.Client);
  }

  [Fact]
  public async Task Resolve_SemProvider_ShouldRotearParaApi()
  {
    var router = CreateRouter();

    var route = await router.ResolveAsync(Request(providerName: null));

    Assert.False(route.IsCli);
    Assert.Equal("api:openai", route.RouteName);
  }

  [Fact]
  public async Task Resolve_EndpointAzure_ShouldNomearRotaAzure()
  {
    var router = CreateRouter(providerKind: AgentProviderKind.AzureOpenAI);

    var route = await router.ResolveAsync(Request(providerName: null));

    Assert.Equal("api:azure-openai", route.RouteName);
  }

  [Fact]
  public async Task Resolve_ModeCliSemProviderConhecido_ShouldUsarDefaultCliTool()
  {
    var router = CreateRouter(new ExecutionRouteOptions
    {
      Mode = ExecutionRouteModes.Cli,
      DefaultCliTool = "gemini"
    });

    var route = await router.ResolveAsync(Request(providerName: null));

    Assert.True(route.IsCli);
    Assert.Equal("gemini", route.CliToolName);
  }

  /// <summary>
  /// Sem provider conhecido E sem `DefaultCliTool` configurado, o roteador FALHA em vez de
  /// eleger uma CLI. As quatro sao suportadas em pe de igualdade; escolher sozinho levaria
  /// a execucao para uma ferramenta que o usuario pode nao ter instalada nem autenticada,
  /// e o erro apareceria adiante como falha de auth sem ligacao com a escolha.
  /// </summary>
  [Fact]
  public async Task Resolve_ModeCliSemProviderConhecidoESemDefault_ShouldFalhar()
  {
    var router = CreateRouter(new ExecutionRouteOptions { Mode = ExecutionRouteModes.Cli });

    var error = await Assert.ThrowsAsync<InvalidOperationException>(() => router.ResolveAsync(Request(providerName: null)));

    Assert.Contains("DefaultCliTool", error.Message);
  }

  [Fact]
  public async Task Resolve_ModeCliComDefaultDesconhecido_ShouldFalhar()
  {
    var router = CreateRouter(new ExecutionRouteOptions
    {
      Mode = ExecutionRouteModes.Cli,
      DefaultCliTool = "cli-que-nao-existe"
    });

    var error = await Assert.ThrowsAsync<InvalidOperationException>(() => router.ResolveAsync(Request(providerName: null)));

    Assert.Contains("cli-que-nao-existe", error.Message);
  }

  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  public async Task Resolve_ModeCliSemProviderConhecido_ShouldAceitarQualquerCliConfigurada(string cliTool)
  {
    var router = CreateRouter(new ExecutionRouteOptions
    {
      Mode = ExecutionRouteModes.Cli,
      DefaultCliTool = cliTool
    });

    var route = await router.ResolveAsync(Request(providerName: null));

    Assert.True(route.IsCli);
    Assert.Equal(cliTool, route.CliToolName);
  }

  [Fact]
  public async Task Resolve_ModeApiComProviderCli_ShouldForcarApi()
  {
    var router = CreateRouter(new ExecutionRouteOptions { Mode = ExecutionRouteModes.Api });

    var route = await router.ResolveAsync(Request("anthropic"));

    Assert.False(route.IsCli);
  }

  [Fact]
  public async Task Resolve_ModeCliComProviderConhecido_ShouldRespeitarProviderDoAgente()
  {
    var router = CreateRouter(new ExecutionRouteOptions
    {
      Mode = ExecutionRouteModes.Cli,
      DefaultCliTool = "claude"
    });

    var route = await router.ResolveAsync(Request("google"));

    Assert.True(route.IsCli);
    Assert.Equal("gemini", route.CliToolName);
  }

  /// <summary>
  /// Sem repositorio de destino o agente vai para a RAIZ DO WORKSPACE, nunca para o
  /// repositorio do orquestrador (RIC-227, Frente 7). No hub ele encontraria o AGENTS.md e
  /// as skills workflow-*, e assumiria o papel de orquestrador — foi o que aconteceu em
  /// 03/08, quando o agente do passo 1 conduziu o fluxo inteiro dentro do proprio passo.
  /// </summary>
  [Fact]
  public async Task Resolve_SemRepositorio_ShouldUsarRaizDoWorkspaceEnaoORepoDoOrquestrador()
  {
    var workspaceRoot = CreateTempDirectory();
    try
    {
      var router = CreateRouter();
      var request = ExecutionTestFactory.CreateRequest(
        llmConfig: new ResolvedLlmConfig(string.Empty, "gpt-4o-mini", null, "unit-test", "anthropic"),
        workspace: new ExecutionWorkspaceInfo(
          workspaceRoot, string.Empty, string.Empty, "branch", workspaceRoot, workspaceRoot));

      var route = await router.ResolveAsync(request);

      Assert.Contains($"Workspace cwd  : {workspaceRoot}", PreambleOf(route));
    }
    finally
    {
      Directory.Delete(workspaceRoot, recursive: true);
    }
  }

  /// <summary>Havendo repositorio de destino, ele continua ganhando da raiz do workspace —
  /// e onde o Desenvolvedor precisa estar para escrever codigo.</summary>
  [Fact]
  public async Task Resolve_ComRepositorio_ShouldPreferirORepositorioDeDestino()
  {
    var workspaceRoot = CreateTempDirectory();
    var repositoryPath = CreateTempDirectory();
    try
    {
      var router = CreateRouter();
      var request = ExecutionTestFactory.CreateRequest(
        llmConfig: new ResolvedLlmConfig(string.Empty, "gpt-4o-mini", null, "unit-test", "anthropic"),
        workspace: new ExecutionWorkspaceInfo(
          workspaceRoot, repositoryPath, repositoryPath, "branch", workspaceRoot, workspaceRoot));

      var route = await router.ResolveAsync(request);

      Assert.Contains($"Workspace cwd  : {repositoryPath}", PreambleOf(route));
    }
    finally
    {
      Directory.Delete(workspaceRoot, recursive: true);
      Directory.Delete(repositoryPath, recursive: true);
    }
  }

  /// <summary>
  /// O preface delimita o papel. Sem isso ele so diz o que o agente E — e um agente que le
  /// "voce e o ProductOwner" ao lado de um manual de orquestracao conclui, sem desobedecer
  /// nada, que conduzir o workflow faz parte do papel (RIC-227, Frente 7).
  /// </summary>
  [Theory]
  [InlineData("LIMITE DE PAPEL")]
  [InlineData("NAO invoque skill de workflow")]
  [InlineData("NAO abra mesa redonda")]
  [InlineData("track_activity")]
  [InlineData("responda e pare")]
  public async Task Resolve_Preamble_ShouldProibirQueOAgenteAssumaAOrquestracao(string expected)
  {
    var router = CreateRouter();

    var route = await router.ResolveAsync(Request("anthropic"));

    Assert.Contains(expected, PreambleOf(route), StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Modelo de FALLBACK do resolvedor nao vai para a CLI (RIC-227, Frente 8).
  ///
  /// O fallback e <c>gpt-4o-mini</c>, um modelo de API. Com o catalogo do provider copilot
  /// vazio, esse nome chegou a ferramenta como <c>--model</c> e ela respondeu
  /// <c>Model "gpt-4o-mini" is not available</c> — tres tentativas, execucao perdida. Sem
  /// escolha deliberada, a CLI usa o proprio padrao.
  /// </summary>
  [Fact]
  public async Task Resolve_ModeloDeFallback_NaoEImpostoACli()
  {
    var router = CreateRouter();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig(
        string.Empty, "gpt-4o-mini", null, "None", "copilot", ModelIsExplicit: false));

    var route = await router.ResolveAsync(request);

    Assert.Null(ModelOf(route));
  }

  /// <summary>Modelo escolhido no cadastro continua sendo respeitado.</summary>
  [Fact]
  public async Task Resolve_ModeloEscolhido_EPassadoACli()
  {
    var router = CreateRouter();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig(
        string.Empty, "claude-sonnet-4-5", null, "Agent", "anthropic", ModelIsExplicit: true));

    var route = await router.ResolveAsync(request);

    Assert.Equal("claude-sonnet-4-5", ModelOf(route));
  }

  private static string? ModelOf(ResolvedChatClientRoute route)
  {
    var client = Assert.IsType<CliChatClient>(route.Client);
    var field = typeof(CliChatClient).GetField(
      "_model",
      System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    return field?.GetValue(client) as string;
  }

  private static string PreambleOf(ResolvedChatClientRoute route)
  {
    var client = Assert.IsType<CliChatClient>(route.Client);
    var field = typeof(CliChatClient).GetField(
      "_preamble",
      System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    return field?.GetValue(client) as string ?? string.Empty;
  }

  private static string CreateTempDirectory()
  {
    var path = Path.Combine(Path.GetTempPath(), "pb-router-" + Guid.NewGuid().ToString("N")[..8]);
    Directory.CreateDirectory(path);
    return path;
  }

  // ---------- escopo da sessao de CLI (RIC-257) ----------

  /// <summary>
  /// O padrao continua sendo uma conversa por execucao. Nao e inercia: a economia do escopo
  /// por etapa e esperada e ainda nao medida, e trocar o padrao por expectativa foi o que
  /// atrasou este diagnostico.
  /// </summary>
  [Fact]
  public void SessionTag_EscopoPadrao_EUmaConversaPorExecucao()
  {
    var executionId = Guid.NewGuid();
    var passo1 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 1);
    var passo5 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 5);

    var tag1 = ChatClientRouter.ResolveSessionTag(passo1, new ExecutionRouteOptions().CliSessionScope);
    var tag5 = ChatClientRouter.ResolveSessionTag(passo5, new ExecutionRouteOptions().CliSessionScope);

    Assert.Equal(executionId.ToString(), tag1);
    Assert.Equal(tag1, tag5);
  }

  /// <summary>
  /// Com escopo por etapa, etapas distintas da MESMA execucao nao compartilham conversa — e o
  /// que impede a etapa 5 de reenviar, a cada volta, a conversa acumulada das quatro anteriores.
  /// </summary>
  [Fact]
  public void SessionTag_EscopoPorEtapa_SeparaEtapasDaMesmaExecucao()
  {
    var executionId = Guid.NewGuid();
    var passo1 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 1);
    var passo5 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 5);

    var tag1 = ChatClientRouter.ResolveSessionTag(passo1, CliSessionScopes.Step);
    var tag5 = ChatClientRouter.ResolveSessionTag(passo5, CliSessionScopes.Step);

    Assert.NotEqual(tag1, tag5);
    Assert.StartsWith(executionId.ToString(), tag1);
    Assert.EndsWith(":step-5", tag5);
  }

  /// <summary>Duas EXECUCOES nunca compartilham conversa, em qualquer escopo: foi o incidente
  /// de 03/08, dois spawns simultaneos sob o mesmo identificador.</summary>
  [Theory]
  [InlineData(CliSessionScopes.Execution)]
  [InlineData(CliSessionScopes.Step)]
  public void SessionTag_ExecucoesDistintas_NuncaCompartilham(string escopo)
  {
    var a = ExecutionTestFactory.CreateRequest(executionId: Guid.NewGuid(), stepOrder: 3);
    var b = ExecutionTestFactory.CreateRequest(executionId: Guid.NewGuid(), stepOrder: 3);

    Assert.NotEqual(
      ChatClientRouter.ResolveSessionTag(a, escopo),
      ChatClientRouter.ResolveSessionTag(b, escopo));
  }

  /// <summary>O valor do escopo vem de configuracao, onde erro de caixa e comum; "Step" tem
  /// de valer o mesmo que "step", senao a opcao e silenciosamente ignorada.</summary>
  [Theory]
  [InlineData("step")]
  [InlineData("Step")]
  [InlineData("STEP")]
  public void SessionTag_EscopoPorEtapa_IgnoraCaixa(string escopo)
  {
    var request = ExecutionTestFactory.CreateRequest(executionId: Guid.NewGuid(), stepOrder: 4);

    Assert.EndsWith(":step-4", ChatClientRouter.ResolveSessionTag(request, escopo));
  }

  /// <summary>Escopo desconhecido ou ausente cai no comportamento historico em vez de inventar
  /// um terceiro: configuracao errada nao pode mudar o consumo sem ninguem pedir.</summary>
  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("por-turno")]
  public void SessionTag_EscopoDesconhecido_MantemComportamentoHistorico(string escopo)
  {
    var executionId = Guid.NewGuid();
    var request = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 7);

    Assert.Equal(executionId.ToString(), ChatClientRouter.ResolveSessionTag(request, escopo));
  }

  /// <summary>Sem execucao, a atividade responde pela identidade — e o escopo por etapa
  /// continua valendo sobre ela.</summary>
  [Fact]
  public void SessionTag_SemExecucao_UsaAtividade()
  {
    var activityId = Guid.NewGuid();
    var request = ExecutionTestFactory.CreateRequest(activityId: activityId, stepOrder: 2);

    Assert.Equal(activityId.ToString(), ChatClientRouter.ResolveSessionTag(request, CliSessionScopes.Execution));
    Assert.Equal($"{activityId}:step-2", ChatClientRouter.ResolveSessionTag(request, CliSessionScopes.Step));
  }


  // ---------- escopo por turno (RIC-257) ----------

  /// <summary>
  /// O corte por etapa deixou a mesa redonda de fora e ela virou o maior item de consumo: os
  /// quatro turnos dividiam uma conversa e a etapa somou 8,6 milhoes de tokens na
  /// DRHORCAMENTO-9616 — 47% da execucao, a unica etapa que SUBIU em relacao ao baseline.
  /// </summary>
  [Fact]
  public void SessionTag_EscopoPorTurno_SeparaTurnosDaMesmaEtapa()
  {
    var executionId = Guid.NewGuid();
    var t1 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 2) with { TurnIndex = 1 };
    var t3 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 2) with { TurnIndex = 3 };

    var tag1 = ChatClientRouter.ResolveSessionTag(t1, CliSessionScopes.Turn);
    var tag3 = ChatClientRouter.ResolveSessionTag(t3, CliSessionScopes.Turn);

    Assert.NotEqual(tag1, tag3);
    Assert.EndsWith(":step-2:turn-1", tag1);
    Assert.EndsWith(":step-2:turn-3", tag3);
  }

  /// <summary>Etapa comum nao tem turno: <c>turn</c> e o corte mais fino disponivel, nao um
  /// terceiro modo incompativel, entao ali vale o mesmo que <c>step</c>.</summary>
  [Fact]
  public void SessionTag_EscopoPorTurno_SemTurno_ComportaSeComoEtapa()
  {
    var request = ExecutionTestFactory.CreateRequest(executionId: Guid.NewGuid(), stepOrder: 4);

    Assert.Equal(
      ChatClientRouter.ResolveSessionTag(request, CliSessionScopes.Step),
      ChatClientRouter.ResolveSessionTag(request, CliSessionScopes.Turn));
  }

  /// <summary>Turnos de ETAPAS diferentes nunca colidem: sem a ordem na tag, o turno 1 da
  /// etapa 2 e o turno 1 da etapa 6 seriam a mesma conversa.</summary>
  [Fact]
  public void SessionTag_EscopoPorTurno_TurnoIgualEmEtapasDiferentes_NaoColide()
  {
    var executionId = Guid.NewGuid();
    var a = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 2) with { TurnIndex = 1 };
    var b = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 6) with { TurnIndex = 1 };

    Assert.NotEqual(
      ChatClientRouter.ResolveSessionTag(a, CliSessionScopes.Turn),
      ChatClientRouter.ResolveSessionTag(b, CliSessionScopes.Turn));
  }

  /// <summary>Com escopo por ETAPA o turno e ignorado — e justamente a situacao que fazia a
  /// mesa redonda acumular janela; o teste fixa a diferenca entre os dois escopos.</summary>
  [Fact]
  public void SessionTag_EscopoPorEtapa_IgnoraOTurno()
  {
    var executionId = Guid.NewGuid();
    var t1 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 2) with { TurnIndex = 1 };
    var t4 = ExecutionTestFactory.CreateRequest(executionId: executionId, stepOrder: 2) with { TurnIndex = 4 };

    Assert.Equal(
      ChatClientRouter.ResolveSessionTag(t1, CliSessionScopes.Step),
      ChatClientRouter.ResolveSessionTag(t4, CliSessionScopes.Step));
  }

  [Theory]
  [InlineData("turn")]
  [InlineData("Turn")]
  [InlineData("  TURN  ")]
  public void SessionTag_EscopoPorTurno_IgnoraCaixaEEspaco(string escopo)
  {
    var request = ExecutionTestFactory.CreateRequest(executionId: Guid.NewGuid(), stepOrder: 2) with { TurnIndex = 2 };

    Assert.EndsWith(":step-2:turn-2", ChatClientRouter.ResolveSessionTag(request, escopo.Trim()));
  }

}
