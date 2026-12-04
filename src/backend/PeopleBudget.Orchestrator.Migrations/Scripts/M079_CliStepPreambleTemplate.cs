using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M079_CliStepPreambleTemplate : IMigration
{
  public string Version => "1.78.0";
  public string Name => "Preambulo da CLI em template editavel no Portal, sem prompt fixo no roteador";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var filter = Builders<BsonDocument>.Filter.Eq("name", AgentPromptTemplateNames.CliStepPreamble);
    if (await templates.Find(filter).AnyAsync()) return;
    var now = DateTime.UtcNow;
    await templates.InsertOneAsync(new BsonDocument
    {
      { "_id", new BsonBinaryData(new Guid("ec3ba563-3b54-462c-bf9c-75aa45fa6f45"), GuidRepresentation.CSharpLegacy) },
      { "name", AgentPromptTemplateNames.CliStepPreamble }, { "displayName", "Contrato operacional do passo - CLI" },
      { "content", SeedResources.ReadResourceText("runtime-template:cli-step-preamble.md") },
      { "version", "v1" }, { "description", "Preambulo da chamada CLI. Placeholders: WorkflowName, StepOrder, AgentName, Activity, ActivityId, ExecutionId, WorkingDirectory, entre chaves duplas." },
      { "groupBy", "file-template" }, { "tooltip", "Carregado do banco a cada chamada CLI; sem fallback de texto no codigo." },
      { "createdBy", new BsonBinaryData(new Guid("22222222-2222-2222-2222-222222222222"), GuidRepresentation.CSharpLegacy) },
      { "updatedBy", BsonNull.Value }, { "isActive", true }, { "projectId", BsonNull.Value },
      { "createdAt", now }, { "updatedAt", now }, { "provenance", BsonNull.Value }
    });
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("O template pode ter sido editado no Portal; restaurar o snapshot do catalogo para rollback.");
}
