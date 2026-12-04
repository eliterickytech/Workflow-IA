using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// MongoTextSearch faz .Find sobre colecoes RAG (extension, nao mockavel).
// O unico ramo unit-testavel sem Mongo e o curto-circuito de tokenizacao vazia
// (query sem termos com >=3 chars), que retorna vazio antes de qualquer I/O.
public class MongoKeywordKnowledgeSearchTests
{
  private readonly IMongoDatabase _db = Substitute.For<IMongoDatabase>();
  private readonly IRagQueryLogger _queryLogger = Substitute.For<IRagQueryLogger>();

  private MongoTextSearch Sut() => new(_db, _queryLogger);

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("a b c")]   // todos com < 3 chars
  [InlineData(", . ; :")] // apenas separadores
  public async Task SearchAsync_WithoutUsableTerms_ReturnsEmptyWithoutQueryingDatabase(string query)
  {
    var result = await Sut().SearchAsync(query, mode: null);

    Assert.Empty(result);
    Assert.Empty(_db.ReceivedCalls());
  }
}
