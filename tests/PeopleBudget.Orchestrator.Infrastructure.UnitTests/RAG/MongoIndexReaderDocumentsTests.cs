using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Filtro e categorias da listagem de Documentos RAG: o combo de categoria da tela
/// filtra no servidor, junto com a busca e o escopo de projeto.
/// </summary>
public class MongoIndexReaderDocumentsTests
{
  [Fact]
  public void RootReadmeCoverageDoesNotCountUnrelatedDocuments()
  {
    var source = new BsonDocument { { "path", "." }, { "recursive", false }, { "includePatterns", new BsonArray { "README.md" } } };
    Assert.True(MongoIndexReader.SourceContainsDocument(source, "README.md"));
    Assert.False(MongoIndexReader.SourceContainsDocument(source, "docs/README.md"));
    Assert.False(MongoIndexReader.SourceContainsDocument(source, "AGENTS.md"));
  }
  private static BsonDocument Render(FilterDefinition<BsonDocument> filter)
    => filter.Render(
      BsonSerializer.SerializerRegistry.GetSerializer<BsonDocument>(),
      BsonSerializer.SerializerRegistry);

  [Fact]
  public void DocumentsFilter_SemCategoriaNemBusca_MantemSoOEscopo()
  {
    var scope = Builders<BsonDocument>.Filter.Eq("metadata.projectId", "p1");

    var filter = Render(MongoIndexReader.DocumentsFilter(scope, null, "  "));

    Assert.Equal(new BsonDocument("metadata.projectId", "p1"), filter);
  }

  [Fact]
  public void DocumentsFilter_ComCategoria_FiltraPorIgualdade()
  {
    var filter = Render(MongoIndexReader.DocumentsFilter(
      FilterDefinition<BsonDocument>.Empty, " business_rules ", null));

    Assert.Equal(new BsonDocument("category", "business_rules"), filter);
  }

  [Fact]
  public void DocumentsFilter_SemCategoriaRotulada_CasaAusenteNulaOuVazia()
  {
    var filter = Render(MongoIndexReader.DocumentsFilter(
      FilterDefinition<BsonDocument>.Empty, MongoIndexReader.NoCategory, null));

    Assert.Equal(
      new BsonDocument("category", new BsonDocument("$in", new BsonArray { BsonNull.Value, string.Empty })),
      filter);
  }

  [Fact]
  public void DocumentsFilter_CombinaEscopoCategoriaEBuscaEscapada()
  {
    var scope = Builders<BsonDocument>.Filter.Eq("metadata.projectId", "p1");

    var filter = Render(MongoIndexReader.DocumentsFilter(scope, "general_docs", "docs/a.md"));

    Assert.Equal("p1", filter["metadata.projectId"].AsString);
    Assert.Equal("general_docs", filter["category"].AsString);
    var regex = filter["source"].AsBsonRegularExpression;
    Assert.Equal(@"docs/a\.md", regex.Pattern);
    Assert.Equal("i", regex.Options);
  }

  [Fact]
  public void MergeCategories_SomaNuloEVazioEOrdenaPorQuantidade()
  {
    var merged = MongoIndexReader.MergeCategories(
    [
      ("general_docs", 3),
      (null, 2),
      (string.Empty, 4),
      ("business_rules", 10),
    ]);

    Assert.Equal(
      new[] { "business_rules", MongoIndexReader.NoCategory, "general_docs" },
      merged.Select(c => c.Category));
    Assert.Equal(new[] { 10L, 6L, 3L }, merged.Select(c => c.Count));
  }

  [Fact]
  public void MergeCategories_EmpateDesempataPeloNome()
  {
    var merged = MongoIndexReader.MergeCategories([("zeta", 1), ("Alfa", 1)]);

    Assert.Equal(new[] { "Alfa", "zeta" }, merged.Select(c => c.Category));
  }
}
