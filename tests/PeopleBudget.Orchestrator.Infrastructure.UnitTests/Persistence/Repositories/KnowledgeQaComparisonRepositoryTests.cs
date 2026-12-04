using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;
using MongoDB.Bson;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

/// <summary>
/// Comparativo Vetorial x BM25 no Mongo real (Mongo2Go): o comparativo volta inteiro do
/// historico, o voto sobrescreve, e o placar e agregado no banco por projeto e por usuario.
/// </summary>
[Collection("mongo")]
public class KnowledgeQaComparisonRepositoryTests
{
  private readonly MongoFixture _fixture;
  private readonly MongoKnowledgeQaMessageRepository _repository;

  public KnowledgeQaComparisonRepositoryTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<KnowledgeQaMessage>("knowledge_qa_messages");
    _repository = new MongoKnowledgeQaMessageRepository(fixture.Database);
  }

  private static KnowledgeQaComparison Comparison(string vectorStatus, int vectorMs, int bm25Ms)
    => KnowledgeQaComparison.Create(
      KnowledgeQaComparisonSide.Create(vectorStatus, null, vectorMs, 900, vectorStatus == "ok" ? "resposta v" : null,
        vectorStatus == "ok" ? [KnowledgeQaComparisonSource.Create("a.md", "docs/a.md", "trecho", 0.9)] : []),
      KnowledgeQaComparisonSide.Create("ok", null, bm25Ms, 800, "resposta b",
        [KnowledgeQaComparisonSource.Create("b.md", "docs/b.md", "trecho", 4.2)]),
      0, 0, null, null);

  private async Task<KnowledgeQaMessage> AddAsync(Guid user, Guid project, KnowledgeQaComparison comparison, string? vote)
  {
    var message = KnowledgeQaMessage.Create(user, project, "compare", "pergunta", null, true, comparison: comparison);
    await _repository.AddAsync(message);
    if (vote is not null)
    {
      message.Comparison!.CastVote(vote, DateTime.UtcNow);
      await _repository.SaveComparisonVoteAsync(message);
    }
    return message;
  }

  [Fact]
  public async Task ComparativoVoltaInteiroEVotoSobrescreve()
  {
    var user = Guid.NewGuid();
    var message = await AddAsync(user, Guid.NewGuid(), Comparison("ok", 120, 40), "vector");

    message.Comparison!.CastVote("bm25", DateTime.UtcNow);
    await _repository.SaveComparisonVoteAsync(message);

    var loaded = await _repository.GetByIdAsync(message.Id);
    Assert.Equal("bm25", loaded!.Comparison!.Vote);
    Assert.Equal("resposta v", loaded.Comparison.Vector.Answer);
    Assert.Equal("docs/b.md", Assert.Single(loaded.Comparison.Bm25.Sources).Source);
  }

  [Fact]
  public async Task PlacarAgregaPorProjetoEUsuario_IgnorandoLadoIndisponivelNoTempo()
  {
    var project = Guid.NewGuid();
    var me = Guid.NewGuid();
    var other = Guid.NewGuid();
    await AddAsync(me, project, Comparison("ok", 100, 50), "vector");
    await AddAsync(me, project, Comparison("ok", 300, 70), "tie");
    await AddAsync(me, project, Comparison("indisponivel", 1, 30), null);
    await AddAsync(other, project, Comparison("ok", 200, 50), "bm25");
    await AddAsync(other, Guid.NewGuid(), Comparison("ok", 999, 999), "vector");
    await _repository.AddAsync(KnowledgeQaMessage.Create(me, project, "direct", "outra", "r", true));

    var mine = await _repository.GetComparisonStatsAsync(project, me);
    var all = await _repository.GetComparisonStatsAsync(project, null);

    Assert.Equal(new KnowledgeQaComparisonStats(3, 2, 1, 0, 1, 0, 200, 50), mine);
    Assert.Equal(4, all.TotalComparisons);
    Assert.Equal(3, all.Voted);
    Assert.Equal(1, all.VectorWins);
    Assert.Equal(1, all.Bm25Wins);
    Assert.Equal(200, all.AvgVectorMs);
    Assert.Equal(50, all.AvgBm25Ms);
  }

  [Fact]
  public async Task M076CriaOIndiceDoPlacarEIdempotente()
  {
    var context = new MongoMigrationContext(_fixture.Database, new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());

    await new M076_KnowledgeQaCompareIndex().UpAsync(context);
    await new M076_KnowledgeQaCompareIndex().UpAsync(context);

    var indexes = await (await _fixture.Database.GetCollection<BsonDocument>("knowledge_qa_messages").Indexes.ListAsync()).ToListAsync();
    Assert.Contains(indexes, i => i["name"].AsString == "ix_knowledge_qa_messages_project_mode_user");
  }
}
