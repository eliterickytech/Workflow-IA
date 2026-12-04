using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

[Collection("mongo")]
public class DatadogRumExecutionTests : IDisposable
{
  private readonly MongoDbScriptStore _store;
  private readonly IProductDatabaseEnvironments _environments = Substitute.For<IProductDatabaseEnvironments>();
  private readonly IDbScriptDatabaseOpener _opener = Substitute.For<IDbScriptDatabaseOpener>();
  private readonly IDatadogRumClient _client = Substitute.For<IDatadogRumClient>();
  private readonly DbScriptActor _actor = new(Guid.NewGuid(), true);
  private readonly Guid _project = Guid.NewGuid();
  private readonly string _directory = Directory.CreateTempSubdirectory("rum-extraction-").FullName;
  private readonly DbScriptService _service;
  private readonly DbScriptExecutor _executor;

  public DatadogRumExecutionTests(MongoFixture fixture)
  {
    fixture.Reset<BsonDocument>(MongoDbScriptStore.ScriptsCollection);
    fixture.Reset<BsonDocument>(MongoDbScriptStore.VersionsCollection);
    fixture.Reset<BsonDocument>(MongoDbScriptStore.RunsCollection);
    _store = new MongoDbScriptStore(fixture.Database);
    var notifier = Substitute.For<IDbScriptRunNotifier>();
    _service = new(_store, new DbScriptRunQueue(), notifier, _environments, Substitute.For<IProjectRepository>(), _client);
    _executor = new(_store, notifier, _opener, NullLogger<DbScriptExecutor>.Instance, _client);
  }

  public static DbScriptInput Input() => new("datadog.relatorio-acessos-trho", "Acessos TRHO", "DRHOPERACAO-1183", "Datadog", true,
    ["read", "extraction"], ["prod"],
    [new("From", "date", true, null, null), new("To", "date", true, null, null)],
    [new("views", DbScriptStepKinds.DatadogRumViews, "rum",
      """{"query":"@type:view service:rh-people-budget-ui env:prod","tenantId":"tenant-ficticio","tenantName":"TOTVS","from":{"$param":"From"},"to":{"$param":"To"}}""",
      null, null, DatadogRumDefinition.Columns)]);

  private async Task<DbScriptRun> StartAsync(string from = "2026-11-01T00:00:00-03:00", string to = "2026-11-02T00:00:00-03:00")
  {
    await _service.CreateAsync(_project, Input(), _actor, default);
    return await _service.StartRunAsync(new(_project, Input().Key, "prod", "",
      new Dictionary<string, JsonElement>
      {
        ["From"] = JsonSerializer.SerializeToElement(from),
        ["To"] = JsonSerializer.SerializeToElement(to)
      }, "extract", null, "DRHOPERACAO-1183", _directory, "portal"), _actor, default);
  }

  private static object Event(string id, bool anonymous = false) => new
  {
    id, attributes = new { timestamp = "2026-11-01T12:00:00Z", attributes = new
    {
      view = new { id, name = "Tela; ficticia", url_path = "/portal", time_spent = 2_400_000_000L },
      usr = new { name = anonymous ? null : "Pessoa de teste", email = anonymous ? null : "test@example.com", tenantId = "tenant-ficticio" },
      session = new { id = "sessao-ficticia" }
    } }
  };

  private void Count(long total) => _client.CallAsync(_actor.UserId, _project, DatadogRumClient.CountTool,
    Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>()).Returns(JsonSerializer.SerializeToElement(new { export_total = total }));

  [Fact]
  public async Task FixesFutureEndAtRequestTimeAndPersistsTheActualWindowWithoutChangingUserParameters()
  {
    Count(1);
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { events = new[] { Event("a") }, has_more = false }));
    var requestedEnd = DateTime.UtcNow.AddDays(1).ToString("O");
    var run = await StartAsync(to: requestedEnd);
    Assert.NotNull(run.ReadWindow);
    Assert.Equal(run.CreatedAt, run.ReadWindow.To);
    Assert.Equal(requestedEnd, JsonSerializer.Deserialize<string>(run.Parameters["To"]));
    var queued = await _store.GetRunAsync(run.Id, default);
    Assert.Equal(queued!.CreatedAt, queued.ReadWindow!.To);
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("succeeded", finished!.Status);
    Assert.Equal(queued.ReadWindow, finished.ReadWindow);
    foreach (var tool in new[] { DatadogRumClient.CountTool, DatadogRumClient.SearchTool })
      await _client.Received().CallAsync(_actor.UserId, _project, tool,
        Arg.Is<Dictionary<string, object>>(a => DateTimeOffset.Parse((string)a["to"]).UtcDateTime == queued.ReadWindow.To), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task PreservesPastEndAndReconcilesNewlyIndexedEventsUsingTheFinalCount()
  {
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.CountTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { export_total = 2 }), JsonSerializer.SerializeToElement(new { export_total = 3 }));
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { events = new[] { Event("a"), Event("b"), Event("c") }, has_more = false }));
    var run = await StartAsync();
    Assert.Equal(new DateTime(2026,11,2,3,0,0,DateTimeKind.Utc), run.ReadWindow!.To);
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("succeeded", finished!.Status);
    Assert.Equal(3, Assert.Single(finished.Files).Rows);
    Assert.Equal(3, finished.Progress.Processed);
    Assert.Equal(3, finished.Progress.Total);
    await _client.Received(2).CallAsync(_actor.UserId, _project, DatadogRumClient.CountTool,
      Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task FailureFlushesAllProcessedRowsEvenAfterTheProgressReachedNinetyNinePercent()
  {
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.CountTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { export_total = 100 }), JsonSerializer.SerializeToElement(new { export_total = 200 }));
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { events = Enumerable.Range(0, 101).Select(i => Event("event-" + i)).ToArray(), has_more = false }));
    var run = await StartAsync();
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("failed", finished!.Status);
    Assert.Equal(101, finished.Progress.Processed);
    Assert.Equal(200, finished.Progress.Total);
    Assert.Equal(50, finished.Progress.Percent);
    Assert.Contains("contagem inicial 100, contagem final 200", finished.Error);
    Assert.Empty(finished.Files);
    Assert.Empty(Directory.GetFiles(_directory));
  }

  [Fact]
  public async Task RefusesAWindowThatHasNotStartedYet()
  {
    var future = DateTime.UtcNow.AddDays(1);
    var error = await Assert.ThrowsAsync<DomainException>(() => StartAsync(future.ToString("O"), future.AddDays(1).ToString("O")));
    Assert.Contains("ainda nao comecou", error.Message);
    Assert.Empty(await _store.ListRunsAsync(_project, null, 20, default));
  }

  [Fact]
  public async Task LegacyQueuedRunAlsoGetsAFixedWindowBeforeCallingMcp()
  {
    Count(1);
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { events = new[] { Event("a") }, has_more = false }));
    var run = await StartAsync();
    var cutoff = new DateTime(2026,11,1,14,0,0,DateTimeKind.Utc);
    await _store.ReplaceRunAsync(run with { CreatedAt = cutoff, ReadWindow = null }, default);
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("succeeded", finished!.Status);
    Assert.Equal(cutoff, finished.ReadWindow!.To);
    await _client.Received().CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool,
      Arg.Is<Dictionary<string, object>>(a => DateTimeOffset.Parse((string)a["to"]).UtcDateTime == cutoff), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExportsThroughRealTextEnvelopesContainingUnescapedUrlSeparators()
  {
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.CountTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(_ => DatadogRumResponse.Parse("""
        <METADATA><total_buckets>1</total_buckets>
        <rum_explorer_url>https://app.datadoghq.com/rum/sessions?agg_m=count&query=view</rum_explorer_url></METADATA>
        <TSV_DATA>
        export_total
        1
        </TSV_DATA>
        """, DatadogRumClient.CountTool));
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(_ => DatadogRumResponse.Parse(
        "<METADATA><count>1</count><has_more>false</has_more><rum_explorer_url>https://app.datadoghq.com/rum?query=view&sort=timestamp</rum_explorer_url></METADATA>"
        + "<JSON_DATA>" + JsonSerializer.Serialize(new[] { Event("a") }) + "</JSON_DATA>", DatadogRumClient.SearchTool));
    var run = await StartAsync();
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("succeeded", finished!.Status);
    Assert.Null(finished.Error);
    Assert.Equal(1, Assert.Single(finished.Files).Rows);
  }

  [Fact]
  public async Task CompletesTextEnvelopePaginationWhenContinuationOmitsTheTotalCount()
  {
    Count(2);
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(call =>
      {
        var continuation = call.Arg<Dictionary<string, object>>().ContainsKey("cursor");
        var metadata = continuation
          ? "<displayed_items>1</displayed_items><has_more>false</has_more>"
          : "<count>2</count><displayed_items>1</displayed_items><is_truncated>true</is_truncated><has_more>true</has_more><next_cursor>next</next_cursor>";
        return DatadogRumResponse.Parse("<METADATA>" + metadata + "</METADATA><JSON_DATA>"
          + JsonSerializer.Serialize(new[] { Event(continuation ? "b" : "a") }) + "</JSON_DATA>", DatadogRumClient.SearchTool);
      });
    var run = await StartAsync();
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("succeeded", finished!.Status);
    Assert.Equal(2, Assert.Single(finished.Files).Rows);
    await _client.Received(1).CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool,
      Arg.Is<Dictionary<string, object>>(a => a.ContainsKey("cursor") && (string)a["cursor"] == "next"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExtractsEveryCursorDeduplicatesAndIncludesAnonymousViewsWithoutOpeningMongoTenant()
  {
    Count(2);
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(call => JsonSerializer.SerializeToElement(call.Arg<Dictionary<string, object>>().ContainsKey("cursor")
        ? new { events = new[] { Event("a", true), Event("b") }, next_cursor = (string?)null, has_more = false }
        : new { events = new[] { Event("a", true) }, next_cursor = "opaque-cursor", has_more = true }));
    var run = await StartAsync();
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("succeeded", finished!.Status);
    Assert.Equal(2, finished.Progress.Processed);
    var file = Assert.Single(finished.Files);
    Assert.Equal(2, file.Rows);
    var lines = await File.ReadAllLinesAsync(file.Path);
    Assert.Equal(string.Join(';', DatadogRumDefinition.Columns), lines[0]);
    Assert.Contains("01/11/2026 09:00:00", lines[1]);
    Assert.Contains(";;;tenant-ficticio;", lines[1]);
    Assert.Contains("\"Tela; ficticia\"", lines[1]);
    Assert.Contains("test@example.com", lines[2]);
    await _environments.DidNotReceiveWithAnyArgs().OpenAsync(default, default!, default);
    await _opener.DidNotReceiveWithAnyArgs().OpenAsync(default, default!, default!, default);
    await _client.Received(2).CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool,
      Arg.Is<Dictionary<string, object>>(a => (bool)a["detailed_output"]), Arg.Any<CancellationToken>());
    Assert.Equal("TOTVS", finished.Tenant);
    foreach (var tool in new[] { DatadogRumClient.CountTool, DatadogRumClient.SearchTool })
      await _client.Received().CallAsync(_actor.UserId, _project, tool,
        Arg.Is<Dictionary<string, object>>(a => ((string)a["query"]).EndsWith(" @usr.tenantId:\"tenant-ficticio\"", StringComparison.Ordinal)), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task MissingRowsOrRepeatedCursorNeverPublishAnIncompleteCsv(bool repeatedCursor)
  {
    Count(2);
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { events = new[] { Event("a") }, next_cursor = repeatedCursor ? "same" : null, has_more = repeatedCursor }));
    var run = await StartAsync();
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("failed", finished!.Status);
    Assert.Empty(finished.Files);
    Assert.Empty(Directory.GetFiles(_directory));
  }

  [Fact]
  public async Task DoesNotPublishEventsWithoutTheConfiguredTenant()
  {
    Count(1);
    _client.CallAsync(_actor.UserId, _project, DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(JsonSerializer.SerializeToElement(new { events = new[] { new { id = "foreign", attributes = new { timestamp = "2026-11-01T12:00:00Z", attributes = new { usr = new { tenantId = "outro-cliente" } } } } }, has_more = false }));
    var run = await StartAsync();
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("failed", finished!.Status);
    Assert.Contains("fora do tenant TOTVS", finished.Error);
    Assert.Empty(finished.Files);
    Assert.Empty(Directory.GetFiles(_directory));
  }

  [Theory]
  [InlineData("")]
  [InlineData("outro\" OR *")]
  public void RejectsMissingOrUnsafeTenantInDefinition(string tenantId)
  {
    var input = Input();
    var step = input.Steps[0] with { Pipeline = input.Steps[0].Pipeline!.Replace("tenant-ficticio", tenantId.Replace("\"", "\\\"")) };
    Assert.Contains(DbScriptValidator.Validate(input with { Steps = [step] }), error => error.Contains("tenantId"));
  }

  [Fact]
  public async Task EmptyPeriodCreatesHeaderWithoutFetchingEvents()
  {
    Count(0);
    var run = await StartAsync();
    await _executor.ExecuteAsync(run.Id, default);
    var finished = await _store.GetRunAsync(run.Id, default);
    Assert.Equal("succeeded", finished!.Status);
    Assert.Equal(0, Assert.Single(finished.Files).Rows);
    await _client.DidNotReceive().CallAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), DatadogRumClient.SearchTool,
      Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public void RejectsMongoWritesMixedWithDatadogAndDevEnvironment()
  {
    Assert.Empty(DbScriptValidator.Validate(Input()));
    Assert.NotEmpty(DbScriptValidator.Validate(Input() with { Environments = ["dev"] }));
    Assert.NotEmpty(DbScriptValidator.Validate(Input() with { Steps = [.. Input().Steps, new("remove", "deleteMany", "X", null, "{\"Active\":false}", null, null)] }));
  }

  public void Dispose() => Directory.Delete(_directory, recursive: true);
}
