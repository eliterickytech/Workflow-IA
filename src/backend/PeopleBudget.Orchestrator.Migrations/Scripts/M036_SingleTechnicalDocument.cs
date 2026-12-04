using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public class M036_SingleTechnicalDocument : IMigration
{
  public string Version => "1.35.0";
  public string Name => "Refinamento generico em tecnico.md; aposenta os quatro templates SDD";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var templates = db.GetCollection<BsonDocument>("prompt_templates");
    foreach (var (kind, resource) in new[] { ("prompt", "technical-prompt"), ("result", "technical-result"), ("continuation", "technical-continuation") })
      await UpdateTemplate(templates, $"_shared/templates/spec-assistant/{kind}/tecnico.md", SeedResources.ReadResourceText($"template-content:{resource}.txt"));

    await UpdateTemplate(templates, "_shared/templates/agents/result/systems-architect.technical-refinement.md",
      SeedResources.ReadResourceText("template-content:technical-result.txt"));

    foreach (var collectionName in new[] { "agents", "workflows", "skills", "catalog_files", "prompt_templates" })
    {
      var collection = db.GetCollection<BsonDocument>(collectionName);
      foreach (var current in await collection.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
      {
        var name = current.GetValue("name", "").AsString;
        if (!IsManagedReference(collectionName, name)) continue;
        if (collectionName == "prompt_templates" &&
            (TechnicalRefinementFormat.RetiredTemplates.Contains(name) || name.Contains("/spec-assistant/"))) continue;
        var updated = current.DeepClone().AsBsonDocument;
        if (collectionName == "agents") UpdateAgent(updated);
        else if (collectionName == "skills" && name == "sdd-spec-writer")
        {
          updated["content"] = SeedResources.ReadResourceText("skill-content:sdd-spec-writer.SKILL.txt");
          updated["description"] = "Refinar uma ISSUE em tecnico.md: escopo, alteracoes, tarefas com aceite e testes.";
        }
        else RewriteFields(updated);
        if (updated.Equals(current)) continue;
        updated["updatedAt"] = DateTime.UtcNow;
        if (collectionName == "prompt_templates")
          updated["version"] = M027_LeanTechnicalRefinement.NextTemplateVersion(current.GetValue("version", BsonNull.Value));
        else if (updated.TryGetValue("version", out var version) && version is BsonDocument semver)
          semver["patch"] = semver.GetValue("patch", 0).ToInt32() + 1;
        await collection.ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", current["_id"]), updated);
        Console.WriteLine($"  [OK] {collectionName}: {name}");
      }
    }

    var retired = await templates.UpdateManyAsync(
      Builders<BsonDocument>.Filter.In("name", TechnicalRefinementFormat.RetiredTemplates),
      Builders<BsonDocument>.Update.Set("isActive", false).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] {retired.ModifiedCount} templates SDD aposentados; historico preservado.");

    await db.GetCollection<BsonDocument>("spec_refinements").UpdateManyAsync(
      Builders<BsonDocument>.Filter.In("mode", new BsonValue[] { 2, "Technical" }),
      Builders<BsonDocument>.Update.Unset("cliSessionId").Unset("cliTool").Unset("cliArtifactHash"));
  }

  private static async Task UpdateTemplate(IMongoCollection<BsonDocument> templates, string name, string content)
  {
    var filter = Builders<BsonDocument>.Filter.Eq("name", name);
    var current = await templates.Find(filter).FirstOrDefaultAsync();
    if (current is null)
    {
      await templates.InsertOneAsync(new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "name", name }, { "displayName", name }, { "content", content }, { "version", "v4" },
        { "groupBy", "file-template" }, { "description", "Refinamento tecnico unico e generico" },
        { "tooltip", "" }, { "isActive", true }, { "projectId", BsonNull.Value },
        { "createdBy", new BsonBinaryData(Guid.Empty, GuidRepresentation.CSharpLegacy) },
        { "updatedBy", BsonNull.Value }, { "createdAt", DateTime.UtcNow }, { "updatedAt", DateTime.UtcNow },
        { "provenance", BsonNull.Value },
      });
      return;
    }
    if (current.GetValue("content", "").AsString.Replace("\r\n", "\n").Trim() == content.Replace("\r\n", "\n").Trim()) return;
    await templates.UpdateOneAsync(filter, Builders<BsonDocument>.Update
      .Set("content", content).Set("version", M027_LeanTechnicalRefinement.NextTemplateVersion(current.GetValue("version", BsonNull.Value)))
      .Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] {name}");
  }

  private static void UpdateAgent(BsonDocument agent)
  {
    if (agent.TryGetValue("outputs", out var value) && value.IsBsonArray)
    {
      var outputs = value.AsBsonArray.OfType<BsonDocument>().ToList();
      var technical = outputs.FirstOrDefault(o => o.GetValue("name", "").AsString is "spec.md" or "plan.md" or "tasks.md");
      outputs.RemoveAll(o => o.GetValue("name", "").AsString is "spec.md" or "plan.md" or "tasks.md" or "progress.md" or "results/systems-architect.technical-refinement.md");
      if (technical is not null && !outputs.Any(o => o.GetValue("name", "") == "tecnico.md"))
      {
        technical["name"] = "tecnico.md";
        technical["description"] = "Refinamento unico: objetivo/escopo, onde alterar, tarefas com aceite e testes.";
        outputs.Insert(0, technical);
      }
      agent["outputs"] = new BsonArray(outputs);
    }
    RewriteFields(agent);
    if (agent.TryGetValue("instructions", out var instructions) && instructions.IsBsonArray)
      foreach (var instruction in instructions.AsBsonArray.OfType<BsonDocument>())
        if (instruction.GetValue("category", "") == "output-format:systems-architect.technical-refinement")
          instruction["content"] = SeedResources.ReadResourceText("template-content:technical-result.txt");
    if (agent.GetValue("name", "") == "SystemsArchitect" && agent.TryGetValue("sectionData", out var sectionData))
      sectionData.AsBsonDocument["saida"] = "Produza tecnico.md seguindo o template systems-architect.technical-refinement. Reutilize o refinamento aprovado; acrescente somente lacunas reais. Andamento e evidencias ficam na atividade do Portal. ADR separado somente para decisao arquitetural relevante.";
  }

  private static bool IsManagedReference(string collection, string name) => collection switch
  {
    "agents" => name is "ProductOwner" or "RequirementsAnalyst" or "SystemsArchitect" or "ExpertDeveloper" or "FrontendSpecialist" or "ProductOwnerFinal",
    "workflows" => name == "SDD - Fullstack",
    "skills" => name is "sdd-spec-writer" or "backend-pr-description" or "frontend-pr-description" or "git-pr-open",
    "catalog_files" => name is "_shared/agents/workflow-orchestrator.agent.md" or "_shared/instructions/systems-architect.instructions.md" or "_shared/guardrails/escopo-de-escrita.guardrails.md",
    "prompt_templates" => name is "Spec Writer" or "Plan Writer" or "_shared/templates/hooks/file_scope_guard/block-out-of-scope.md" or "_shared/templates/hooks/prettier_pollution_detector/warn-pollution.md",
    _ => false,
  };

  private static void RewriteFields(BsonValue value)
  {
    if (value is BsonDocument doc)
    {
      foreach (var key in doc.Names.ToArray())
      {
        if (key is "_id" or "name" or "provenance" or "projectId") continue;
        if (doc[key].IsString) doc[key] = RewriteText(doc[key].AsString);
        else RewriteFields(doc[key]);
      }
    }
    else if (value is BsonArray array)
      for (var i = 0; i < array.Count; i++)
        if (array[i].IsString) array[i] = RewriteText(array[i].AsString);
        else RewriteFields(array[i]);
  }

  private static string RewriteText(string text)
  {
    text = Regex.Replace(text, @"(?m)^.*data/[^\r\n]*progress\.md[^\r\n]*\r?\n", "");
    text = Regex.Replace(text, @"(?:`?(?:spec|plan|tasks|progress)\.md`?\s*(?:[,/+|]|e|\+)\s*)+`?(?:spec|plan|tasks|progress)\.md`?", "`tecnico.md`");
    text = Regex.Replace(text, @"\b(?:spec|plan|tasks)\.md\b", "tecnico.md");
    text = text.Replace("progress.md", "registro da atividade no Portal")
      .Replace("4 documentos SDD", "documento tecnico")
      .Replace("quatro artefatos", "um documento tecnico");
    return text;
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("A reversao exige restaurar o backup do catalogo; refinamentos historicos nao foram alterados.");
}
