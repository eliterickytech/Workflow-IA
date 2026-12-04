using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M091_ChecklistItemOutcomes : IMigration
{
  public string Version => "1.90.0";
  public string Name => "Checklist por item: pendente, sucesso e erro com evidencia";

  public const string Instruction = """
    ### Resultado individual dos itens
    Todo item inicia Pending (pendente). Ao avaliar cada tarefa da propria etapa, registre
    checklist_check(executionId, stepOrder, stepRunId, itemId, evidence, succeeded).
    succeeded=true indica sucesso; succeeded=false registra erro com evidencia verificavel.
    Nao avalie antecipadamente itens ainda nao executados e nao transforme ausencia de evidencia em erro.
    Apos corrigir um erro, registre novamente succeeded=true na mesma tentativa; o historico e preservado.
    notApplicable=true exige sucesso e justificativa, somente para mongo-review. task-finalized e do sistema.
    Confira o resultado em checklist_get e no plan.md sincronizado. Falhas sao sinalizadas para decisao
    humana; esta instrucao nao autoriza impedir o fluxo nem dispensar aprovacao humana de handoff.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(Builders<BsonDocument>.Filter.In("name",
      new[] { "ExpertDeveloper", "CodeReviewer", "ProductOwnerFinal" })).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      var instructions = updated.GetValue("instructions", new BsonArray()).AsBsonArray;
      var instruction = instructions.OfType<BsonDocument>()
        .FirstOrDefault(i => i.GetValue("category", "") == M077_ExecutionChecklist.Category);
      if (instruction is null)
      {
        instruction = new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "agentId", original["_id"] }, { "category", M077_ExecutionChecklist.Category }, { "order", 97 },
          { "projectId", BsonNull.Value }, { "content", "" } };
        instructions.Add(instruction);
      }
      var content = instruction.GetValue("content", "").AsString;
      if (content.Contains(Instruction, StringComparison.Ordinal)) continue;
      instruction["content"] = content.TrimEnd() + "\n\n" + Instruction;
      updated["instructions"] = instructions;
      updated["updatedAt"] = DateTime.UtcNow;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      if ((await agents.ReplaceOneAsync(original, updated)).ModifiedCount != 1)
        throw new InvalidOperationException("Agente alterado concorrentemente ao atualizar os resultados do checklist.");
    }
    await context.Database.GetCollection<BsonDocument>("tools").UpdateManyAsync(new BsonDocument("name", "checklist_check"),
      Builders<BsonDocument>.Update.Set("content", "Registra resultado por item da etapa com stepOrder, stepRunId e evidencia: succeeded=true sucesso; succeeded=false erro. Sem avaliacao permanece Pending. Criterios ac-N mantem marcacao de sucesso sem etapa.")
        .Set("updatedAt", DateTime.UtcNow));
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar o historico de resultados dos itens e as personalizacoes posteriores.");
}
