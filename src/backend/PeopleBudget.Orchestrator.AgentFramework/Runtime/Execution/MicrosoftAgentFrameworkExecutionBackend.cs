using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution;

/// <summary>
/// Backend unificado de execucao via MAF (Microsoft.Agents.AI). O
/// IChatClientRouter decide a rota (API com apiKey ou CLI embrulhada em
/// CliChatClient) e este backend cria um AIAgent REAL (ChatClientAgent)
/// sobre o IChatClient da rota — o step roda da MESMA forma nas duas.
///
/// Consequencia importante na rota API: o loop de function invocation e do
/// proprio ChatClientAgent — tools em ChatOptions sao INVOCADAS pelo agente
/// (nao apenas anunciadas ao modelo). Na rota CLI tools MAF nao entram; a
/// CLI usa o ecossistema dela (ponte MCP e evolucao futura).
///
/// Este backend tambem aceita os nomes de backend CLI (claude-cli etc.) —
/// e o UNICO caminho de execucao desde a aposentadoria do
/// ClaudeCliExecutionBackend legado (RIC-61 I3).
/// </summary>
public class MicrosoftAgentFrameworkExecutionBackend : IAgentExecutionBackend
{
  private static readonly string[] UnifiedCliBackendNames =
    ["claude-cli", "claude", "anthropic", "codex-cli", "gemini-cli", "copilot-cli", "kiro-cli", "azure-openai"];

  private readonly IChatClientRouter _chatClientRouter;
  private readonly IAgentToolProvider _toolProvider;
  private readonly IAgentExecutionRunOptionsFactory _runOptionsFactory;
  private readonly IAgentExecutionResultFactory _resultFactory;
  private readonly IAgentExecutionTimeoutFactory _timeoutFactory;
  private readonly ILogger<MicrosoftAgentFrameworkExecutionBackend> _logger;
  private readonly WorkspaceAgentTools? _workspaceTools;

  public MicrosoftAgentFrameworkExecutionBackend(
    IChatClientRouter chatClientRouter,
    IAgentToolProvider toolProvider,
    IAgentExecutionRunOptionsFactory runOptionsFactory,
    IAgentExecutionResultFactory resultFactory,
    IAgentExecutionTimeoutFactory timeoutFactory,
    ILogger<MicrosoftAgentFrameworkExecutionBackend> logger,
    WorkspaceAgentTools? workspaceTools = null)
  {
    _chatClientRouter = chatClientRouter;
    _toolProvider = toolProvider;
    _runOptionsFactory = runOptionsFactory;
    _resultFactory = resultFactory;
    _timeoutFactory = timeoutFactory;
    _logger = logger;
    _workspaceTools = workspaceTools;
  }

  public string Name => "microsoft-agents-openai";

  public bool CanHandle(string backendName)
    => backendName.Equals(Name, StringComparison.OrdinalIgnoreCase) ||
       backendName.Equals("maf", StringComparison.OrdinalIgnoreCase) ||
       backendName.Equals("openai", StringComparison.OrdinalIgnoreCase) ||
       UnifiedCliBackendNames.Contains(backendName, StringComparer.OrdinalIgnoreCase);

  public async Task<AgentExecutionResult> ExecuteAsync(
    AgentExecutionRequest request,
    CancellationToken ct = default)
  {
    ResolvedChatClientRoute? route = null;

    try
    {
      Application.Services.ExecutionProgressScope.Current?.SetPhase("PreparingAgent");
      route = await _chatClientRouter.ResolveAsync(request, ct);

      var providedTools = await _toolProvider.CreateAsync(request, ct);
      if (!route.IsCli && _workspaceTools is not null)
        providedTools.SetTools([.. providedTools.Tools, .. _workspaceTools.Create(request, providedTools)]);

      var agent = new ChatClientAgent(route.Client, new ChatClientAgentOptions
      {
        Name = request.Agent.Name,
        Description = request.Agent.Description,
        ChatOptions = new ChatOptions { Tools = providedTools.Tools.ToList() }
      });

      var runOptions = _runOptionsFactory.Create(request);

      _logger.LogInformation(
        "MicrosoftAgentFrameworkExecutionBackend: agent={Agent} route={Route} tools={Tools}",
        request.Agent.Name, route.RouteName, providedTools.Tools.Count);

      using var timeoutCts = _timeoutFactory.Create(route.IsCli, ct);

      var session = await agent.CreateSessionAsync(cancellationToken: timeoutCts.Token);

      Application.Services.ExecutionProgressScope.Current?.SetPhase("WaitingForModel");
      var response = await agent.RunAsync(
        request.Composed.Messages, session, runOptions, timeoutCts.Token);

      var measured = route.IsCli
        ? (route.Client as Providers.Cli.CliChatClient)?.LastUsage
        : Workflow.LlmUsageEstimator.FromProvider(response.Usage);

      return _resultFactory.CreateSuccess(Name, response, providedTools.Invocations, measured)
        with { UsageSource = measured is null ? null : route.RouteName };
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      return _resultFactory.CreateTimeoutFailure(
        Name, _timeoutFactory.GetTimeoutMinutes(route?.IsCli ?? false));
    }
    catch (Providers.Cli.CliTurnLimitException ex)
    {
      return new AgentExecutionResult(
        Name, false, string.Empty, ex.Message, null, string.Empty, ex.ToString(),
        TurnLimitExceeded: true);
    }
    catch (CliChatException ex)
    {
      return new AgentExecutionResult(
        Name, false, string.Empty, ex.Message, ex.ExitCode, string.Empty, ex.ToString());
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return _resultFactory.CreateUnhandledFailure(Name, ex);
    }
  }
}
