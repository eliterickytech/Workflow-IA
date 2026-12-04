using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Tools;

// OrchestratorDatabaseReadService: as leituras Find usam .Find (extension, nao
// mockavel), mas ListCollectionsAsync usa ListCollectionNames (metodo de interface)
// e os guards de colecao restrita/vazia disparam antes de qualquer I/O.
public class OrchestratorDatabaseReadServiceTests
{
  private readonly IMongoDatabase _database = Substitute.For<IMongoDatabase>();

  private OrchestratorDatabaseReadService Sut() => new(_database);

  // ListCollectionsAsync/FindAsync/CountAsync (caminho feliz) usam metodos de
  // driver Mongo nao mockaveis com NSubstitute; ficam para cobertura de integracao.
  // Aqui cobrimos apenas os guards puros (colecao restrita/em branco) que disparam
  // antes de qualquer I/O.

  [Theory]
  [InlineData("users")]
  [InlineData("api_keys")]
  [InlineData("secrets")]
  public async Task FindAsync_RestrictedCollection_Throws(string collection)
  {
    await Assert.ThrowsAsync<InvalidOperationException>(() => Sut().FindAsync(collection));
  }

  [Fact]
  public async Task FindAsync_BlankCollection_Throws()
  {
    await Assert.ThrowsAsync<InvalidOperationException>(() => Sut().FindAsync("   "));
  }

  [Theory]
  [InlineData("users")]
  [InlineData("secrets")]
  public async Task CountAsync_RestrictedCollection_Throws(string collection)
  {
    await Assert.ThrowsAsync<InvalidOperationException>(() => Sut().CountAsync(collection));
  }

  [Fact]
  public async Task CountAsync_BlankCollection_Throws()
  {
    await Assert.ThrowsAsync<InvalidOperationException>(() => Sut().CountAsync(""));
  }
}
