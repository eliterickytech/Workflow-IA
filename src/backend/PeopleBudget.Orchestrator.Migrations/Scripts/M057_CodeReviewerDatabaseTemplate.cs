using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Substitui a copia do relatorio no agente por referencia ao template cadastrado.</summary>
public sealed class M057_CodeReviewerDatabaseTemplate : IMigration
{
  public string Version => "1.56.0";
  public string Name => "CodeReviewer carrega template da base em cada execucao";
  public const string ReferenceCategory = "output-format-template:code-reviewer.review-report";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var template = await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .Find(new BsonDocument("name", M056_FullstackCodeReviewer.ReportTemplateName)).SingleOrDefaultAsync();
    if (template is null)
      throw new InvalidOperationException("Aplique M056 para cadastrar o template do CodeReviewer antes desta migration.");

    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(new BsonDocument("name", "CodeReviewer")).ToListAsync())
    {
      var agent = original.DeepClone().AsBsonDocument;
      var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
      var matches = instructions.OfType<BsonDocument>().Where(i =>
        i.GetValue("category", string.Empty).AsString is
          "output-format:code-reviewer.review-report" or ReferenceCategory).ToList();
      var reference = matches.FirstOrDefault() ?? new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "projectId", BsonNull.Value }
      };
      foreach (var match in matches) instructions.Remove(match);
      reference["category"] = ReferenceCategory;
      reference["content"] = M056_FullstackCodeReviewer.ReportTemplateName;
      reference["order"] = 91;
      instructions.Add(reference);
      agent["instructions"] = instructions;
      if (agent.Equals(original)) continue;
      agent["updatedAt"] = DateTime.UtcNow;
      if (agent.GetValue("version", BsonNull.Value) is BsonDocument version)
        version["patch"] = version.GetValue("patch", 0).ToInt32() + 1;
      await agents.ReplaceOneAsync(new BsonDocument("_id", original["_id"]), agent);
    }
    Console.WriteLine("  [OK] CodeReviewer referencia prompt_templates; conteudo e versao do template preservados.");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Restaure explicitamente o vinculo anterior sem sobrescrever o template editado no Portal.");
}
