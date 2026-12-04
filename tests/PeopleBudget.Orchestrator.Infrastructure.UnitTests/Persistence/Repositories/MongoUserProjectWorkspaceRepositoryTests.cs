using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoUserProjectWorkspaceRepository.
// Colecao "user_project_workspaces".
[Collection("mongo")]
public class MongoUserProjectWorkspaceRepositoryTests
{
  private readonly MongoUserProjectWorkspaceRepository _repository;

  public MongoUserProjectWorkspaceRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<UserProjectWorkspace>("user_project_workspaces");
    _repository = new MongoUserProjectWorkspaceRepository(fixture.Database);
  }

  private static UserProjectWorkspace NewWorkspace(UserId userId, SubProjectId subProjectId)
    => UserProjectWorkspace.Create(userId, subProjectId, @"C:\repos\worker", Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetByUserAndSubProject_RoundTrips()
  {
    var userId = UserId.CreateNew();
    var subProjectId = SubProjectId.CreateNew();
    var workspace = NewWorkspace(userId, subProjectId);

    await _repository.AddAsync(workspace);
    var found = await _repository.GetByUserAndSubProjectIdAsync(userId, subProjectId);

    Assert.NotNull(found);
    Assert.Equal(workspace.Id, found!.Id);
    Assert.Equal(userId, found.UserId);
    Assert.Equal(subProjectId, found.SubProjectId);
    Assert.Equal(@"C:\repos\worker", found.LocalPath);
  }

  [Fact]
  public async Task GetByUserAndSubProjectIdAsync_WhenNoMatch_ReturnsNull()
  {
    var userId = UserId.CreateNew();
    var subProjectId = SubProjectId.CreateNew();
    await _repository.AddAsync(NewWorkspace(userId, subProjectId));

    // Mesmo usuario, subprojeto diferente => sem match.
    Assert.Null(await _repository.GetByUserAndSubProjectIdAsync(userId, SubProjectId.CreateNew()));
    // Subprojeto correto, usuario diferente => sem match.
    Assert.Null(await _repository.GetByUserAndSubProjectIdAsync(UserId.CreateNew(), subProjectId));
  }

  [Fact]
  public async Task UpdateAsync_ReplacesDocument()
  {
    var userId = UserId.CreateNew();
    var subProjectId = SubProjectId.CreateNew();
    var workspace = NewWorkspace(userId, subProjectId);
    await _repository.AddAsync(workspace);

    await _repository.UpdateAsync(workspace);

    var found = await _repository.GetByUserAndSubProjectIdAsync(userId, subProjectId);
    Assert.NotNull(found);
    Assert.Equal(workspace.Id, found!.Id);
  }
}
