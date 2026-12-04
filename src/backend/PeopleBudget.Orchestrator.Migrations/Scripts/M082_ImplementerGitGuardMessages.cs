using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Remove dos templates a dependencia obrigatoria de Arquiteto e Devops para Git.</summary>
public sealed class M082_ImplementerGitGuardMessages : IMigration
{
  public string Version => "1.81.0";
  public string Name => "Guards de Git reconhecem a preparacao e entrega pelo implementador";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var names = new[] { "line-no-pr", "line-wrong-target", "line-not-pushed", "line-uncommitted" }
      .Select(M069_DeliveryCoverageGateTemplates.TemplateName)
      .Append("_shared/templates/hooks/branch_name_guard/role-block.md").ToArray();
    foreach (var template in await templates.Find(Builders<BsonDocument>.Filter.In("name", names)).ToListAsync())
    {
      var content = template.GetValue("content", "").AsString;
      var updated = content
        .Replace("pelo DevopsEngineer (skill git-pr-open)", "pelo proprio implementador com a habilidade git-pr-open do Portal (Devops opcional)", StringComparison.Ordinal)
        .Replace("Quem prepara os repositorios da atividade e o {{OWNER}}, na etapa de arquitetura.",
          "A preparacao pertence a {{OWNER}}, com a habilidade git-branch-setup do Portal.", StringComparison.Ordinal)
        .Replace("A branch '{{ISSUE}}' ja deve existir aqui: use 'git checkout {{ISSUE}}' para entrar nela.",
          "O implementador prepara ou reutiliza a branch '{{ISSUE}}' antes de editar, sem depender de outra etapa.", StringComparison.Ordinal);
      if (updated == content) continue;
      var result = await templates.UpdateOneAsync(template, Builders<BsonDocument>.Update.Set("content", updated)
        .Set("version", M027_LeanTechnicalRefinement.NextTemplateVersion(template.GetValue("version", BsonNull.Value)))
        .Set("updatedAt", DateTime.UtcNow));
      if (result.ModifiedCount != 1) throw new InvalidOperationException("Template alterado concorrentemente; revisar cadastro antes de repetir.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Restaurar o snapshot anterior sem sobrescrever edicoes posteriores do Portal.");
}
