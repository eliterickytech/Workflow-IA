using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

/// <summary>
/// Ponta a ponta num mongod real: pedido pelo servico, execucao pelo executor, CSV em disco.
/// Cobre a extracao com progresso e a escrita em dois tempos (dry-run sem tocar no dado, apply
/// so com o dry-run dos mesmos dados).
/// </summary>
[Collection("mongo")]
public sealed class DbScriptExecutionTests : IDisposable
{
  private static readonly Guid ProjectId = Guid.NewGuid();
  private static readonly Guid Cycle = Guid.Parse("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898");
  private static readonly Guid Simulation = Guid.Parse("5DA286AB-C278-4CB1-A37A-03380D375D47");
  private const string TenantDatabase = "tenant_db_scripts_tests";

  private readonly MongoFixture _mongo;
  private readonly MongoDbScriptStore _store;
  private readonly DbScriptService _service;
  private readonly DbScriptExecutor _executor;
  private readonly IMongoDatabase _tenant;
  private readonly string _output;
  private readonly DbScriptActor _developer = new(Guid.NewGuid(), true);

  public DbScriptExecutionTests(MongoFixture mongo)
  {
    _mongo = mongo;
    foreach (var name in new[] { MongoDbScriptStore.ScriptsCollection, MongoDbScriptStore.VersionsCollection, MongoDbScriptStore.RunsCollection })
      mongo.Reset<BsonDocument>(name);
    _store = new MongoDbScriptStore(mongo.Database);

    _tenant = mongo.Database.Client.GetDatabase(TenantDatabase);
    _tenant.DropCollection("SimulationManagement");
    _tenant.DropCollection("SimulationManagementTurnoverCurve");

    var environments = Substitute.For<IProductDatabaseEnvironments>();
    environments.OpenAsync(ProjectId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call => new ProductDatabaseSession(
      call.ArgAt<string>(1), null!, [new ProductDatabaseTenant("Cliente Teste", "TESTE", TenantDatabase, true)]));
    var opener = Substitute.For<IDbScriptDatabaseOpener>();
    opener.OpenAsync(ProjectId, Arg.Any<string>(), TenantDatabase, Arg.Any<CancellationToken>()).Returns(_tenant);

    var queue = new DbScriptRunQueue();
    _service = new DbScriptService(_store, queue, new NullDbScriptRunNotifier(), environments, Substitute.For<IProjectRepository>());
    _executor = new DbScriptExecutor(_store, new NullDbScriptRunNotifier(), opener, NullLogger<DbScriptExecutor>.Instance);

    _output = Path.Combine(Path.GetTempPath(), $"db-scripts-{Guid.NewGuid():N}");
    Directory.CreateDirectory(_output);
  }

  public void Dispose()
  {
    if (Directory.Exists(_output)) Directory.Delete(_output, recursive: true);
  }

  private static BsonBinaryData Csuuid(Guid id) => new(id, GuidRepresentation.CSharpLegacy);

  private static DbScriptInput ReadScript() => new(
    "simulation-management.lista", "Lista", null, "SimulationManagement", true,
    [DbScriptCapabilities.Read, DbScriptCapabilities.Extraction], [DbScriptEnvironments.Dev, DbScriptEnvironments.Prod],
    [
      new DbScriptParameter("BudgetCycleId", DbScriptParameterTypes.Guid, true, null, null),
      new DbScriptParameter("Status", DbScriptParameterTypes.IntList, false, null, null),
    ],
    [new DbScriptStep("simulacoes", DbScriptStepKinds.Aggregate, "SimulationManagement",
      """[{"$match":{"Active":true,"BudgetCycleId":{"$param":"BudgetCycleId"},"Status":{"$optional":"Status","value":{"$in":{"$param":"Status"}}}}},{"$sort":{"Name":1}}]""",
      null, null, ["_id", "Name", "Status"])]);

  private static DbScriptInput WriteScript() => new(
    "data-fix.excluir-curva", "Excluir curva", null, "DataFix", true,
    [DbScriptCapabilities.Write], [DbScriptEnvironments.Dev],
    [new DbScriptParameter("SimulationManagementId", DbScriptParameterTypes.Guid, true, null, null)],
    [
      new DbScriptStep("divergentes", DbScriptStepKinds.Aggregate, "SimulationManagementTurnoverCurve",
        """[{"$match":{"SimulationManagementId":{"$param":"SimulationManagementId"},"Divergente":true}}]""", null, null, null),
      new DbScriptStep("excluir", DbScriptStepKinds.DeleteMany, "SimulationManagementTurnoverCurve", null,
        """{"_id":{"$in":{"$fromStep":"divergentes","field":"_id"}}}""", null, null),
    ]);

  private static Dictionary<string, JsonElement> Values(params (string Name, string Json)[] values)
    => values.ToDictionary(v => v.Name, v => JsonDocument.Parse(v.Json).RootElement.Clone());

  private DbScriptRunRequest Request(string key, string mode, Dictionary<string, JsonElement> values, Guid? dryRunId = null, string env = "dev")
    => new(ProjectId, key, env, "TESTE", values, mode, dryRunId, null, _output, "teste");

  private async Task<DbScriptRun> RunAsync(DbScriptRunRequest request)
  {
    var run = await _service.StartRunAsync(request, _developer, CancellationToken.None);
    await _executor.ExecuteAsync(run.Id, CancellationToken.None);
    return (await _store.GetRunAsync(run.Id, CancellationToken.None))!;
  }

  [Fact]
  public async Task Extract_ShouldGerarCsvFiltradoComProgressoCompleto()
  {
    await _tenant.GetCollection<BsonDocument>("SimulationManagement").InsertManyAsync(
    [
      new BsonDocument { { "_id", Csuuid(Guid.NewGuid()) }, { "Name", "A" }, { "Active", true }, { "Status", 3 }, { "BudgetCycleId", Csuuid(Cycle) } },
      new BsonDocument { { "_id", Csuuid(Guid.NewGuid()) }, { "Name", "B" }, { "Active", true }, { "Status", 9 }, { "BudgetCycleId", Csuuid(Cycle) } },
      new BsonDocument { { "_id", Csuuid(Guid.NewGuid()) }, { "Name", "C" }, { "Active", true }, { "Status", 3 }, { "BudgetCycleId", Csuuid(Guid.NewGuid()) } },
    ]);
    await _service.CreateAsync(ProjectId, ReadScript(), _developer, CancellationToken.None);

    var run = await RunAsync(Request("simulation-management.lista", DbScriptRunModes.Extract,
      Values(("BudgetCycleId", $"\"{Cycle}\""), ("Status", "[3]"))));

    Assert.Equal(DbScriptRunStatuses.Succeeded, run.Status);
    Assert.Equal(100, run.Progress.Percent);
    var file = Assert.Single(run.Files);
    Assert.Equal(1, file.Rows);
    Assert.Contains("simulation-management.lista-dev-TESTE-", Path.GetFileName(file.Path));
    var lines = await File.ReadAllLinesAsync(file.Path);
    Assert.Equal("_id;Name;Status", lines[0]);
    Assert.EndsWith(";A;3", lines[1]);
  }

  [Fact]
  public async Task DryRunEApply_ShouldSoApagarNoApplyEComBackup()
  {
    var curve = _tenant.GetCollection<BsonDocument>("SimulationManagementTurnoverCurve");
    await curve.InsertManyAsync(
    [
      new BsonDocument { { "_id", Csuuid(Guid.NewGuid()) }, { "SimulationManagementId", Csuuid(Simulation) }, { "Divergente", true } },
      new BsonDocument { { "_id", Csuuid(Guid.NewGuid()) }, { "SimulationManagementId", Csuuid(Simulation) }, { "Divergente", true } },
      new BsonDocument { { "_id", Csuuid(Guid.NewGuid()) }, { "SimulationManagementId", Csuuid(Simulation) }, { "Divergente", false } },
    ]);
    await _service.CreateAsync(ProjectId, WriteScript(), _developer, CancellationToken.None);
    var values = Values(("SimulationManagementId", $"\"{Simulation}\""));

    var dryRun = await RunAsync(Request("data-fix.excluir-curva", DbScriptRunModes.DryRun, values));

    Assert.Equal(DbScriptRunStatuses.Succeeded, dryRun.Status);
    var simulated = Assert.Single(dryRun.WriteResults);
    Assert.True(simulated.Simulated);
    Assert.Equal(2, simulated.Matched);
    Assert.Equal("backup", Assert.Single(dryRun.Files).Role);
    Assert.Equal(3, await curve.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));

    var apply = await RunAsync(Request("data-fix.excluir-curva", DbScriptRunModes.Apply, values, dryRun.Id));

    Assert.Equal(DbScriptRunStatuses.Succeeded, apply.Status);
    Assert.Equal(2, Assert.Single(apply.WriteResults).Deleted);
    Assert.Equal(1, await curve.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));

    var again = await Assert.ThrowsAsync<DomainException>(() =>
      _service.StartRunAsync(Request("data-fix.excluir-curva", DbScriptRunModes.Apply, values, dryRun.Id), _developer, CancellationToken.None));
    Assert.Contains("ja foi aplicado", again.Message);
  }

  [Fact]
  public async Task Apply_ComParametroDiferenteDoDryRun_ShouldRecusar()
  {
    await _service.CreateAsync(ProjectId, WriteScript(), _developer, CancellationToken.None);
    var dryRun = await RunAsync(Request("data-fix.excluir-curva", DbScriptRunModes.DryRun, Values(("SimulationManagementId", $"\"{Simulation}\""))));

    var ex = await Assert.ThrowsAsync<DomainException>(() => _service.StartRunAsync(
      Request("data-fix.excluir-curva", DbScriptRunModes.Apply, Values(("SimulationManagementId", $"\"{Guid.NewGuid()}\"")), dryRun.Id),
      _developer, CancellationToken.None));
    Assert.Contains("parametros", ex.Message);
  }

  [Fact]
  public async Task Apply_DepoisDeEditarOScript_ShouldRecusar()
  {
    var script = await _service.CreateAsync(ProjectId, WriteScript(), _developer, CancellationToken.None);
    var values = Values(("SimulationManagementId", $"\"{Simulation}\""));
    var dryRun = await RunAsync(Request("data-fix.excluir-curva", DbScriptRunModes.DryRun, values));

    await _service.UpdateAsync(ProjectId, script.Id, WriteScript() with { Name = "Excluir curva v2" }, _developer, CancellationToken.None);

    var ex = await Assert.ThrowsAsync<DomainException>(() => _service.StartRunAsync(
      Request("data-fix.excluir-curva", DbScriptRunModes.Apply, values, dryRun.Id), _developer, CancellationToken.None));
    Assert.Contains("mudou depois do dry-run", ex.Message);
    Assert.Equal(2, (await _service.ListVersionsAsync(ProjectId, script.Id, CancellationToken.None)).Count);
  }

  [Fact]
  public async Task Run_EscritaEmModoExtract_ShouldExigirDryRun()
  {
    await _service.CreateAsync(ProjectId, WriteScript(), _developer, CancellationToken.None);
    var ex = await Assert.ThrowsAsync<DomainException>(() => _service.StartRunAsync(
      Request("data-fix.excluir-curva", DbScriptRunModes.Extract, Values(("SimulationManagementId", $"\"{Simulation}\""))),
      _developer, CancellationToken.None));
    Assert.Contains("dryRun", ex.Message);
  }

  [Fact]
  public async Task Run_SemIssueESemCaminho_ShouldPedirOCaminho()
  {
    await _service.CreateAsync(ProjectId, ReadScript(), _developer, CancellationToken.None);
    var request = Request("simulation-management.lista", DbScriptRunModes.Extract, Values(("BudgetCycleId", $"\"{Cycle}\""))) with { OutputPath = null };

    var ex = await Assert.ThrowsAsync<DomainException>(() => _service.StartRunAsync(request, _developer, CancellationToken.None));
    Assert.Contains("caminho", ex.Message);
  }

  [Fact]
  public async Task Run_EmAmbienteNaoPermitido_ShouldRecusar()
  {
    await _service.CreateAsync(ProjectId, WriteScript(), _developer, CancellationToken.None);
    var ex = await Assert.ThrowsAsync<DomainException>(() => _service.StartRunAsync(
      Request("data-fix.excluir-curva", DbScriptRunModes.DryRun, Values(("SimulationManagementId", $"\"{Simulation}\"")), env: "prod"),
      _developer, CancellationToken.None));
    Assert.Contains("prod", ex.Message);
  }

  [Fact]
  public async Task Run_ParametroObrigatorioAusente_ShouldListarOFaltante()
  {
    await _service.CreateAsync(ProjectId, ReadScript(), _developer, CancellationToken.None);
    var ex = await Assert.ThrowsAsync<DomainException>(() => _service.StartRunAsync(
      Request("simulation-management.lista", DbScriptRunModes.Extract, Values()), _developer, CancellationToken.None));
    Assert.Contains("BudgetCycleId", ex.Message);
  }

  [Fact]
  public async Task Create_SemPerfil_ShouldNegar()
    => await Assert.ThrowsAsync<DbScriptForbiddenException>(() =>
      _service.CreateAsync(ProjectId, ReadScript(), new DbScriptActor(Guid.NewGuid(), false), CancellationToken.None));
}
