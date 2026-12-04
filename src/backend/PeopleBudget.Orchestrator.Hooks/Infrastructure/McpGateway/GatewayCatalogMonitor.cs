using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

/// <summary>
/// Mantem o catalogo atualizado durante toda a vida da ponte, inclusive apos quedas sucessivas.
///
/// <para><b>Sem martelar o gateway.</b> Cada sessao aberta do Claude/Copilot tem a sua ponte. Com a
/// sondagem fixa de 10s e sem cache, 12 sessoes faziam ~180 <c>tools/list</c> por minuto, estouravam a
/// cota do <c>/mcp</c> e derrubavam as consultas de banco da propria sessao. Agora:</para>
/// <list type="bullet">
/// <item>a CLI le o catalogo do cache por <see cref="ClientCacheTtl"/>;</item>
/// <item>com o catalogo anunciado, a sondagem so confere mudanca a cada <c>healthyInterval</c>
/// (5 min); antes disso (API subindo), a cada <c>interval</c>, com espera dobrando a cada falha ate
/// <c>maxBackoff</c>;</item>
/// <item>queda passageira (inclusive HTTP 429) nao forca a CLI a reler: ela continua com a ultima
/// lista boa. So reanuncia quando a lista muda ou quando a CLI chegou a receber lista vazia.</item>
/// </list>
/// </summary>
public sealed class GatewayCatalogMonitor(
  Func<ListToolsRequestParams?, CancellationToken, Task<ListToolsResult>> fetch,
  Func<CancellationToken, Task> notify,
  Action<string> log,
  TimeSpan? healthyInterval = null,
  TimeSpan? maxBackoff = null,
  TimeProvider? clock = null)
{
  /// <summary>Por quanto tempo a consulta da CLI e respondida do cache.</summary>
  public static readonly TimeSpan ClientCacheTtl = TimeSpan.FromSeconds(60);

  /// <summary>Intervalo da sondagem depois que o catalogo foi anunciado.</summary>
  public static readonly TimeSpan DefaultHealthyInterval = TimeSpan.FromMinutes(5);

  /// <summary>Teto da espera entre tentativas com o gateway falhando.</summary>
  public static readonly TimeSpan DefaultMaxBackoff = TimeSpan.FromMinutes(5);

  private readonly SemaphoreSlim _gate = new(1, 1);
  private readonly TimeProvider _clock = clock ?? TimeProvider.System;
  private readonly TimeSpan _healthyInterval = healthyInterval ?? DefaultHealthyInterval;
  private readonly TimeSpan _maxBackoff = maxBackoff ?? DefaultMaxBackoff;
  private ListToolsResult? _cached;
  private DateTimeOffset _cachedAt;
  private string? _announced;
  private string? _failure;
  private bool _refreshRequired = true;
  private int _consecutiveFailures;

  /// <summary>Consulta da CLI (<paramref name="announce"/> false, servida do cache) ou sondagem
  /// periodica (vai ao gateway). So a sondagem envia notificacoes.</summary>
  public async Task<ListToolsResult> ReadAsync(bool announce, CancellationToken ct, ListToolsRequestParams? parameters = null)
  {
    await _gate.WaitAsync(ct);
    try
    {
      var firstPage = parameters?.Cursor is null;
      if (!announce && firstPage && _cached is not null && _clock.GetUtcNow() - _cachedAt < ClientCacheTtl)
        return _cached;

      ListToolsResult tools;
      try
      {
        tools = await fetch(parameters, ct);
      }
      catch (Exception exception) when (!ct.IsCancellationRequested)
      {
        RecordFailure(exception);
        if (!announce && _cached is null)
          _refreshRequired = true;
        return firstPage && _cached is not null ? _cached : new ListToolsResult { Tools = [] };
      }

      _consecutiveFailures = 0;
      if (firstPage)
      {
        _cached = tools;
        _cachedAt = _clock.GetUtcNow();
      }

      var fingerprint = JsonSerializer.Serialize(tools.Tools.OrderBy(tool => tool.Name, StringComparer.Ordinal));
      if (announce && (_refreshRequired || fingerprint != _announced))
      {
        try
        {
          await notify(ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
          RecordFailure(exception);
          _refreshRequired = true;
          return tools;
        }
        _announced = fingerprint;
        _refreshRequired = false;
        _failure = null;
        log($"[mcp-proxy] catalogo disponivel: {tools.Tools.Count} tools; atualizacao enviada ao cliente. "
          + (tools.Tools.Count == 0
            ? "Confira o projeto ativo e as tools habilitadas no Portal."
            : "Confirme uma chamada de leitura no Copilot para validar a conversa."));
      }
      else if (announce)
      {
        _failure = null;
      }
      return tools;
    }
    finally
    {
      _gate.Release();
    }
  }

  /// <summary>Executa ate o fechamento da CLI; nunca termina na primeira recuperacao.</summary>
  /// <param name="interval">Intervalo enquanto o catalogo ainda nao foi anunciado (API subindo).</param>
  public async Task RunAsync(TimeSpan interval, CancellationToken ct)
  {
    while (!ct.IsCancellationRequested)
    {
      await Task.Delay(NextDelay(interval), _clock, ct);
      await ReadAsync(announce: true, ct);
    }
  }

  /// <summary>Espera ate a proxima sondagem: saudavel e anunciado, o intervalo longo; com falhas,
  /// o intervalo curto dobrando a cada falha seguida, limitado ao teto.</summary>
  public TimeSpan NextDelay(TimeSpan interval)
  {
    if (_consecutiveFailures == 0)
      return _announced is not null && !_refreshRequired ? _healthyInterval : interval;
    var factor = Math.Pow(2, Math.Min(_consecutiveFailures - 1, 16));
    var backoff = TimeSpan.FromTicks((long)Math.Min(interval.Ticks * factor, _maxBackoff.Ticks));
    return backoff < interval ? interval : backoff;
  }

  private void RecordFailure(Exception exception)
  {
    _consecutiveFailures++;
    var message = GatewayAvailability.Describe(exception);
    if (message == _failure)
      return;
    _failure = message;
    log("[mcp-proxy] " + message + " A ponte permanece ativa e tenta novamente automaticamente.");
  }
}
