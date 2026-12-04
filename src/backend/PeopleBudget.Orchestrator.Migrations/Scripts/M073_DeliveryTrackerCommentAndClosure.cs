using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Depois do PR, a entrega so termina com o comentario na ISSUE (resumo, evidencias e o link de
/// cada PR) e a atividade concluida no Portal. Vale para o harness (gate de entrega do ma-hooks) e
/// para o Portal (MAF, que comenta no fim do workflow quando o agente nao comentou).
///
/// <list type="bullet">
/// <item><c>ciclo-jira</c> do <c>ExpertDeveloper</c> e do <c>FrontendSpecialist</c> (inclusive copias
/// por projeto): ganha o passo obrigatorio pos-PR. O passo e acrescentado ao texto atual, para nao
/// perder edicao feita no Portal; sem a instrucao, ela e criada com o texto da M068 mais o passo.</item>
/// <item>Criterios dos mesmos agentes (<c>sectionData.criterios</c>): ganham a linha do comentario e do
/// fechamento.</item>
/// <item><c>papel-subagente</c> do <c>DevopsEngineer</c>: devolve as URLs dos PRs num bloco que o chamador
/// cita no comentario.</item>
/// <item>Skill <c>git-pr-open</c>: conteudo da semente, com a Etapa 7 (comentario e fechamento).</item>
/// <item>Textos novos do gate de entrega (<c>delivery_coverage_gate</c>), no formato da M069.</item>
/// </list>
///
/// Idempotente: so acrescenta o que falta; a skill e regravada com o mesmo conteudo.
/// </summary>
public sealed class M073_DeliveryTrackerCommentAndClosure : IMigration
{
  public string Version => "1.72.0";
  public string Name => "Entrega: comentario no tracker com os PRs e fechamento da atividade";

  private static readonly string[] Implementers = ["ExpertDeveloper", "FrontendSpecialist"];
  private const string Devops = "DevopsEngineer";
  private const string DevopsCategory = "papel-subagente";
  private const string Skill = "git-pr-open";

  /// <summary>Templates novos do gate de entrega.</summary>
  public static readonly string[] TemplateKeys =
  [
    "tracker-comment-pending", "tracker-detail-none", "tracker-detail-partial", "tracker-unverifiable", "close-activity",
  ];

  /// <summary>Passo pos-PR acrescentado a <c>ciclo-jira</c>.</summary>
  public const string PostPullRequestStep = """
    7. OBRIGATORIO depois do PR: comente na ISSUE com `jira_create_comment` (ou `jira_update_comment`
       no seu comentario de entrega, sem duplicar) o resumo do que foi feito, as evidencias (build,
       testes, revisoes) e o link de cada PR devolvido pelo DevopsEngineer, um por linha. O gate de
       entrega do harness confere: comentario escrito depois da abertura do PR, com a URL de cada PR
       e pelo menos 200 caracteres de resumo alem das URLs. Em seguida conclua a atividade no Portal:
       no harness, `ma-hooks track_activity end-activity --issue {ISSUE} --status completed` (ou
       `workflow_api_complete_execution`); pelo Portal (MAF), o fluxo conclui a execucao ao fim do
       workflow e comenta na ISSUE os PRs do campo `prs` se o comentario ainda nao existir.
    """;

  /// <summary>Retorno do Devops como subagente, acrescentado a <c>papel-subagente</c>.</summary>
  public const string DevopsReturnBlock = """
    Ao abrir PR como subagente, termine a resposta com o bloco abaixo, uma linha por repositorio, com
    a URL real devolvida pelo provedor (nunca deduzida). Quem chamou cita essas URLs no comentario de
    entrega da ISSUE e no campo `prs`, e conclui a atividade; voce nao comenta nem encerra por ele.

    PRS:
      - <repositorio>: <status aberto|bloqueado> <url do PR ou motivo>
    """;

  /// <summary>Linha acrescentada aos criterios dos implementadores.</summary>
  public const string CriteriaLine = "- [ ] Comentario de entrega na ISSUE com resumo, evidencias e o link de cada PR (prs), e atividade concluida no Portal";

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;
    await SeedTemplatesAsync(db.GetCollection<BsonDocument>("prompt_templates"), now);

    var agents = db.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(Builders<BsonDocument>.Filter.In("name", Implementers)).ToListAsync())
    {
      var agent = original.DeepClone().AsBsonDocument;
      AppendToInstruction(agent, M068_ImplementersJiraCycle.Category, PostPullRequestStep, M068_ImplementersJiraCycle.Instruction,
        "subagente-devops");
      var criteria = AppendCriteria(agent);
      await SaveAsync(agents, original, agent, criteria, now);
    }

    foreach (var original in await agents.Find(Builders<BsonDocument>.Filter.Eq("name", Devops)).ToListAsync())
    {
      var agent = original.DeepClone().AsBsonDocument;
      AppendToInstruction(agent, DevopsCategory, DevopsReturnBlock, null, null);
      await SaveAsync(agents, original, agent, false, now);
    }

    await UpdateSkillAsync(db.GetCollection<BsonDocument>("skills"), now);
  }

  private static async Task SaveAsync(
    IMongoCollection<BsonDocument> agents, BsonDocument original, BsonDocument agent, bool criteria, DateTime now)
  {
    if (agent.Equals(original))
    {
      Console.WriteLine($"  [SKIP] {agent["name"]}: ja atualizado.");
      return;
    }

    var update = Builders<BsonDocument>.Update.Set("instructions", agent["instructions"]).Set("updatedAt", now);
    if (criteria) update = update.Set("sectionData", agent["sectionData"]);
    await agents.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", original["_id"]), update);
    Console.WriteLine($"  [OK] {agent["name"]}: comentario no tracker e fechamento da atividade.");
  }

  /// <summary>Acrescenta o bloco a instrucao da categoria quando ainda nao esta la. Sem a
  /// instrucao, cria com <paramref name="baseText"/> (ou so o bloco) logo apos <paramref name="after"/>.</summary>
  private static void AppendToInstruction(BsonDocument agent, string category, string block, string? baseText, string? after)
  {
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
    var existing = instructions.FirstOrDefault(i => i.GetValue("category", BsonNull.Value) == category);
    if (existing is not null)
    {
      var content = existing.GetValue("content", string.Empty).AsString;
      if (content.Contains(FirstLine(block), StringComparison.Ordinal)) return;
      existing["content"] = content.TrimEnd() + "\n" + block;
    }
    else
    {
      var anchor = after is null ? null : instructions.FirstOrDefault(i => i.GetValue("category", BsonNull.Value) == after);
      var order = anchor?.GetValue("order", BsonNull.Value) is { IsNumeric: true } value ? value.ToInt32() + 1 : 96;
      var instruction = new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "agentId", agent["_id"] },
        { "category", category },
        { "content", baseText is null ? block : baseText.TrimEnd() + "\n" + block },
        { "order", order },
        { "projectId", BsonNull.Value },
        { "provenance", BsonNull.Value },
      };
      instructions.Insert(anchor is null ? instructions.Count : instructions.IndexOf(anchor) + 1, instruction);
    }

    agent["instructions"] = new BsonArray(instructions);
  }

  /// <summary>Linha nova nos criterios, quando ha criterios em texto e ela ainda falta.</summary>
  private static bool AppendCriteria(BsonDocument agent)
  {
    if (agent.GetValue("sectionData", BsonNull.Value) is not BsonDocument sections
        || sections.GetValue("criterios", BsonNull.Value) is not BsonString criterios
        || criterios.Value.Contains(CriteriaLine, StringComparison.Ordinal))
      return false;

    sections["criterios"] = criterios.Value.TrimEnd() + "\n" + CriteriaLine;
    return true;
  }

  private static string FirstLine(string block) => block.Split('\n')[0].Trim();

  private static async Task UpdateSkillAsync(IMongoCollection<BsonDocument> skills, DateTime now)
  {
    var content = SeedResources.ReadResourceText($"skill-content:{Skill}.SKILL.txt");
    var filter = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("name", Skill),
      Builders<BsonDocument>.Filter.Ne("content", content));
    var result = await skills.UpdateManyAsync(filter,
      Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", now));
    Console.WriteLine(result.ModifiedCount > 0
      ? $"  [OK] skill '{Skill}': comentario no tracker e fechamento obrigatorios ({result.ModifiedCount})."
      : $"  [SKIP] skill '{Skill}' ja atualizada ou nao cadastrada.");
  }

  private static async Task SeedTemplatesAsync(IMongoCollection<BsonDocument> templates, DateTime now)
  {
    foreach (var key in TemplateKeys)
    {
      var name = M069_DeliveryCoverageGateTemplates.TemplateName(key);
      if (await templates.Find(Builders<BsonDocument>.Filter.Eq("name", name)).AnyAsync())
      {
        Console.WriteLine($"  [SKIP] '{name}' ja existe.");
        continue;
      }

      await templates.InsertOneAsync(new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "name", name },
        { "displayName", name },
        { "content", SeedResources.ReadResourceText($"hook-template:{M069_DeliveryCoverageGateTemplates.Hook}/{key}.md") },
        { "version", "v1" },
        { "description", $"Mensagem '{key}' do comentario no tracker e do fechamento no gate de entrega (hook {M069_DeliveryCoverageGateTemplates.Hook} e track_activity end-activity)." },
        { "groupBy", "file-template" },
        { "tooltip", "" },
        { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
        { "updatedBy", BsonNull.Value },
        { "isActive", true },
        { "projectId", BsonNull.Value },
        { "createdAt", now },
        { "updatedAt", now },
        { "provenance", BsonNull.Value },
      });
      Console.WriteLine($"  [OK] '{name}' inserido.");
    }
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var names = TemplateKeys.Select(M069_DeliveryCoverageGateTemplates.TemplateName).ToList();
    var result = await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .DeleteManyAsync(Builders<BsonDocument>.Filter.In("name", names));
    Console.WriteLine($"  [OK] {result.DeletedCount} template(s) do comentario no tracker removido(s). Instrucoes e skill: ajuste pelo Portal.");
  }
}
