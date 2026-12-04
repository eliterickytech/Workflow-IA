using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Revisao MongoDB mensuravel pelo trabalho do plano: a skill <c>mongo-query-reviewer</c> passa a
/// exigir linha de base antes de alterar, explain em antes/depois (pela propria captura) e explica os
/// numeros que contam (documentos e chaves examinados, troca de estagio, latencia DEV). A instrucao
/// <c>mongo-review-required</c> do ExpertDeveloper (M055) ganha a mesma regra e o aviso de que o gate
/// de entrega do harness recusa o encerramento sem as capturas. Idempotente: so regrava o conteudo.
/// </summary>
public sealed class M072_MongoReviewWorkMetrics : IMigration
{
  public string Version => "1.71.0";
  public string Name => "Revisao MongoDB: linha de base obrigatoria e trabalho do explain antes/depois";

  /// <summary>Categoria da instrucao do Backend criada pela M055.</summary>
  public const string InstructionCategory = "mongo-review-required";

  public const string BackendInstruction = """
    Revisao MongoDB e obrigatoria em TODA atividade Backend antes de qualquer commit.
    1. Ao iniciar, registre a entrega por mongo_review_require, com executionId e repositorios.
    2. Antes de alterar qualquer consulta MongoDB (filtro, projecao, ordenacao, paginacao, pipeline ou indice),
       peca ao MongoDbSpecialist a LINHA DE BASE: mongo_review_capture do formato atual em DEV, com um cenario
       nomeado. A captura grava tempo e o explain (docs e keys examinados, nReturned, estagio e indice).
    3. Depois de implementar e validar build/testes, prepare no index Git somente os arquivos documentados da entrega.
    4. Chame subagente_mongo (MongoDbSpecialist), ou mongo_review_request quando estiver pelo gateway de uma CLI.
       Passe executionId, repositorios, escopo, arquivos staged, testes, cenarios e capturas da linha de base. Ele
       captura o depois no mesmo cenario e registra o parecer com beforeCaptureId/afterCaptureId das consultas applied.
       Mesmo sem impacto MongoDB, a chamada e obrigatoria e registra no-impact, sem ganho artificial de zero.
    5. Corrija problemas bloqueantes e solicite nova revisao quando o index mudar. O Devops deve executar
       mongo_review_check antes do commit e nao pode substituir o parecer por uma declaracao no prompt.
    O gate de entrega do harness recusa encerrar a ISSUE quando o diff altera acesso ao MongoDB sem parecer ou sem
    antes/depois comparaveis (mesmo ambiente, cenario e nReturned). Ganhos so sao medidos pelas tools; reducao de
    documentos examinados e troca COLLSCAN -> IXSCAN valem mais que a latencia DEV.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var now = DateTime.UtcNow;
    var content = SeedResources.ReadResourceText("skill-content:mongo-query-reviewer.SKILL.txt");
    var skills = await context.Database.GetCollection<BsonDocument>("skills").UpdateManyAsync(
      new BsonDocument("name", "mongo-query-reviewer"),
      Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", now));
    Console.WriteLine(skills.MatchedCount > 0
      ? "  [OK] skill 'mongo-query-reviewer' atualizada (linha de base e explain antes/depois)."
      : "  [SKIP] skill 'mongo-query-reviewer' nao cadastrada (M055 cria).");

    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var agent in await agents.Find(new BsonDocument("name", "ExpertDeveloper")).ToListAsync())
    {
      var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
      var previous = instructions.OfType<BsonDocument>()
        .FirstOrDefault(i => i.GetValue("category", string.Empty) == InstructionCategory);
      if (previous is null)
      {
        Console.WriteLine("  [SKIP] ExpertDeveloper sem a instrucao mongo-review-required (M055 cria).");
        continue;
      }
      previous["content"] = BackendInstruction;
      await agents.UpdateOneAsync(new BsonDocument("_id", agent["_id"]),
        Builders<BsonDocument>.Update.Set("instructions", instructions).Set("updatedAt", now));
      Console.WriteLine("  [OK] instrucao mongo-review-required do ExpertDeveloper atualizada.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: o texto anterior era o mesmo sem a linha de base obrigatoria.");
    return Task.CompletedTask;
  }
}
