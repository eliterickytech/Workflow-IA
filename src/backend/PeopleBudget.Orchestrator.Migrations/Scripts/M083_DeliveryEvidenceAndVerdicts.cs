using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Contratos coerentes, reparo apenas de formato e retorno explicito de qualidade no Portal.</summary>
public sealed class M083_DeliveryEvidenceAndVerdicts : IMigration
{
  private static BsonArray ReadArray(BsonDocument doc, string key)
    => doc.TryGetValue(key, out var value) && value is BsonArray array ? array : new BsonArray();

  public static string OptionalSonar(string text)
  {
    var policy = SeedResources.ReadResourceText("runtime-template:optional-sonar-policy.md").Trim();
    var rewritten = System.Text.RegularExpressions.Regex.Replace(text,
      @"(?m)^Preserve o gate tecnico: consultar SonarQube[^\r\n]*", policy);
    rewritten = System.Text.RegularExpressions.Regex.Replace(rewritten,
      @"(?m)^- Gate Sonar reprovado[^\r\n]*", "- " + policy);
    return rewritten.Replace("Testes e Sonar com evidencia obrigatoria", "Testes com evidencia obrigatoria; SonarQube opcional", StringComparison.Ordinal)
      .Replace("- [ ] Gate do Sonar atendido no PR/branch e new code. Evidencia: {projeto, gate e issues; ou pendencia}.",
        "- SonarQube (opcional): {nao utilizado, ou projeto, gate e issues consultados}. Ausencia nao bloqueia aprovacao.", StringComparison.Ordinal)
      .Replace("incluindo o gate do SonarQube", "com SonarQube opcional", StringComparison.Ordinal);
  }
  public string Version => "1.82.0";
  public string Name => "Evidencias atuais e vereditos de entrega com retorno de ajuste";

  public static void RewriteAgent(BsonDocument agent)
  {
    var isImplementer = agent["name"].AsString is "ExpertDeveloper" or "FrontendSpecialist";
    var fields = ReadArray(agent, "fields");
    var name = isImplementer ? "repository_path" : "verdict";
    if (!fields.OfType<BsonDocument>().Any(f => f.GetValue("name", "") == name))
      fields.Add(new BsonDocument { { "name", name }, { "type", "Text" }, { "required", true },
        { "allowedValues", isImplementer ? new BsonArray() : new BsonArray { "ENTREGUE", "AJUSTAR", "BLOQUEADO" } },
        { "description", isImplementer ? "Checkout realmente utilizado, proveniente do Portal ou de worktree comprovado do mesmo repositorio, na branch da ISSUE."
          : agent["name"] == "CodeReviewer" ? "Veredito canonico coerente com veredito: aprovado/ENTREGUE, ajustes/AJUSTAR, reprovado/BLOQUEADO."
          : "Veredito canonico coerente com parecer: entregue/ENTREGUE, ajustar/AJUSTAR, cancelado/BLOQUEADO." } });
    agent["fields"] = fields;
    var instructions = ReadArray(agent, "instructions");
    var existing = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == "delivery-evidence");
    if (existing is null)
    {
      existing = new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "agentId", agent["_id"] }, { "category", "delivery-evidence" }, { "order", 96 }, { "projectId", BsonNull.Value } };
      instructions.Add(existing);
    }
    existing["content"] = SeedResources.ReadResourceText("runtime-template:delivery-evidence-contract.md");
    if (agent["name"] == "CodeReviewer")
    {
      foreach (var instruction in instructions.OfType<BsonDocument>())
        if (instruction.GetValue("content", BsonNull.Value) is BsonString content) instruction["content"] = OptionalSonar(content.AsString);
      if (agent.GetValue("sectionData", BsonNull.Value) is BsonDocument sections)
        foreach (var section in sections.Elements.ToArray()) if (section.Value is BsonString value) sections[section.Name] = OptionalSonar(value.AsString);
    }
    agent["instructions"] = instructions;
  }

  public static bool AddAdjustmentRoutes(BsonDocument workflow)
  {
    var changed = false;
    var steps = ReadArray(workflow, "steps").OfType<BsonDocument>().ToList();
    foreach (var final in steps.Where(s => s.GetValue("agentName", "").AsString is "ProductOwnerFinal" or "CodeReviewer"))
    {
      var routes = ReadArray(final, "routes");
      if (routes.OfType<BsonDocument>().Any(r => r.GetValue("verdict", "") == "Adjust"
          || r.GetValue("field", "") == "parecer" && r.GetValue("value", "") == "ajustar")) continue;
      var target = steps.Where(s => s.GetValue("order", 0).ToInt32() < final.GetValue("order", 0).ToInt32()
          && s.GetValue("agentName", "").AsString is "ExpertDeveloper" or "FrontendSpecialist")
        .OrderBy(s => s["order"].ToInt32()).FirstOrDefault();
      if (target is null) continue;
      routes.Add(new BsonDocument { { "field", BsonNull.Value }, { "operator", "Equals" }, { "value", BsonNull.Value },
        { "targetStepId", target["_id"] }, { "isDefault", false }, { "verdict", "Adjust" }, { "maxIterations", 3 } });
      final["routes"] = routes;
      changed = true;
    }
    return changed;
  }

  public static bool AddTechnicalReview(BsonDocument workflow, BsonValue reviewerId)
  {
    var steps = ReadArray(workflow, "steps");
    if (steps.OfType<BsonDocument>().Any(s => s.GetValue("agentName", "") == "CodeReviewer")) return false;
    var final = steps.OfType<BsonDocument>().FirstOrDefault(s => s.GetValue("agentName", "") == "ProductOwnerFinal");
    if (final is null || !steps.OfType<BsonDocument>().Any(s => s.GetValue("agentName", "").AsString is "ExpertDeveloper" or "FrontendSpecialist")) return false;
    var order = final["order"].ToInt32();
    foreach (var step in steps.OfType<BsonDocument>().Where(s => s["order"].ToInt32() >= order)) step["order"] = step["order"].ToInt32() + 1;
    var id = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    foreach (var step in steps.OfType<BsonDocument>().Where(s => s["order"].ToInt32() < order))
    {
      if (step.GetValue("nextStepIdOnSuccess", BsonNull.Value).Equals(final["_id"])) step["nextStepIdOnSuccess"] = id;
      foreach (var route in ReadArray(step, "routes").OfType<BsonDocument>())
        if (route.GetValue("targetStepId", BsonNull.Value).Equals(final["_id"])) route["targetStepId"] = id;
    }
    steps.Add(new BsonDocument { { "_id", id }, { "workflowId", workflow["_id"] }, { "agentId", reviewerId }, { "agentName", "CodeReviewer" },
      { "order", order }, { "requiresApproval", false }, { "timeoutMinutes", 30 }, { "stepType", "Normal" }, { "maxRetries", 0 },
      { "outputArtifactPath", "code-review.md" }, { "nextStepIdOnSuccess", final["_id"] }, { "nextStepIdOnFailure", BsonNull.Value },
      { "routes", new BsonArray { new BsonDocument { { "field", BsonNull.Value }, { "operator", "Equals" }, { "value", BsonNull.Value },
        { "targetStepId", final["_id"] }, { "isDefault", true }, { "verdict", BsonNull.Value }, { "maxIterations", 0 } } } } });
    workflow["steps"] = new BsonArray(steps.OfType<BsonDocument>().OrderBy(s => s["order"].ToInt32()));
    if (workflow.GetValue("description", BsonNull.Value) is BsonString description)
      workflow["description"] = description.AsString.Replace("agente unico", "implementacao, revisao tecnica e validacao final", StringComparison.Ordinal);
    return true;
  }

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    var reviewer = await agents.Find(new BsonDocument { { "name", "CodeReviewer" }, { "isActive", true } }).FirstOrDefaultAsync()
      ?? throw new InvalidOperationException("CodeReviewer ativo ausente no Portal; nenhuma alteracao aplicada.");
    var workflowCollection = context.Database.GetCollection<BsonDocument>("workflows");
    var plans = await workflowCollection.Find(new BsonDocument("steps.agentName", "ProductOwnerFinal")).ToListAsync();
    var active = new BsonDocument {
      { "workflowId", new BsonDocument("$in", new BsonArray(plans.Select(p => p["_id"]))) },
      { "driver", new BsonDocument("$in", new BsonArray { "Worker", "LocalWorker" }) },
      { "statusName", new BsonRegularExpression("^(Pendente|Em andamento|Aguardando aprova[cç][aã]o|Pending|Running|AwaitingApproval)$", "i") }
    };
    if (await context.Database.GetCollection<BsonDocument>("executions").Find(active).AnyAsync())
      throw new InvalidOperationException("Ha execucao de servidor ativa nestes planos; concluir/cancelar pelo Portal antes de migrar a estrutura. Nenhuma alteracao aplicada.");
    foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.In("name", new[] { "ExpertDeveloper", "FrontendSpecialist", "ProductOwnerFinal", "CodeReviewer" })).ToListAsync())
    {
      var updated = agent.DeepClone().AsBsonDocument;
      RewriteAgent(updated);
      if (updated.Equals(agent)) continue;
      updated["updatedAt"] = DateTime.UtcNow;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      if ((await agents.ReplaceOneAsync(agent, updated)).ModifiedCount != 1) throw new InvalidOperationException("Agente alterado concorrentemente.");
    }
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    foreach (var template in await templates.Find(new BsonDocument("name", "_shared/templates/agents/result/code-reviewer.review-report.md")).ToListAsync())
    {
      var content = template.GetValue("content", "").AsString;
      var updated = OptionalSonar(content);
      if (updated != content) await templates.UpdateOneAsync(template, Builders<BsonDocument>.Update.Set("content", updated)
        .Set("version", M027_LeanTechnicalRefinement.NextTemplateVersion(template.GetValue("version", BsonNull.Value))).Set("updatedAt", DateTime.UtcNow));
    }
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    foreach (var skill in await skills.Find(new BsonDocument("name", "code-review-quality-gate")).ToListAsync())
    {
      var content = skill.GetValue("content", "").AsString;
      var updated = OptionalSonar(content);
      if (updated != content) await skills.UpdateOneAsync(skill, Builders<BsonDocument>.Update.Set("content", updated)
        .Set("description", OptionalSonar(skill.GetValue("description", "").AsString)).Set("updatedAt", DateTime.UtcNow));
    }
    var name = AgentPromptTemplateNames.CliContractRepair;
    if (!await templates.Find(new BsonDocument("name", name)).AnyAsync())
      await templates.InsertOneAsync(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "name", name }, { "displayName", "Reparo de formato de contrato" }, { "content", SeedResources.ReadResourceText("runtime-template:cli-contract-repair.md") },
        { "version", "v1" }, { "isActive", true }, { "projectId", BsonNull.Value }, { "groupBy", "file-template" },
        { "description", "Reparo exclusivo de formato, sem promover bloqueio a aprovacao. Placeholders: ContractViolations e ContractFields." },
        { "tooltip", "Carregado do Portal antes da segunda chamada, sem fallback de texto no codigo." }, { "updatedBy", BsonNull.Value }, { "provenance", BsonNull.Value },
        { "createdBy", new BsonBinaryData(new Guid("22222222-2222-2222-2222-222222222222"), GuidRepresentation.CSharpLegacy) }, { "createdAt", DateTime.UtcNow }, { "updatedAt", DateTime.UtcNow } });
    var workflows = context.Database.GetCollection<BsonDocument>("workflows");
    foreach (var workflow in await workflows.Find(new BsonDocument("steps.agentName", "ProductOwnerFinal")).ToListAsync())
    {
      var updated = workflow.DeepClone().AsBsonDocument;
      var changed = AddTechnicalReview(updated, reviewer["_id"]);
      changed |= AddAdjustmentRoutes(updated);
      if (!changed) continue;
      updated["updatedAt"] = DateTime.UtcNow;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      if ((await workflows.ReplaceOneAsync(workflow, updated)).ModifiedCount != 1) throw new InvalidOperationException("Workflow alterado concorrentemente.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Restaurar snapshot dos cadastros sem sobrescrever edicoes posteriores.");
}
