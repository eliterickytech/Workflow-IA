using System.Net;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.McpGateway;

public class GatewayCatalogMonitorTests
{
  private static ListToolsResult Tools(string description = "Consultar issue") => new()
  {
    Tools = [new Tool
    {
      Name = "jira__jira_get_issue", Description = description,
      InputSchema = JsonSerializer.SerializeToElement(new { type = "object" }),
    }],
  };

  [Fact]
  public async Task QuedaPassageira_ClienteSegueComUltimaListaESemNovoAviso()
  {
    var online = true;
    var notifications = 0;
    var clock = new ManualClock();
    var monitor = new GatewayCatalogMonitor(
      (_, _) => online ? Task.FromResult(Tools()) : throw new HttpRequestException("offline"),
      _ => { notifications++; return Task.CompletedTask; }, _ => { }, clock: clock);

    await monitor.ReadAsync(true, CancellationToken.None);
    for (var outage = 0; outage < 3; outage++)
    {
      online = false;
      clock.Advance(GatewayCatalogMonitor.ClientCacheTtl + TimeSpan.FromSeconds(1));
      Assert.Single((await monitor.ReadAsync(false, CancellationToken.None)).Tools);
      await monitor.ReadAsync(true, CancellationToken.None);
      online = true;
      await monitor.ReadAsync(true, CancellationToken.None);
    }

    Assert.Equal(1, notifications);
  }

  [Fact]
  public async Task ClienteRecebeuListaVazia_ReanunciaQuandoOGatewayVolta()
  {
    var online = false;
    var notifications = 0;
    var monitor = new GatewayCatalogMonitor(
      (_, _) => online ? Task.FromResult(Tools()) : throw new HttpRequestException("offline"),
      _ => { notifications++; return Task.CompletedTask; }, _ => { });

    Assert.Empty((await monitor.ReadAsync(false, CancellationToken.None)).Tools);
    online = true;
    await monitor.ReadAsync(true, CancellationToken.None);

    Assert.Equal(1, notifications);
  }

  /// <summary>Doze sessoes abertas faziam ~180 tools/list por minuto: a CLI agora le do cache.</summary>
  [Fact]
  public async Task ConsultasDaCli_DentroDoTtl_NaoVaoAoGateway()
  {
    var calls = 0;
    var clock = new ManualClock();
    var monitor = new GatewayCatalogMonitor((_, _) => { calls++; return Task.FromResult(Tools()); },
      _ => Task.CompletedTask, _ => { }, clock: clock);

    for (var i = 0; i < 20; i++)
      await monitor.ReadAsync(false, CancellationToken.None);
    Assert.Equal(1, calls);

    clock.Advance(GatewayCatalogMonitor.ClientCacheTtl);
    await monitor.ReadAsync(false, CancellationToken.None);
    Assert.Equal(2, calls);
  }

  [Fact]
  public async Task Sondagem_CatalogoAnunciado_UsaIntervaloLongo_FalhaDobraAteOTeto()
  {
    var online = true;
    var monitor = new GatewayCatalogMonitor(
      (_, _) => online ? Task.FromResult(Tools()) : throw new HttpRequestException("limite", null, HttpStatusCode.TooManyRequests),
      _ => Task.CompletedTask, _ => { },
      healthyInterval: TimeSpan.FromMinutes(5), maxBackoff: TimeSpan.FromMinutes(2));
    var curto = TimeSpan.FromSeconds(10);

    Assert.Equal(curto, monitor.NextDelay(curto));
    await monitor.ReadAsync(true, CancellationToken.None);
    Assert.Equal(TimeSpan.FromMinutes(5), monitor.NextDelay(curto));

    online = false;
    var esperas = new List<TimeSpan>();
    for (var i = 0; i < 6; i++)
    {
      await monitor.ReadAsync(true, CancellationToken.None);
      esperas.Add(monitor.NextDelay(curto));
    }
    Assert.Equal(new[] { 10, 20, 40, 80, 120, 120 }, esperas.Select(e => (int)e.TotalSeconds));

    online = true;
    await monitor.ReadAsync(true, CancellationToken.None);
    Assert.Equal(TimeSpan.FromMinutes(5), monitor.NextDelay(curto));
  }

  [Theory]
  [InlineData(HttpStatusCode.Unauthorized, "401")]
  [InlineData(HttpStatusCode.Forbidden, "403")]
  [InlineData(HttpStatusCode.ServiceUnavailable, "503")]
  [InlineData(HttpStatusCode.TooManyRequests, "429")]
  public async Task AcessoRecusado_PermaneceAtivoERetomaAposCorrecao(HttpStatusCode status, string code)
  {
    var denied = true;
    var notifications = 0;
    var messages = new List<string>();
    var monitor = new GatewayCatalogMonitor(
      (_, _) => denied ? throw new HttpRequestException("segredo-nao-exibir", null, status) : Task.FromResult(Tools()),
      _ => { notifications++; return Task.CompletedTask; }, messages.Add);

    Assert.Empty((await monitor.ReadAsync(true, CancellationToken.None)).Tools);
    await monitor.ReadAsync(true, CancellationToken.None);
    Assert.Single(messages);
    Assert.Contains(code, messages[0]);
    Assert.DoesNotContain("segredo-nao-exibir", messages[0]);
    denied = false;
    Assert.Single((await monitor.ReadAsync(true, CancellationToken.None)).Tools);
    Assert.Equal(1, notifications);
    Assert.True(GatewayAvailability.IsRecoverable(new HttpRequestException("x", null, status)));
  }

  [Fact]
  public async Task CatalogoEstavel_NaoRepeteAviso_MasMudancaDeSchemaOuDescricaoNotifica()
  {
    var result = Tools();
    var notifications = 0;
    var monitor = new GatewayCatalogMonitor((_, _) => Task.FromResult(result),
      _ => { notifications++; return Task.CompletedTask; }, _ => { });

    await monitor.ReadAsync(true, CancellationToken.None);
    await monitor.ReadAsync(true, CancellationToken.None);
    Assert.Equal(1, notifications);
    result = Tools("Nova descricao");
    await monitor.ReadAsync(true, CancellationToken.None);
    result.Tools[0].InputSchema = JsonSerializer.SerializeToElement(new { type = "object", required = new[] { "issueKey" } });
    await monitor.ReadAsync(true, CancellationToken.None);
    Assert.Equal(3, notifications);
  }

  [Fact]
  public async Task FalhaNaNotificacao_TentaNovamenteSemPerderRecuperacao()
  {
    var attempts = 0;
    var monitor = new GatewayCatalogMonitor((_, _) => Task.FromResult(Tools()),
      _ => ++attempts == 1 ? throw new IOException("transporte") : Task.CompletedTask, _ => { });

    await monitor.ReadAsync(true, CancellationToken.None);
    await monitor.ReadAsync(true, CancellationToken.None);
    await monitor.ReadAsync(true, CancellationToken.None);

    Assert.Equal(2, attempts);
  }

  [Fact]
  public async Task CatalogoVazio_IndicaConfiguracaoDoProjeto()
  {
    var messages = new List<string>();
    var monitor = new GatewayCatalogMonitor((_, _) => Task.FromResult(new ListToolsResult { Tools = [] }),
      _ => Task.CompletedTask, messages.Add);

    await monitor.ReadAsync(true, CancellationToken.None);

    Assert.Contains("0 tools", Assert.Single(messages));
    Assert.Contains("projeto ativo", messages[0]);
  }

  [Fact]
  public async Task ConsultaDaCli_PreservaCursorENaoNotificaDuranteAResposta()
  {
    ListToolsRequestParams? received = null;
    var notifications = 0;
    var monitor = new GatewayCatalogMonitor((parameters, _) => { received = parameters; return Task.FromResult(Tools()); },
      _ => { notifications++; return Task.CompletedTask; }, _ => { });
    var request = new ListToolsRequestParams { Cursor = "pagina-2" };

    await monitor.ReadAsync(false, CancellationToken.None, request);

    Assert.Same(request, received);
    Assert.Equal(0, notifications);
  }

  [Fact]
  public async Task Encerramento_CancelaSondagemSemEsconderCancelamento()
  {
    using var stop = new CancellationTokenSource();
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var monitor = new GatewayCatalogMonitor(async (_, ct) =>
    {
      started.TrySetResult();
      await Task.Delay(Timeout.InfiniteTimeSpan, ct);
      return Tools();
    }, _ => Task.CompletedTask, _ => { });

    var running = monitor.RunAsync(TimeSpan.Zero, stop.Token);
    await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    stop.Cancel();

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
  }

  [Fact]
  public async Task MonitorContinuaAposRecuperar_APIIniciaForaDoAr()
  {
    using var stop = new CancellationTokenSource();
    var calls = 0;
    var notifications = 0;
    var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var monitor = new GatewayCatalogMonitor((_, _) => ++calls <= 2
        ? throw new HttpRequestException("offline") : Task.FromResult(Tools()),
      _ => { notifications++; recovered.TrySetResult(); return Task.CompletedTask; }, _ => { },
      healthyInterval: TimeSpan.FromMilliseconds(1), maxBackoff: TimeSpan.FromMilliseconds(4));

    var running = monitor.RunAsync(TimeSpan.FromMilliseconds(1), stop.Token);
    try { await recovered.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
    finally { stop.Cancel(); }
    try { await running.WaitAsync(TimeSpan.FromSeconds(5)); }
    catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    Assert.True(calls >= 3);
    Assert.Equal(1, notifications);
  }

  /// <summary>Relogio controlado pelo teste: so avanca quando mandado.</summary>
  private sealed class ManualClock : TimeProvider
  {
    private DateTimeOffset _now = new(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
  }
}
