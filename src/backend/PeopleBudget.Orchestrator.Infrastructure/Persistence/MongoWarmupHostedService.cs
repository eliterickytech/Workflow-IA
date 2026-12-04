using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence;

/// <summary>
/// Aquece o pool de conexao do MongoDB no startup: dispara um `ping` assim que a
/// API sobe para que a resolucao SRV/DNS + TLS + server discovery (SDAM) do Atlas
/// aconteca antes da primeira requisicao do usuario. Evita o cold start em que as
/// primeiras chamadas do dashboard caem com OperationCanceledException enquanto a
/// conexao ainda esta sendo estabelecida.
///
/// Nao bloqueia o boot: o ping roda em background e qualquer falha e apenas logada
/// (o pool sera estabelecido sob demanda na primeira chamada real, como antes).
/// </summary>
public class MongoWarmupHostedService : IHostedService
{
  private readonly IMongoClient _client;
  private readonly MongoSettings _settings;
  private readonly ILogger<MongoWarmupHostedService> _logger;

  public MongoWarmupHostedService(
    IMongoClient client,
    IOptions<MongoSettings> settings,
    ILogger<MongoWarmupHostedService> logger)
  {
    _client = client;
    _settings = settings.Value;
    _logger = logger;
  }

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _ = Task.Run(() => WarmUpAsync(), CancellationToken.None);
    return Task.CompletedTask;
  }

  private async Task WarmUpAsync()
  {
    try
    {
      using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
      var db = _client.GetDatabase(_settings.DatabaseName);
      var sw = System.Diagnostics.Stopwatch.StartNew();
      await db.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: cts.Token);
      sw.Stop();
      _logger.LogInformation("MongoDB warm-up concluido em {ElapsedMs}ms (pool pronto).", sw.ElapsedMilliseconds);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "MongoDB warm-up falhou; a conexao sera estabelecida sob demanda.");
    }
  }

  public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
