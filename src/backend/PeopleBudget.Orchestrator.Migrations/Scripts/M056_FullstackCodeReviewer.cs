using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>CodeReviewer unico para frontend/backend, com checklist e artefato estavel.</summary>
public sealed class M056_FullstackCodeReviewer : IMigration
{
  public string Version => "1.55.0";
  public string Name => "CodeReviewer fullstack pelo diff do PR e checklist em code-review.md";
  public const string ReportTemplateName = "_shared/templates/agents/result/code-reviewer.review-report.md";
  private const string SkillName = "code-review-quality-gate";
  private const string OutputCategory = "output-format:code-reviewer.review-report";
  private static readonly Guid SystemUser = new("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;
    var agents = db.GetCollection<BsonDocument>("agents");
    var reviewers = await agents.Find(new BsonDocument("name", "CodeReviewer")).ToListAsync();
    if (reviewers.Count == 0) throw new InvalidOperationException("CodeReviewer deve estar cadastrado antes desta migration.");
    var skillContent = SeedResources.ReadResourceText($"skill-content:{SkillName}.SKILL.txt");
    var report = SeedResources.ReadResourceText("template-content:code-reviewer-report.txt");
    var skills = db.GetCollection<BsonDocument>("skills");
    var skill = await skills.Find(new BsonDocument("name", SkillName)).FirstOrDefaultAsync();
    var skillId = skill?.GetValue("_id") ?? Id();
    var description = skillContent.Split('\n').Select(line => line.Trim())
      .First(line => line.StartsWith("description:", StringComparison.Ordinal))["description:".Length..].Trim().Trim('"');
    await skills.UpdateOneAsync(new BsonDocument("name", SkillName), Builders<BsonDocument>.Update
      .Set("content", skillContent).Set("description", description).Set("displayName", "Code review frontend e backend")
      .Set("isActive", true).Set("updatedAt", now)
      .SetOnInsert("_id", skillId).SetOnInsert("name", SkillName).SetOnInsert("category", "Documentation")
      .SetOnInsert("projectId", BsonNull.Value).SetOnInsert("requires", new BsonArray())
      .SetOnInsert("mCPServerName", BsonNull.Value).SetOnInsert("mCPToolName", BsonNull.Value)
      .SetOnInsert("autoInvoke", false).SetOnInsert("isReadOnly", true).SetOnInsert("parameters", new BsonArray())
      .SetOnInsert("createdBy", new BsonBinaryData(SystemUser, GuidRepresentation.CSharpLegacy)).SetOnInsert("createdAt", now),
      new UpdateOptions { IsUpsert = true });

    await UpdateReportTemplate(db, report, now);
    foreach (var original in reviewers)
    {
      var agent = original.DeepClone().AsBsonDocument;
      agent["displayName"] = "Revisor de Codigo";
      agent["description"] = "CodeReviewer: revisa frontend e backend pelo diff do PR, comprova criterios de aceite e grava checklist com evidencias em code-review.md.";
      agent["subProjectScope"] = BsonNull.Value;
      agent["promptFormIdWhenRefined"] = BsonNull.Value;
      var sections = agent.GetValue("sectionData", new BsonDocument()).AsBsonDocument;
      foreach (var field in Sections()) sections[field.Name] = field.Value;
      agent["sectionData"] = sections;
      var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
      SetInstruction(instructions, "instructions", string.Join("\n\n", Sections().Select(e => $"# {e.Name}\n{e.Value.AsString}")), 1);
      SetInstruction(instructions, "guardrails", Guardrails, 3);
      SetInstruction(instructions, OutputCategory, report, 91);
      agent["instructions"] = instructions;
      var assigned = agent.GetValue("skills", new BsonArray()).AsBsonArray;
      var assignment = assigned.OfType<BsonDocument>().FirstOrDefault(s => s.GetValue("skillId", BsonNull.Value) == skillId);
      if (assignment is null) assigned.Add(new BsonDocument { { "_id", Id() }, { "skillId", skillId }, { "isActive", true },
        { "projectId", BsonNull.Value }, { "createdAt", now }, { "updatedAt", BsonNull.Value } });
      else assignment["isActive"] = true;
      agent["skills"] = assigned;
      var outputs = agent.GetValue("outputs", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
        .Where(o => o.GetValue("name", string.Empty).AsString is not
          ("results/code-reviewer.review-report.md" or "code-reviewer.review-report.md" or "code-review.md")).ToList();
      outputs.Add(new BsonDocument { { "name", "code-review.md" }, { "type", "documentation" }, { "required", true },
        { "description", "Checklist de code review frontend/backend com criterios, diff do PR, evidencias, achados e parecer." },
        { "workflowVariants", new BsonArray() } });
      agent["outputs"] = new BsonArray(outputs);
      if (agent.Equals(original)) continue;
      agent["updatedAt"] = now;
      if (agent.GetValue("version", BsonNull.Value) is BsonDocument version)
        version["patch"] = version.GetValue("patch", 0).ToInt32() + 1;
      await agents.ReplaceOneAsync(new BsonDocument("_id", original["_id"]), agent);
      Console.WriteLine("  [OK] CodeReviewer: instrucoes, skill e saida frontend/backend atualizadas; bindings e tools preservados.");
    }

    var reviewerIds = reviewers.Select(a => a["_id"]).ToHashSet();
    var workflows = db.GetCollection<BsonDocument>("workflows");
    foreach (var workflow in await workflows.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var changed = false;
      foreach (var step in workflow.GetValue("steps", new BsonArray()).AsBsonArray.OfType<BsonDocument>())
      {
        if (step.GetValue("agentName", string.Empty) != "CodeReviewer" && !reviewerIds.Contains(step.GetValue("agentId", BsonNull.Value))) continue;
        if (step.GetValue("outputArtifactPath", BsonNull.Value) == "code-review.md") continue;
        step["outputArtifactPath"] = "code-review.md";
        changed = true;
      }
      if (changed) await workflows.UpdateOneAsync(new BsonDocument("_id", workflow["_id"]),
        Builders<BsonDocument>.Update.Set("steps", workflow["steps"]).Set("updatedAt", now));
    }
    Console.WriteLine("  [OK] Relatorio canonico e etapas CodeReviewer atualizados. Sincronizacao do Ambiente permanece manual.");
  }

  private static BsonDocument Sections() => new()
  {
    { "titulo", "# CodeReviewer - Revisao frontend e backend" },
    { "papel", "Voce e o CodeReviewer do projeto {Project}. Revise tanto frontend quanto backend e seus contratos. Evidencia acima de opiniao; nao implementar correcoes." },
    { "objetivo", "Validar todos os criterios de aceite pelo diff do PR e emitir parecer com checklist individual em data/{slug}/out/{ISSUE}/code-review.md." },
    { "contexto", "Use os criterios do tracker e do tecnico.md aprovado, os PRs da atividade e os padroes das stacks impactadas. Relato de implementacao orienta a leitura, mas nao substitui o diff do PR." },
    { "ferramentas", "Siga a skill code-review-quality-gate. Use somente as tools de leitura do provedor, tracker, stack e SonarQube injetadas. Registre ausencia de acesso no relatorio; nao invente evidencias nem credenciais." },
    { "tarefa", "1. Registrar PRs, branches e SHAs e ler o diff integral.\n2. Verificar individualmente todos os criterios de aceite contra codigo e testes.\n3. Comparar frontend/backend com exemplos existentes do sistema.\n4. Identificar codigo extra injustificado, duplicacao e itens fora do escopo.\n5. Recusar comentarios inline introduzidos ou modificados, distinguindo strings/URLs e documentacao permitida.\n6. Avaliar testes e os gates de analise estatica.\n7. Preencher o checklist, achados e parecer; revalidar os SHAs antes de concluir." },
    { "guardrails", "Obedeca os guardrails injetados e a skill. [x] exige validacao atendida com evidencia; [ ] significa falha, parcial ou nao verificado. Nao aplicavel exige justificativa e nao conta como validado." },
    { "handoff", "Respeite o gate do workflow. Criterio incompleto, comentario inline ou pendencia obrigatoria impede aprovacao. Retorne achados ao Backend/Frontend responsavel; nao corrija nem publique comentarios no PR por conta propria." },
    { "saida", "Produza code-review.md no diretorio estavel data/{slug}/out/{ISSUE}/, seguindo o template code-reviewer.review-report injetado. Atualize o arquivo com cada item validado e sua evidencia. No MAF, devolva o Markdown completo como saida para o executor persistir; mantenha o bloco step-fields com veredito exigido pelo fluxo. Nao usar results/ ou nome numerado." },
    { "criterios", "- [ ] Todos os criterios de aceite comprovados individualmente\n- [ ] Diff integral dos PRs revisado com SHAs registrados\n- [ ] Padroes de frontend e backend aplicaveis validados\n- [ ] Somente codigo necessario, sem extras injustificados\n- [ ] Nenhum comentario inline introduzido ou modificado\n- [ ] Testes e Sonar com evidencia obrigatoria\n- [ ] Arquivo code-review.md salvo e parecer coerente com as pendencias" }
  };

  private const string Guardrails = """
    # Guardrails - CodeReviewer frontend e backend
    - Revisar, nao implementar: somente o arquivo de parecer; nenhuma correcao de codigo durante a revisao.
    - A fonte do escopo e o diff integral da versao identificada do PR. Nao aprovar codigo local ausente do PR.
    - Todo criterio de aceite tem item proprio e evidencia de implementacao. Check marcado sem evidencia e invalido.
    - Validar os padroes existentes e a necessidade de cada alteracao. Nao exigir refatoracao ampla ou cosmetica fora do escopo.
    - Nenhum comentario inline introduzido ou modificado pode permanecer aprovado; nao confundir literais ou documentacao de membros permitida com comentario inline.
    - Sem evidencia minima de testes na area alterada, sem aprovacao. Respeitar os gates de cobertura do projeto.
    - Gate Sonar reprovado, BUG/VULNERABILITY BLOCKER/CRITICAL ou novo CODE_SMELL MAJOR no new code: REPROVADO. Separar divida historica.
    - Achado CRITICAL: REPROVADO; MEDIUM ou item obrigatorio pendente: NECESSITA AJUSTES; somente LOW nao bloqueante ou nenhum achado, com todos os gates atendidos: APROVADO.
    - Salvar data/{slug}/out/{ISSUE}/code-review.md mesmo quando a analise estiver bloqueada. Sem arquivo, nao declarar entrega concluida.
    """;

  private static void SetInstruction(BsonArray instructions, string category, string content, int order)
  {
    var matches = instructions.OfType<BsonDocument>().Where(i => i.GetValue("category", string.Empty) == category).ToList();
    if (matches.Count == 0) instructions.Add(new BsonDocument { { "_id", Id() }, { "category", category },
      { "content", content }, { "order", order }, { "projectId", BsonNull.Value } });
    else foreach (var instruction in matches) instruction["content"] = content;
  }

  private static async Task UpdateReportTemplate(IMongoDatabase db, string content, DateTime now)
  {
    var templates = db.GetCollection<BsonDocument>("prompt_templates");
    var current = await templates.Find(new BsonDocument("name", ReportTemplateName)).FirstOrDefaultAsync();
    if (current is not null && current.GetValue("content", string.Empty).AsString == content) return;
    var version = current is null ? "v1" : M027_LeanTechnicalRefinement.NextTemplateVersion(current.GetValue("version", BsonNull.Value));
    await templates.UpdateOneAsync(new BsonDocument("name", ReportTemplateName), Builders<BsonDocument>.Update
      .Set("content", content).Set("version", version).Set("updatedAt", now).Set("isActive", true)
      .SetOnInsert("_id", Id()).SetOnInsert("name", ReportTemplateName).SetOnInsert("displayName", "Code review frontend e backend")
      .SetOnInsert("description", "Checklist por criterio de aceite e cinco verificacoes obrigatorias pelo diff do PR.")
      .SetOnInsert("tooltip", string.Empty).SetOnInsert("groupBy", "file-template").SetOnInsert("projectId", BsonNull.Value)
      .SetOnInsert("createdBy", new BsonBinaryData(SystemUser, GuidRepresentation.CSharpLegacy)).SetOnInsert("createdAt", now),
      new UpdateOptions { IsUpsert = true });
  }

  private static BsonBinaryData Id() => new(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Restaure explicitamente o catalogo anterior; pareceres e historico devem ser preservados.");
}
