using System.Collections.Concurrent;
using System.Text;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Commands.LlmProviders;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Observa as sessoes de LOGIN e de SMOKE das CLIs no PTY e grava o resultado no banco.
/// Login: quando a saida contem o callback de sucesso da CLI
/// (<see cref="CliLoginSuccessDetector"/>) — ou o subcomando de login encerra com exit 0 —
/// marca <c>authenticated=true</c> no snapshot do usuario e avisa o grupo da sessao com o
/// evento <c>LoginSucceeded</c>, para a tela e o header ficarem verdes na hora. Smoke:
/// exit 0 prova que a CLI respondeu autenticada e recebe a mesma marcacao.
///
/// <para>DEVE ser registrado ANTES do <see cref="CliHubBridge"/> no Program.cs: os handlers
/// de OnExit rodam na ordem de assinatura e a marcacao aqui e sincrona — quando o "Exit"
/// chega ao cliente, o banco ja reflete o resultado e o refetch do front nao le estado
/// velho.</para>
/// </summary>
public sealed class CliLoginAuthMonitor : IHostedService
{
  private const int TailCapacity = 16_384;

  private const string LoginSuccessDetail =
    "Autenticacao confirmada pelo login via terminal.";

  private const string SmokeSuccessDetail =
    "Verificado por teste de conexao (a CLI respondeu).";

  private readonly ICliSessionManager _sessions;
  private readonly IServiceScopeFactory _scopes;
  private readonly IHubContext<CliHub> _hub;
  private readonly ILogger<CliLoginAuthMonitor> _logger;

  private readonly ConcurrentDictionary<string, TrackedSession> _tracked = new();
  private Action<string, string>? _outputHandler;
  private Action<string, int>? _exitHandler;

  public CliLoginAuthMonitor(
    ICliSessionManager sessions,
    IServiceScopeFactory scopes,
    IHubContext<CliHub> hub,
    ILogger<CliLoginAuthMonitor> logger)
  {
    _sessions = sessions;
    _scopes = scopes;
    _hub = hub;
    _logger = logger;
  }

  /// <summary>Registra uma sessao de LOGIN para acompanhamento. Sem dono conhecido nao ha
  /// snapshot para atualizar — o chamador so registra quando resolveu o usuario.</summary>
  public void TrackLogin(string sessionId, Guid userId, Guid llmProviderId, string cliTool)
    => _tracked[sessionId] = new TrackedSession(
      userId, llmProviderId, cliTool,
      matchOutput: true,
      exitCodeConfirms: CliLoginSuccessDetector.ExitCodeConfirmsLogin(cliTool),
      notifyGroup: true,
      successDetail: LoginSuccessDetail);

  /// <summary>Registra uma sessao de SMOKE (teste de conexao). So o exit 0 confirma — a
  /// saida e a resposta da LLM ao prompt trivial, nao uma frase de autenticacao.</summary>
  public void TrackSmoke(string sessionId, Guid userId, Guid llmProviderId, string cliTool)
    => _tracked[sessionId] = new TrackedSession(
      userId, llmProviderId, cliTool,
      matchOutput: false,
      exitCodeConfirms: true,
      notifyGroup: false,
      successDetail: SmokeSuccessDetail);

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _outputHandler = HandleOutput;
    _exitHandler = HandleExit;
    _sessions.OnOutput += _outputHandler;
    _sessions.OnExit += _exitHandler;
    return Task.CompletedTask;
  }

  public Task StopAsync(CancellationToken cancellationToken)
  {
    if (_outputHandler != null) _sessions.OnOutput -= _outputHandler;
    if (_exitHandler != null) _sessions.OnExit -= _exitHandler;
    return Task.CompletedTask;
  }

  private void HandleOutput(string sessionId, string chunk)
  {
    if (!_tracked.TryGetValue(sessionId, out var session)) return;
    if (!session.MatchOutput || session.Marked) return;

    lock (session)
    {
      if (session.Marked) return;
      session.Append(chunk, TailCapacity);
      if (!CliLoginSuccessDetector.IsLoginSuccess(session.Tail)) return;
      Mark(sessionId, session, "callback de sucesso na saida do login");
    }
  }

  private void HandleExit(string sessionId, int exitCode)
  {
    if (!_tracked.TryRemove(sessionId, out var session)) return;

    lock (session)
    {
      if (session.Marked || exitCode != 0 || !session.ExitCodeConfirms) return;
      Mark(sessionId, session, "exit 0 da sessao");
    }
  }

  /// <summary>
  /// Persiste <c>authenticated=true</c> e, para login, publica <c>LoginSucceeded</c> no grupo
  /// da sessao. Sincrono de proposito: o handler de exit precisa concluir a escrita ANTES do
  /// bridge encaminhar o "Exit" ao cliente (ordem de assinatura dos eventos).
  /// </summary>
  private void Mark(string sessionId, TrackedSession session, string reason)
  {
    session.Marked = true;
    try
    {
      using var scope = _scopes.CreateScope();
      var sender = scope.ServiceProvider.GetRequiredService<ISender>();
      var marked = sender
        .Send(new MarkLlmProviderCliAuthenticatedCommand(session.UserId, session.LlmProviderId, session.SuccessDetail))
        .GetAwaiter().GetResult();

      if (!marked)
      {
        _logger.LogWarning(
          "Sessao {SessionId} ({Tool}) autenticou mas o usuario {UserId} nao tem vinculo com o provider {ProviderId} — snapshot nao atualizado.",
          sessionId, session.CliTool, session.UserId, session.LlmProviderId);
        return;
      }

      _logger.LogInformation(
        "CLI '{Tool}' autenticada ({Reason}); snapshot do usuario {UserId} atualizado para authenticated=true.",
        session.CliTool, reason, session.UserId);

      if (session.NotifyGroup)
        _ = _hub.Clients.Group(CliHub.GroupName(sessionId)).SendAsync("LoginSucceeded", sessionId);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex,
        "Falha ao gravar authenticated=true apos {Reason} (sessao {SessionId}, tool {Tool}, usuario {UserId}).",
        reason, sessionId, session.CliTool, session.UserId);
    }
  }

  private sealed class TrackedSession
  {
    private readonly StringBuilder _tail = new();

    public TrackedSession(
      Guid userId, Guid llmProviderId, string cliTool,
      bool matchOutput, bool exitCodeConfirms, bool notifyGroup, string successDetail)
    {
      UserId = userId;
      LlmProviderId = llmProviderId;
      CliTool = cliTool;
      MatchOutput = matchOutput;
      ExitCodeConfirms = exitCodeConfirms;
      NotifyGroup = notifyGroup;
      SuccessDetail = successDetail;
    }

    public Guid UserId { get; }
    public Guid LlmProviderId { get; }
    public string CliTool { get; }
    public bool MatchOutput { get; }
    public bool ExitCodeConfirms { get; }
    public bool NotifyGroup { get; }
    public string SuccessDetail { get; }
    public bool Marked { get; set; }

    public string Tail
    {
      get { lock (_tail) return _tail.ToString(); }
    }

    /// <summary>Acumula o chunk mantendo so a cauda (as frases de sucesso saem no fim do
    /// fluxo; sem o teto, um login demorado cresceria sem limite).</summary>
    public void Append(string chunk, int capacity)
    {
      lock (_tail)
      {
        _tail.Append(chunk);
        if (_tail.Length > capacity)
          _tail.Remove(0, _tail.Length - capacity);
      }
    }
  }
}
