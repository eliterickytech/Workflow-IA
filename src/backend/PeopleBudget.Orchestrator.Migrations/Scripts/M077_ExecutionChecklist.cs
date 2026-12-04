using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Checklist obrigatorio da execucao, exibido na linha do tempo da atividade: branch da base certa,
/// um item por criterio de aceite da ISSUE (ou os passos do agente quando nao ha criterios), PR com o
/// template e resumo na ISSUE com o link do PR. A atividade so conclui com tudo marcado.
///
/// <list type="bullet">
/// <item>Tools <c>checklist_get</c>, <c>checklist_set_steps</c> e <c>checklist_check</c> (MCP nativo do
/// orquestrador): cadastro em <c>tools</c>, no catalogo do servidor <c>orchestrator</c> e atribuidas ao
/// <c>ExpertDeveloper</c> e ao <c>FrontendSpecialist</c> (inclusive copias por projeto).</item>
/// <item>Instrucao <c>checklist-obrigatorio</c> dos mesmos agentes, logo apos a <c>ciclo-jira</c>: ler no
/// inicio, registrar passos sem criterios e marcar cada item com evidencia. Existindo, o texto so e
/// acrescentado quando ainda falta, para nao perder edicao feita no Portal.</item>
/// <item>Criterios dos mesmos agentes (<c>sectionData.criterios</c>): linha do checklist completo.</item>
/// <item>Textos novos do gate de entrega (<c>delivery_coverage_gate</c>): checklist pendente e nao
/// verificavel, no formato da M069.</item>
/// </list>
///
/// A colecao <c>execution_checklists</c> usa o id da execucao como <c>_id</c>: nao precisa de indice.
/// Idempotente.
/// </summary>
public sealed class M077_ExecutionChecklist : IMigration
{
  public string Version => "1.76.0";
  public string Name => "Checklist obrigatorio da execucao: tools, instrucao dos implementadores e gate de entrega";

  /// <summary>Categoria da instrucao nova.</summary>
  public const string Category = "checklist-obrigatorio";

  private static readonly string[] Implementers = ["ExpertDeveloper", "FrontendSpecialist"];
  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  /// <summary>Tools do checklist e o texto de cada uma no catalogo.</summary>
  public static readonly (string Name, string Description)[] Tools =
  [
    ("checklist_get", "Le o checklist obrigatorio da execucao (branch, criterios de aceite ou passos, PR e comentario na ISSUE)."),
    ("checklist_set_steps", "Registra os passos de desenvolvimento do agente quando a ISSUE nao tem criterios de aceite."),
    ("checklist_check", "Marca um item do checklist da execucao com evidencia curta."),
  ];

  /// <summary>Templates novos do gate de entrega.</summary>
  public static readonly string[] TemplateKeys = ["checklist-pending", "checklist-unverifiable"];

  /// <summary>Instrucao dos implementadores.</summary>
  public const string Instruction = """
    Checklist obrigatorio da execucao (aparece na linha do tempo da atividade no Portal).

    1. No INICIO, leia com `checklist_get` (executionId). Itens: `branch` (fixo), um `ac-N` por
       criterio de aceite da ISSUE, `pull-request` (fixo) e `tracker-comment` (fixo).
    2. Se aparecer o item `steps-pending` (ISSUE sem criterios de aceite), registre ANTES de implementar
       os passos de desenvolvimento com `checklist_set_steps` (executionId, steps): passos curtos,
       verificaveis e na ordem em que vai fazer.
    3. Ao concluir cada item, marque com `checklist_check` (executionId, itemId, evidencia curta):
       branch e base de origem; arquivo, commit e teste de cada criterio ou passo; URL do PR; id do
       comentario de entrega na ISSUE. O sistema tambem marca os itens fixos quando verifica a
       evidencia (gate de entrega do harness, fim do workflow no Portal): confira com `checklist_get`.
    4. A atividade NAO conclui com item pendente: `ma-hooks track_activity end-activity` e
       `workflow_api_complete_execution` recusam e devolvem o que falta. Nunca marque item que nao fez.
    """;

  /// <summary>Linha acrescentada aos criterios dos implementadores.</summary>
  public const string CriteriaLine = "- [ ] Checklist da execucao completo (checklist_get): branch, criterios de aceite ou passos, PR e comentario na ISSUE marcados com evidencia";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;
    await SeedTemplatesAsync(db.GetCollection<BsonDocument>("prompt_templates"), now);

    var tools = db.GetCollection<BsonDocument>("tools");
    foreach (var (name, description) in Tools)
    {
      await tools.UpdateOneAsync(new BsonDocument("name", name), Builders<BsonDocument>.Update
        .SetOnInsert("_id", Id()).SetOnInsert("name", name).SetOnInsert("displayName", name)
        .SetOnInsert("content", description).SetOnInsert("whenToUse", string.Empty).SetOnInsert("example", string.Empty)
        .SetOnInsert("createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy))
        .SetOnInsert("projectId", BsonNull.Value).SetOnInsert("createdAt", now).SetOnInsert("isActive", true),
        new UpdateOptions { IsUpsert = true });
    }
    var toolDocs = await tools.Find(Builders<BsonDocument>.Filter.In("name", Tools.Select(t => t.Name))).ToListAsync();

    var servers = db.GetCollection<BsonDocument>("mcp_servers");
    foreach (var server in await servers.Find(new BsonDocument("name", "orchestrator")).ToListAsync())
    {
      var entries = server.GetValue("tools", new BsonArray()).AsBsonArray;
      var added = 0;
      foreach (var (name, description) in Tools)
      {
        if (entries.OfType<BsonDocument>().Any(t => t.GetValue("name", string.Empty) == name)) continue;
        entries.Add(new BsonDocument { { "_id", Id() }, { "mcpServerId", server["_id"] },
          { "name", name }, { "description", description }, { "isEnabled", true }, { "requires", new BsonArray() } });
        added++;
      }
      if (added == 0) continue;
      await servers.UpdateOneAsync(new BsonDocument("_id", server["_id"]),
        Builders<BsonDocument>.Update.Set("tools", entries).Set("updatedAt", now));
      Console.WriteLine($"  [OK] servidor orchestrator: {added} tool(s) do checklist no catalogo.");
    }

    var agents = db.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(Builders<BsonDocument>.Filter.In("name", Implementers)).ToListAsync())
    {
      var agent = original.DeepClone().AsBsonDocument;
      AssignTools(agent, toolDocs, now);
      AppendInstruction(agent);
      AppendCriteria(agent);
      if (agent.Equals(original))
      {
        Console.WriteLine($"  [SKIP] {agent["name"]}: checklist ja configurado.");
        continue;
      }

      await agents.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", original["_id"]), Builders<BsonDocument>.Update
        .Set("tools", agent["tools"]).Set("instructions", agent["instructions"])
        .Set("sectionData", agent.GetValue("sectionData", BsonNull.Value)).Set("updatedAt", now));
      Console.WriteLine($"  [OK] {agent["name"]}: tools, instrucao e criterio do checklist.");
    }
  }

  private static void AssignTools(BsonDocument agent, IEnumerable<BsonDocument> tools, DateTime now)
  {
    var assigned = agent.GetValue("tools", new BsonArray()).AsBsonArray;
    foreach (var tool in tools)
    {
      if (assigned.OfType<BsonDocument>().Any(a => a.GetValue("toolId", BsonNull.Value) == tool["_id"])) continue;
      assigned.Add(new BsonDocument
      {
        { "_id", Id() }, { "toolId", tool["_id"] }, { "isActive", true }, { "projectId", BsonNull.Value },
        { "createdAt", now }, { "updatedAt", BsonNull.Value },
      });
    }
    agent["tools"] = assigned;
  }

  /// <summary>Cria a instrucao logo apos a <c>ciclo-jira</c>; existindo sem o texto, acrescenta.</summary>
  private static void AppendInstruction(BsonDocument agent)
  {
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
    var existing = instructions.FirstOrDefault(i => i.GetValue("category", BsonNull.Value) == Category);
    var firstLine = Instruction.Split('\n')[0].Trim();
    if (existing is not null)
    {
      var content = existing.GetValue("content", string.Empty).AsString;
      if (content.Contains(firstLine, StringComparison.Ordinal)) return;
      existing["content"] = content.TrimEnd() + "\n" + Instruction;
    }
    else
    {
      var anchor = instructions.FirstOrDefault(i => i.GetValue("category", BsonNull.Value) == M068_ImplementersJiraCycle.Category);
      var order = anchor?.GetValue("order", BsonNull.Value) is { IsNumeric: true } value ? value.ToInt32() + 1 : 97;
      var instruction = new BsonDocument
      {
        { "_id", Id() },
        { "agentId", agent["_id"] },
        { "category", Category },
        { "content", Instruction },
        { "order", order },
        { "projectId", BsonNull.Value },
        { "provenance", BsonNull.Value },
      };
      instructions.Insert(anchor is null ? instructions.Count : instructions.IndexOf(anchor) + 1, instruction);
    }
    agent["instructions"] = new BsonArray(instructions);
  }

  private static void AppendCriteria(BsonDocument agent)
  {
    if (agent.GetValue("sectionData", BsonNull.Value) is not BsonDocument sections
        || sections.GetValue("criterios", BsonNull.Value) is not BsonString criterios
        || criterios.Value.Contains(CriteriaLine, StringComparison.Ordinal))
      return;
    sections["criterios"] = criterios.Value.TrimEnd() + "\n" + CriteriaLine;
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
        { "_id", Id() },
        { "name", name },
        { "displayName", name },
        { "content", SeedResources.ReadResourceText($"hook-template:{M069_DeliveryCoverageGateTemplates.Hook}/{key}.md") },
        { "version", "v1" },
        { "description", $"Mensagem '{key}' do checklist obrigatorio da execucao no gate de entrega (hook {M069_DeliveryCoverageGateTemplates.Hook} e track_activity end-activity)." },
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

  private static BsonBinaryData Id() => new(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var names = TemplateKeys.Select(M069_DeliveryCoverageGateTemplates.TemplateName).ToList();
    var result = await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .DeleteManyAsync(Builders<BsonDocument>.Filter.In("name", names));
    Console.WriteLine($"  [OK] {result.DeletedCount} template(s) do checklist removido(s). Tools e instrucoes: ajuste pelo Portal.");
  }
}
