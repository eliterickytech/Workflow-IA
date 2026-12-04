using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Configuration;
using MediatR;
using PeopleBudget.Orchestrator.Application.Queries.Cli;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.IO;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Hub SignalR para Portal Admin pilotar uma sessao CLI.
///
/// Endpoint: /hubs/cli
///
/// Lifecycle:
///   - Cliente: HubConnection.invoke("Start", activityId, cliTool) -> retorna sessionId
///   - Cliente: HubConnection.invoke("SendInput", sessionId, text)
///   - Cliente: HubConnection.invoke("Stop", sessionId)
///
/// Server -> Cliente events (grupo == sessionId):
///   - "Output" (sessionId, chunk)
///   - "Exit" (sessionId, exitCode)
/// </summary>
[Authorize]
public sealed class CliHub : Hub
{
  private readonly ICliSessionManager _sessions;
  private readonly ISender _mediator;
  private readonly CliLauncherOptions _cliOptions;
  private readonly ICliToolResolver _cliTools;
  private readonly ICliSessionUserResolver _sessionUser;
  private readonly CliLoginAuthMonitor _loginMonitor;
  private readonly IUserRepository? _users;
  private readonly ISecretProtector? _secrets;

  public CliHub(
    ICliSessionManager sessions,
    ISender mediator,
    IOptions<CliLauncherOptions> cliOptions,
    ICliToolResolver cliTools,
    ICliSessionUserResolver sessionUser,
    CliLoginAuthMonitor loginMonitor,
    IUserRepository? users = null,
    ISecretProtector? secrets = null)
  {
    _sessions = sessions;
    _users = users;
    _secrets = secrets;
    _mediator = mediator;
    _cliOptions = cliOptions.Value;
    _cliTools = cliTools;
    _sessionUser = sessionUser;
    _loginMonitor = loginMonitor;
  }

  /// <summary>Inicia uma nova sessao CLI vinculada a uma Activity. Cliente
  /// e auto-inscrito no grupo correspondente para receber Output/Exit.</summary>
  public async Task<string> Start(string activityId, string llmProviderId)
  {
    if (string.IsNullOrWhiteSpace(activityId) || !Guid.TryParse(activityId, out var actGuid))
      throw new HubException("ActivityId invalido.");

    if (string.IsNullOrWhiteSpace(llmProviderId) || !Guid.TryParse(llmProviderId, out var providerGuid))
      throw new HubException("LlmProviderId invalido (Id do provider cadastrado).");

    var ctx = await _mediator.Send(new GetCliStartContextQuery(actGuid), Context.ConnectionAborted)
      ?? throw new HubException("Activity nao encontrada.");

    var prompt =
      $"Iniciar atividade {ctx.Code} ({ctx.Title}). " +
      $"ActivityId: {ctx.ActivityId}. Workflow: {ctx.WorkflowId}. " +
      $"Projeto: {ctx.ProjectName ?? "(desconhecido)"}.";

    var cwd = ResolveWorkingDirectory();
    var cliTool = await _cliTools.ResolveToolNameAsync(new AiProviderId(providerGuid), Context.ConnectionAborted)
      ?? throw new HubException("Provider nao mapeia para nenhuma CLI conhecida (claude, codex, gemini, copilot, kiro).");
    using var launchScope = await KiroLaunchScopeAsync(cliTool, providerGuid);
    var sessionId = _sessions.Start(activityId, cliTool, prompt, cwd);
    await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(sessionId));
    return sessionId;
  }

  /// <summary>
  /// Inicia uma sessao de LOGIN da CLI do provider (RIC-117 Fase 2). O
  /// device-flow (codigo + URL) chega ao cliente pelos mesmos eventos
  /// Output/Exit; o usuario conclui o OAuth no browser e a propria CLI grava a
  /// credencial no host. O orquestrador nunca ve usuario, senha ou token.
  /// </summary>
  public async Task<string> StartLogin(string llmProviderId)
  {
    if (string.IsNullOrWhiteSpace(llmProviderId) || !Guid.TryParse(llmProviderId, out var providerGuid))
      throw new HubException("LlmProviderId invalido (Id do provider cadastrado).");

    var cliTool = await _cliTools.ResolveToolNameAsync(new AiProviderId(providerGuid), Context.ConnectionAborted)
      ?? throw new HubException("Provider nao mapeia para nenhuma CLI conhecida (claude, codex, gemini, copilot, kiro).");

    var sessionId = _sessions.StartLogin(cliTool, ResolveWorkingDirectory());

    if (_sessionUser.Resolve() is { } userId)
      _loginMonitor.TrackLogin(sessionId, userId, providerGuid, cliTool);

    await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(sessionId));
    return sessionId;
  }

  /// <summary>Prompt trivial do teste de conexao (mesmo default do PreflightService):
  /// a LLM so precisa responder algo com exit 0 para provar que a CLI esta
  /// autenticada e funcional.</summary>
  private const string SmokePrompt = "responda apenas OK";

  /// <summary>
  /// Inicia um TESTE DE CONEXAO (smoke) da CLI do provider: roda um prompt trivial
  /// headless que responde e encerra. O prompt enviado e a resposta da LLM chegam
  /// ao cliente pelos mesmos eventos Output/Exit; o exit code revela se a CLI esta
  /// autenticada/funcional. Nenhuma credencial trafega pelo orquestrador.
  /// </summary>
  public async Task<string> StartSmokeTest(string llmProviderId)
  {
    if (string.IsNullOrWhiteSpace(llmProviderId) || !Guid.TryParse(llmProviderId, out var providerGuid))
      throw new HubException("LlmProviderId invalido (Id do provider cadastrado).");

    var cliTool = await _cliTools.ResolveToolNameAsync(new AiProviderId(providerGuid), Context.ConnectionAborted)
      ?? throw new HubException("Provider nao mapeia para nenhuma CLI conhecida (claude, codex, gemini, copilot, kiro).");

    using var launchScope = await KiroLaunchScopeAsync(cliTool, providerGuid);
    var sessionId = _sessions.StartSmoke(cliTool, SmokePrompt, ResolveWorkingDirectory());

    if (_sessionUser.Resolve() is { } userId)
      _loginMonitor.TrackSmoke(sessionId, userId, providerGuid, cliTool);

    await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(sessionId));
    return sessionId;
  }

  /// <summary>Working directory das sessoes deste hub: Cli:WorkingDirectory do appsettings
  /// quando valido, senao a cadeia padrao do resolvedor unico (raiz do repo, depois cwd).</summary>
  private string ResolveWorkingDirectory()
    => WorkingDirectoryResolver.Resolve(_cliOptions.WorkingDirectory);

  /// <summary>Re-inscreve um cliente em uma sessao ja existente (reconect).</summary>
  public Task Attach(string sessionId) =>
    Groups.AddToGroupAsync(Context.ConnectionId, GroupName(sessionId));

  /// <summary>Envia texto para stdin do processo da sessao.</summary>
  public Task<bool> SendInput(string sessionId, string text)
  {
    if (string.IsNullOrEmpty(sessionId)) throw new HubException("sessionId obrigatorio.");
    var ok = _sessions.SendInput(sessionId, text);
    return Task.FromResult(ok);
  }

  /// <summary>Redimensiona o terminal da sessao (vindo do fit-addon do xterm
  /// no front quando o container muda de tamanho).</summary>
  public Task<bool> Resize(string sessionId, int cols, int rows)
  {
    if (string.IsNullOrEmpty(sessionId)) throw new HubException("sessionId obrigatorio.");
    var ok = _sessions.Resize(sessionId, cols, rows);
    return Task.FromResult(ok);
  }

  /// <summary>Encerra a sessao (mata o processo).</summary>
  public Task<bool> Stop(string sessionId)
  {
    if (string.IsNullOrEmpty(sessionId)) throw new HubException("sessionId obrigatorio.");
    var ok = _sessions.Stop(sessionId);
    return Task.FromResult(ok);
  }

  private async Task<CliProviderLaunchScope?> KiroLaunchScopeAsync(string tool, Guid providerId)
  {
    if (tool != "kiro") return null;
    if (_sessionUser.Resolve() is not { } userId || _sessionUser.ResolveProjectId() is not { } projectId)
      throw new HubException("Selecione o projeto e o usuario antes de iniciar o Kiro.");
    if (_users is null || _secrets is null)
      throw new HubException("Servico de credenciais da CLI indisponivel.");
    var user = await _users.GetByIdAsync(new UserId(userId), Context.ConnectionAborted);
    var provider = user?.MembershipByProject(new ProjectId(projectId))?.LlmProviders
      .FirstOrDefault(reference => reference.LlmProviderId.Value == providerId);
    var key = string.IsNullOrWhiteSpace(provider?.ApiTokenEncrypted) ? null : _secrets.Unprotect(provider.ApiTokenEncrypted);
    return new CliProviderLaunchScope(tool, $"portal:{userId}:{projectId}:{providerId}", key);
  }

  internal static string GroupName(string sessionId) => $"cli:{sessionId}";
}
