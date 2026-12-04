using PeopleBudget.Orchestrator.Domain.Catalogs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Shared.IO;
using CliExecutionRole = PeopleBudget.Orchestrator.Shared.Hooks.CliExecutionRole;
using WorkingBranchName = PeopleBudget.Orchestrator.Shared.Git.WorkingBranchName;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;

/// <summary>
/// Politica de roteamento CLI vs API (ver ExecutionRouteOptions):
///   Mode="cli"  -> sempre CLI (perfil do provider ou DefaultCliTool);
///   Mode="api"  -> sempre API (OpenAI-compat/Azure via factory existente);
///   Mode="auto" -> provider do agente mapeia para CLI conhecida? CLI.
///                  Excecao: apiKey resolvida + PreferApiWhenTokenPresent -> API.
///                  Provider sem CLI conhecida (ou nulo) -> API (fallback atual).
/// </summary>
public sealed class ChatClientRouter : IChatClientRouter
{
  private readonly ICliSessionManager _sessions;
  private readonly IAgentConnectionInfoResolver _connectionInfoResolver;
  private readonly IOpenAIChatClientFactory _openAiChatClientFactory;
  private readonly AgentFrameworkOptions _options;
  private readonly CliLauncherOptions _cliOptions;
  private readonly ILoggerFactory _loggerFactory;
  private readonly ILogger<ChatClientRouter> _logger;
  private readonly IAuditLogService? _audit;
  private readonly ICliConversationStore? _conversations;
  private readonly IPromptTemplateRepository? _promptTemplates;
  private readonly IAgentWorkspaceEnvelope? _workspaceEnvelope;

  public ChatClientRouter(
    ICliSessionManager sessions,
    IAgentConnectionInfoResolver connectionInfoResolver,
    IOpenAIChatClientFactory openAiChatClientFactory,
    IOptions<AgentFrameworkOptions> options,
    IOptions<CliLauncherOptions> cliOptions,
    ILoggerFactory loggerFactory,
    IAuditLogService? audit = null,
    ICliConversationStore? conversations = null,
    IPromptTemplateRepository? promptTemplates = null,
    IAgentWorkspaceEnvelope? workspaceEnvelope = null)
  {
    _sessions = sessions;
    _connectionInfoResolver = connectionInfoResolver;
    _openAiChatClientFactory = openAiChatClientFactory;
    _options = options.Value;
    _cliOptions = cliOptions.Value;
    _loggerFactory = loggerFactory;
    _logger = loggerFactory.CreateLogger<ChatClientRouter>();
    _audit = audit;
    _conversations = conversations;
    _promptTemplates = promptTemplates;
    _workspaceEnvelope = workspaceEnvelope;
  }

  public async Task<ResolvedChatClientRoute> ResolveAsync(AgentExecutionRequest request, CancellationToken ct = default)
  {
    var route = _options.ExecutionRoute;
    var mode = (request.RouteModeOverride ?? route.Mode ?? ExecutionRouteModes.Auto)
      .Trim().ToLowerInvariant();
    if (mode is not (ExecutionRouteModes.Auto or ExecutionRouteModes.Api or ExecutionRouteModes.Cli))
      throw new InvalidOperationException("Rota de execucao invalida. Selecione api, cli ou auto.");
    var providerName = request.LlmConfig.ProviderName;
    var profile = CliToolCatalog.ByProviderName(providerName);
    var hasApiKey = !string.IsNullOrWhiteSpace(request.LlmConfig.ApiKey);
    var isKiro = profile?.ToolName == "kiro";
    if (isKiro && mode == ExecutionRouteModes.Api)
      throw new InvalidOperationException("Kiro usa CLI local ou CLI no Worker remoto. API de inferencia nao homologada; selecione o canal CLI. A chave Kiro autentica a CLI.");

    var useCli = mode switch
    {
      ExecutionRouteModes.Cli => true,
      ExecutionRouteModes.Api => false,
      _ => isKiro || (profile is not null && !(hasApiKey && route.PreferApiWhenTokenPresent))
    };

    if (useCli)
    {
      profile ??= ResolveConfiguredFallback(route, providerName);

      var resolved = await CreateCliRouteAsync(request, profile, ct);
      _logger.LogInformation(
        "ChatClientRouter: agent={Agent} provider={Provider} mode={Mode} apiKey={HasKey} -> {Route}",
        request.Agent.Name, providerName, mode, hasApiKey, resolved.RouteName);
      return resolved;
    }

    var connection = _connectionInfoResolver.Resolve(request);
    var client = _openAiChatClientFactory.Create(connection);
    var routeName = connection.ProviderKind == AgentProviderKind.AzureOpenAI
      ? "api:azure-openai"
      : "api:openai";

    _logger.LogInformation(
      "ChatClientRouter: agent={Agent} provider={Provider} mode={Mode} apiKey={HasKey} -> {Route}",
      request.Agent.Name, providerName, mode, hasApiKey, routeName);

    return new ResolvedChatClientRoute(client, routeName, false);
  }

  /// <summary>
  /// CLI a usar quando o provider do agente nao mapeia para nenhuma das quatro conhecidas.
  /// Vem de <c>AgentFramework:ExecutionRoute:DefaultCliTool</c>.
  ///
  /// Falta de configuracao FALHA aqui, de proposito. Antes o roteador caia em
  /// <c>CliToolCatalog.Claude</c>, o que escolhia um provider sozinho: a execucao seguia
  /// numa CLI que o usuario nao pediu e pode nao ter instalada nem autenticada, e o erro
  /// so aparecia adiante como falha de auth, sem ligacao aparente com a escolha silenciosa.
  /// </summary>
  private static CliToolDefinition ResolveConfiguredFallback(
    ExecutionRouteOptions route,
    string? providerName)
  {
    if (string.IsNullOrWhiteSpace(route.DefaultCliTool))
      throw new InvalidOperationException(
        $"Rota CLI exigida para o provider '{providerName ?? "(nenhum)"}', que nao mapeia para " +
        "nenhuma CLI conhecida, e 'AgentFramework:ExecutionRoute:DefaultCliTool' nao esta " +
        $"configurado. Informe uma das ferramentas suportadas ({DescribeLlmTools()}) ou use um " +
        "provider com CLI conhecida.");

    return CliToolCatalog.ByToolName(route.DefaultCliTool)
      ?? throw new InvalidOperationException(
        $"'AgentFramework:ExecutionRoute:DefaultCliTool' = '{route.DefaultCliTool}' nao " +
        $"corresponde a nenhuma CLI do catalogo ({DescribeLlmTools()}).");
  }

  private static string DescribeLlmTools() => string.Join(", ", CliToolCatalog.LlmToolNames);

  private async Task<ResolvedChatClientRoute> CreateCliRouteAsync(
    AgentExecutionRequest request,
    CliToolDefinition profile,
    CancellationToken ct)
  {
    var sessionTag = ResolveSessionTag(request, _options.ExecutionRoute.CliSessionScope);

    var cwd = ResolveWorkingDirectory(request);
    if (profile.ToolName == "kiro")
      sessionTag += $"|{request.UserId}|{request.ProjectId}|{request.Agent.Name}|{cwd}";
    var preamble = await RenderOrchestratorPreambleAsync(request, cwd, ct);
    var resources = profile.ToolName == "kiro" ? await KiroResourcesAsync(request, ct) : null;

    var client = new CliChatClient(
      _sessions,
      profile,
      cwd,
      sessionTag,
      preamble,
      _loggerFactory.CreateLogger<CliChatClient>(),
      _audit,
      ModelForCli(request),
      new CliExecutionRole(request.Agent.Name, WorkingBranchName.IssueKeyOf(request.Activity)),
      _conversations,
      request.RemainingBudgetUsd,
      apiKey: profile.ToolName == "kiro" ? request.LlmConfig.ApiKey : null,
      resources: resources);

    return new ResolvedChatClientRoute(client, $"cli:{profile.ToolName}", true, profile.ToolName);
  }

  private async Task<CliAgentResources> KiroResourcesAsync(AgentExecutionRequest request, CancellationToken ct)
  {
    if (!request.Agent.Skills.Any(skill => skill.IsActive))
      return new(string.Empty, [], request.AllowedTools ?? []);
    var root = request.Workspace?.RootPath;
    if (_workspaceEnvelope is null || string.IsNullOrWhiteSpace(root))
      throw new InvalidOperationException("Envelope das skills Kiro indisponivel. Nenhum contexto pessoal sera usado como substituto.");
    var skills = await _workspaceEnvelope.MaterializeResourcesAsync(request.Agent, root, request.ProjectId, ct);
    return new(string.Empty, skills, request.AllowedTools ?? []);
  }

  /// <summary>
  /// Identidade da sessao de CLI. E a EXECUCAO que manda, nao a atividade (RIC-227, Frente 6).
  ///
  /// <para>Usar o activityId fazia duas execucoes da mesma atividade compartilharem a mesma
  /// tag — foi o que aconteceu em 03/08, com dois spawns simultaneos sob o mesmo identificador.
  /// Alem de confundir a trilha, isso bloqueia a continuidade de sessao por execucao
  /// (RIC-66): retomar uma conversa exige que a tag pertenca a uma execucao so.</para>
  ///
  /// <para>Com <c>CliSessionScope = "step"</c> a ordem da etapa entra na tag, e cada etapa
  /// ganha conversa propria; com <c>"turn"</c> entra tambem o turno, dando conversa propria a
  /// cada participante de uma mesa redonda. Etapa sem turno cai no comportamento de etapa —
  /// <c>"turn"</c> e o corte mais fino disponivel, nao um terceiro modo incompativel. E ate onde o contexto se estende — e, por isso, quanto a execucao
  /// consome: ver <see cref="ExecutionRouteOptions.CliSessionScope"/> para os numeros que
  /// motivaram a opcao. A tag e chave interna do repositorio de conversas; o identificador que
  /// vai para a CLI em <c>--session-id</c>/<c>--resume</c> e o da conversa, entao compor a tag
  /// nao afeta o contrato da ferramenta.</para>
  /// </summary>
  /// <para>Subagente (chamado por outro agente no mesmo passo) tem sempre conversa propria,
  /// qualquer que seja o escopo: retomar a do agente que o chamou misturaria os dois papeis.</para>
  internal static string ResolveSessionTag(AgentExecutionRequest request, string sessionScope)
  {
    var root = request.ExecutionId?.ToString()
      ?? request.ActivityId?.ToString()
      ?? Guid.NewGuid().ToString();

    if (request.SubAgentDepth > 0)
      return $"{root}:step-{request.Step.Order}:sub-{request.Agent.Name}";

    if (string.Equals(sessionScope, CliSessionScopes.Turn, StringComparison.OrdinalIgnoreCase))
      return request.TurnIndex is { } turn
        ? $"{root}:step-{request.Step.Order}:turn-{turn}"
        : $"{root}:step-{request.Step.Order}";

    return string.Equals(sessionScope, CliSessionScopes.Step, StringComparison.OrdinalIgnoreCase)
      ? $"{root}:step-{request.Step.Order}"
      : root;
  }

  /// <summary>
  /// Modelo repassado a CLI. So vai quando foi ESCOLHIDO — pelo agente ou pelo catalogo do
  /// provider (RIC-227, Frente 8).
  ///
  /// <para>O fallback do resolvedor e <c>gpt-4o-mini</c>, um modelo de API. Com o catalogo do
  /// provider copilot vazio, esse nome chegou a ferramenta como <c>--model</c> e ela respondeu
  /// <c>Model "gpt-4o-mini" is not available</c> — tres tentativas, execucao perdida. Sem
  /// escolha deliberada, a CLI usa o proprio padrao, que e o comportamento correto.</para>
  /// </summary>
  private string? ModelForCli(AgentExecutionRequest request)
  {
    var config = request.LlmConfig;
    if (config is null || string.IsNullOrWhiteSpace(config.ModelName))
      return null;

    if (config.ModelIsExplicit)
      return config.ModelName;

    _logger.LogInformation(
      "Modelo '{Model}' do agente {Agent} e fallback do resolvedor, nao escolha de catalogo: "
      + "nao sera imposto a CLI, que usara o proprio padrao.",
      config.ModelName, request.Agent.Name);

    return null;
  }

  /// <summary>
  /// CWD da execucao, em ordem: o repositorio de destino do passo; senao a RAIZ DO
  /// WORKSPACE da execucao (<c>pb-exec/{id}</c>), que e neutra; so entao o
  /// Cli:WorkingDirectory do appsettings.
  ///
  /// <para>A raiz do hub saiu da cadeia de propósito (RIC-227, Frente 7). Ela entrou aqui
  /// para o agente enxergar AGENTS.md/.ai, mas o preco apareceu em 03/08: com cwd no hub,
  /// o agente do passo 1 leu as instrucoes de orquestracao de la, invocou a skill
  /// <c>workflow-sdd-simple</c> e passou a conduzir o fluxo inteiro dentro do proprio
  /// passo — mesa redonda, subagentes e uma segunda execucao no banco. O contexto que o
  /// agente precisa e injetado no prompt; o que ele NAO pode achar no disco e o manual de
  /// como ser o orquestrador.</para>
  /// </summary>
  private string ResolveWorkingDirectory(AgentExecutionRequest request)
  {
    var resolved = WorkingDirectoryResolver.ResolveOrNull(
      request.Workspace?.RepositoryPath,
      request.Workspace?.RootPath,
      _cliOptions.WorkingDirectory);

    if (resolved is null)
    {
      var fallback = WorkingDirectoryResolver.Resolve();
      _logger.LogWarning(
        "Nenhum diretorio de trabalho utilizavel para o agente {Agent} (workspace sem repositorio e sem raiz). "
        + "Caindo em '{Fallback}'. Se for o repositorio do orquestrador, o agente pode assumir o papel de "
        + "orquestrador — ver RIC-227, Frente 7.",
        request.Agent.Name, fallback);
      return fallback;
    }

    if (WorkingDirectoryResolver.IsInsideRepositoryRoot(resolved))
    {
      _logger.LogWarning(
        "O agente {Agent} vai rodar DENTRO do repositorio do orquestrador ('{Cwd}'). Ali existem AGENTS.md e as "
        + "skills workflow-*, que ensinam a conduzir o fluxo inteiro: risco de o passo virar orquestrador.",
        request.Agent.Name, resolved);
    }

    return resolved;
  }

  private async Task<string> RenderOrchestratorPreambleAsync(AgentExecutionRequest request, string cwd, CancellationToken ct)
  {
    var name = AgentPromptTemplateNames.CliStepPreamble;
    var template = _promptTemplates is null ? null : await _promptTemplates.GetByNameAsync(name, ct);
    if (template is null || !template.IsActive || string.IsNullOrWhiteSpace(template.Content)
        || (template.ProjectId is Guid owner && owner != request.ProjectId))
      throw new InvalidOperationException($"Template operacional '{name}' ausente, inativo, vazio ou fora do projeto da execucao. Configure-o no Portal antes de executar a CLI.");

    var values = new Dictionary<string, string>(StringComparer.Ordinal)
    {
      ["WorkflowName"] = request.Workflow.Name,
      ["StepOrder"] = request.Step.Order.ToString(CultureInfo.InvariantCulture),
      ["AgentName"] = request.Agent.Name,
      ["Activity"] = request.Activity,
      ["ActivityId"] = request.ActivityId?.ToString() ?? "(null)",
      ["ExecutionId"] = request.ExecutionId?.ToString() ?? "(null)",
      ["WorkingDirectory"] = cwd
    };
    var rendered = Regex.Replace(template.Content, @"\{\{(?<key>[^{}]+)\}\}", match =>
      values.TryGetValue(match.Groups["key"].Value, out var value)
        ? value
        : throw new InvalidOperationException($"Placeholder desconhecido '{match.Value}' no template operacional '{name}'."));
    _logger.LogInformation("Template operacional CLI: {Template} versao {Version}", template.Name, template.Version);
    return rendered;
  }
}
