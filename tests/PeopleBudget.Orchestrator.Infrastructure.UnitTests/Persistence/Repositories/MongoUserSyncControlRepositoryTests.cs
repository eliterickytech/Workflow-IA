using PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

/// <summary>RIC-197: round-trip do user_sync_control no mongod real — subdocs com
/// _id CSUUID, status como string e upsert por SaveAsync.</summary>
[Collection("mongo")]
public class MongoUserSyncControlRepositoryTests
{
  private readonly MongoUserSyncControlRepository _repository;

  public MongoUserSyncControlRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<UserSyncControl>("user_sync_control");
    _repository = new MongoUserSyncControlRepository(fixture.Database);
  }

  [Fact]
  public async Task SaveAsync_ThenGet_RoundTripsProcesses()
  {
    var userId = Guid.NewGuid();
    var projectId = Guid.NewGuid();
    var control = UserSyncControl.Create(userId, projectId);
    control.UpsertCatalog(new[]
    {
      ("agents-md", "Gerando AGENTS.md", "desc", "tip"),
      ("mcp-config", "Config de MCP", "desc", "tip"),
    });
    control.GetProcess("agents-md")!.MarkCompleted("hash-1", new[] { "AGENTS.md" });
    control.GetProcess("mcp-config")!.MarkFailed("EPERM", new[] { ".vscode/mcp.json" });

    await _repository.SaveAsync(control);
    var found = await _repository.GetAsync(userId, projectId);

    Assert.NotNull(found);
    Assert.Equal(control.Id, found!.Id);
    Assert.Equal(2, found.Processes.Count);
    var agents = found.GetProcess("agents-md")!;
    Assert.Equal(ESyncStatus.Completed, agents.Status);
    Assert.Equal("hash-1", agents.ContentHash);
    Assert.Equal(new[] { "AGENTS.md" }, agents.TargetPaths.ToArray());
    Assert.NotEqual(Guid.Empty, agents.Id);
    var mcp = found.GetProcess("mcp-config")!;
    Assert.Equal(ESyncStatus.Failed, mcp.Status);
    Assert.Equal("EPERM", mcp.Error);
  }

  [Fact]
  public async Task SaveAsync_IsUpsert_ByAggregateId()
  {
    var userId = Guid.NewGuid();
    var projectId = Guid.NewGuid();
    var control = UserSyncControl.Create(userId, projectId);
    control.UpsertCatalog(new[] { ("agents-md", "AGENTS", "d", "t") });
    await _repository.SaveAsync(control);

    control.GetProcess("agents-md")!.MarkCompleted("h2", new[] { "AGENTS.md" });
    await _repository.SaveAsync(control);

    var found = await _repository.GetAsync(userId, projectId);
    Assert.Equal("h2", found!.GetProcess("agents-md")!.ContentHash);
  }

  [Fact]
  public async Task GetAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetAsync(Guid.NewGuid(), Guid.NewGuid()));
  }
}
