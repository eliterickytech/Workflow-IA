using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.Cli;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Grava a trilha do stdout das sessoes de CLI (RIC-118). Antes disso o output so
/// existia enquanto o SignalR estava conectado e sumia junto com a sessao.
///
/// Acumula em memoria e descarrega periodicamente, porque persistir a cada chunk
/// significaria uma escrita por linha impressa pela CLI. O flush tambem acontece na
/// saida do processo, entao o fim — que e onde mora o erro — nunca se perde.
///
/// Vive na Infrastructure (RIC-208) porque os DOIS processos precisam gravar: a API
/// (sessoes do Modelo B, abertas pela tela) e o WORKER (sessoes do Modelo A, onde a
/// CLI roda). Antes so a API registrava este servico, entao execucao conduzida pelo
/// worker nao deixava trilha alguma — nem ao vivo, nem gravada.
/// </summary>
public sealed class CliSessionLogRecorder : BackgroundService
{
  private readonly ICliSessionManager _sessions;
  private readonly IServiceScopeFactory _scopes;
  private readonly ILogger<CliSessionLogRecorder> _logger;
  private readonly CliSessionLogOptions _options;

  private readonly ConcurrentDictionary<string, CliSessionLog> _buffers = new();
  private readonly ConcurrentDictionary<string, byte> _dirty = new();

  private Action<string, string>? _outputHandler;
  private Action<string, int>? _exitHandler;

  public CliSessionLogRecorder(
    ICliSessionManager sessions,
    IServiceScopeFactory scopes,
    IOptions<CliSessionLogOptions> options,
    ILogger<CliSessionLogRecorder> logger)
  {
    _sessions = sessions;
    _scopes = scopes;
    _options = options.Value;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_options.Enabled) return;

    _outputHandler = (sessionId, chunk) => Capture(sessionId, chunk);
    _exitHandler = (sessionId, exitCode) => Complete(sessionId, exitCode);
    _sessions.OnOutput += _outputHandler;
    _sessions.OnExit += _exitHandler;

    try
    {
      using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.FlushIntervalSeconds));
      while (await timer.WaitForNextTickAsync(stoppingToken))
        await FlushAsync(stoppingToken);
    }
    catch (OperationCanceledException)
    {
      _logger.LogDebug("Gravador de trilha encerrado junto com a aplicacao.");
    }
    finally
    {
      if (_outputHandler != null) _sessions.OnOutput -= _outputHandler;
      if (_exitHandler != null) _sessions.OnExit -= _exitHandler;
      await FlushAsync(CancellationToken.None);
    }
  }

  private void Capture(string sessionId, string chunk)
  {
    var log = _buffers.GetOrAdd(sessionId, CreateFor);
    if (log == null) return;

    lock (log)
    {
      log.Append(chunk, _options.MaxCharsPerSession);
    }

    _dirty[sessionId] = 1;
  }

  private void Complete(string sessionId, int exitCode)
  {
    if (!_buffers.TryGetValue(sessionId, out var log) || log == null) return;

    lock (log)
    {
      log.Finish(exitCode, DateTime.UtcNow);
    }

    _dirty[sessionId] = 1;
  }

  /// <summary>
  /// Sessao de LOGIN nao vira trilha: o ActivityId dela e uma tag sintetica
  /// (<c>login:claude</c>), nao um Guid, e o device-flow nao tem historico util.
  /// Retorna null nesse caso, e o chunk e descartado.
  /// </summary>
  private CliSessionLog CreateFor(string sessionId)
  {
    var info = _sessions.GetSessionInfo(sessionId);
    if (info == null || !Guid.TryParse(info.ActivityId, out var activityId))
      return null!;

    return CliSessionLog.Start(sessionId, activityId, info.CliTool, info.StartedAt);
  }

  private async Task FlushAsync(CancellationToken ct)
  {
    if (_dirty.IsEmpty) return;

    var pending = _dirty.Keys.ToArray();

    using var scope = _scopes.CreateScope();
    var repository = scope.ServiceProvider.GetRequiredService<ICliSessionLogRepository>();

    foreach (var sessionId in pending)
    {
      _dirty.TryRemove(sessionId, out _);
      if (!_buffers.TryGetValue(sessionId, out var log) || log == null) continue;

      try
      {
        await repository.UpsertAsync(log, ct);
        DiscardIfFinished(sessionId, log);
      }
      catch (Exception ex)
      {
        _logger.LogWarning(ex,
          "Falha ao gravar a trilha da sessao {SessionId}; sera tentada de novo no proximo flush.",
          sessionId);
        _dirty[sessionId] = 1;
      }
    }
  }

  /// <summary>Sessao encerrada e ja persistida nao precisa seguir ocupando memoria.</summary>
  private void DiscardIfFinished(string sessionId, CliSessionLog log)
  {
    if (log.EndedAt.HasValue) _buffers.TryRemove(sessionId, out _);
  }
}
