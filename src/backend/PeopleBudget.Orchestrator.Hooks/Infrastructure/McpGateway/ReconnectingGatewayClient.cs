using System.Net;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

/// <summary>
/// Cliente do gateway <c>/mcp</c> que se reconecta quando a sessao MCP se perde.
///
/// <para>A sessao do transporte HTTP do MCP vive na memoria da API. Quando a API reinicia (todo
/// <c>start-workflow-ai</c> derruba e sobe os servicos), o gateway passa a responder 404 ao id de
/// sessao antigo, e a ponte, que criava o cliente uma vez so, seguia mandando esse id ate o
/// harness fechar: toda tool do gateway falhava com "An error occurred invoking", sem detalhe.
/// Medido em 13/10/2026: POST /mcp com 404 logo depois de cada reinicio.</para>
///
/// <para>So reconecta e repete quando o erro e de sessao perdida (404 do gateway, transporte
/// fechado). Nesse caso a requisicao nao chegou a executar a tool, entao repetir uma vez nao
/// duplica efeito. Qualquer outro erro sobe como veio.</para>
/// </summary>
/// <typeparam name="TClient">Cliente MCP; generico para o teste usar um falso.</typeparam>
public sealed class ReconnectingGatewayClient<TClient> : IAsyncDisposable
  where TClient : class, IAsyncDisposable
{
  private readonly Func<CancellationToken, Task<TClient>> _connect;
  private readonly SemaphoreSlim _gate = new(1, 1);
  private TClient? _current;

  /// <param name="connect">Abre uma sessao nova com o gateway.</param>
  /// <param name="initial">Cliente ja conectado na partida da ponte (opcional).</param>
  public ReconnectingGatewayClient(Func<CancellationToken, Task<TClient>> connect, TClient? initial = null)
  {
    _connect = connect;
    _current = initial;
  }

  /// <summary>Envia pela sessao atual; se ela se perdeu, abre outra e repete uma vez.</summary>
  public async Task<TResult> SendAsync<TResult>(Func<TClient, CancellationToken, Task<TResult>> send, CancellationToken ct)
  {
    var client = await CurrentAsync(ct);
    try
    {
      return await send(client, ct);
    }
    catch (Exception exception) when (IsSessionLost(exception) && !ct.IsCancellationRequested)
    {
      await Console.Error.WriteLineAsync("[mcp-proxy] sessao com o gateway perdida (a API reiniciou?); reconectando.");
      var fresh = await ReconnectAsync(client, ct);
      return await send(fresh, ct);
    }
    catch (Exception exception) when (GatewayAvailability.IsUnavailable(exception) && !ct.IsCancellationRequested)
    {
      await DropAsync(client);
      throw;
    }
  }

  /// <summary>
  /// API fora do ar no meio da sessao (reinicio do <c>start-workflow-ai</c>): o cliente fica com o
  /// transporte quebrado e, sem descarte, toda chamada seguinte falhava sem chegar a API, mesmo com ela
  /// de volta. Descarta sem repetir (a chamada pode ter chegado a executar); a proxima reconecta.
  /// </summary>
  private async Task DropAsync(TClient broken)
  {
    await _gate.WaitAsync();
    try
    {
      if (!ReferenceEquals(_current, broken)) return;
      _current = null;
    }
    finally
    {
      _gate.Release();
    }
    await DisposeQuietlyAsync(broken);
  }

  /// <summary>
  /// Erro de sessao perdida: 404 do gateway (id de sessao que a API nao conhece mais) ou
  /// transporte ja fechado. Percorre as excecoes internas, porque o SDK embrulha o erro HTTP.
  /// </summary>
  public static bool IsSessionLost(Exception exception)
  {
    for (var current = exception; current is not null; current = current.InnerException)
    {
      if (current is HttpRequestException { StatusCode: HttpStatusCode.NotFound })
        return true;
      if (current is ObjectDisposedException)
        return true;
      if (current.Message.Contains("Session not found", StringComparison.OrdinalIgnoreCase)
          || current.Message.Contains("(Not Found)", StringComparison.OrdinalIgnoreCase)
          || current.Message.Contains("transport is not connected", StringComparison.OrdinalIgnoreCase)
          || current.Message.Contains("Transport is closed", StringComparison.OrdinalIgnoreCase))
        return true;
    }

    return false;
  }

  private async Task<TClient> CurrentAsync(CancellationToken ct)
  {
    if (_current is { } ready)
      return ready;

    await _gate.WaitAsync(ct);
    try
    {
      return _current ??= await _connect(ct);
    }
    finally
    {
      _gate.Release();
    }
  }

  private async Task<TClient> ReconnectAsync(TClient lost, CancellationToken ct)
  {
    await _gate.WaitAsync(ct);
    try
    {
      if (_current is { } other && !ReferenceEquals(other, lost))
        return other;

      _current = null;
      await DisposeQuietlyAsync(lost);
      _current = await _connect(ct);
      return _current;
    }
    finally
    {
      _gate.Release();
    }
  }

  private static async Task DisposeQuietlyAsync(TClient client)
  {
    try
    {
      await client.DisposeAsync();
    }
    catch (Exception)
    {
      await Console.Error.WriteLineAsync("[mcp-proxy] a sessao perdida nao fechou limpa; seguindo com a nova.");
    }
  }

  public async ValueTask DisposeAsync()
  {
    if (_current is { } client)
      await DisposeQuietlyAsync(client);
    _gate.Dispose();
  }
}
