using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Ouve os eventos OnOutput/OnExit do <see cref="ICliSessionManager"/> e
/// faz broadcast via SignalR para o grupo da sessao (CliHub).
/// Registrado como hosted service para subir junto com a app.
/// </summary>
public sealed class CliHubBridge : IHostedService
{
  private readonly ICliSessionManager _sessions;
  private readonly IHubContext<CliHub> _hub;
  private Action<string, string>? _outputHandler;
  private Action<string, int>? _exitHandler;

  public CliHubBridge(ICliSessionManager sessions, IHubContext<CliHub> hub)
  {
    _sessions = sessions;
    _hub = hub;
  }

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _outputHandler = (sessionId, chunk) =>
    {
      _ = _hub.Clients.Group(CliHub.GroupName(sessionId))
        .SendAsync("Output", sessionId, chunk, cancellationToken);
    };
    _exitHandler = (sessionId, code) =>
    {
      _ = _hub.Clients.Group(CliHub.GroupName(sessionId))
        .SendAsync("Exit", sessionId, code, cancellationToken);
    };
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
}
