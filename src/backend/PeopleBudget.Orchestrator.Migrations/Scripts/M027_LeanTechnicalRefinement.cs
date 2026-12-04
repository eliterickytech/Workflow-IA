using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Refinamento tecnico enxuto, resumo no tracker e plano de testes DEV com dado real.
///
/// O template do refinamento tecnico pedia 15 secoes (visao macro, fluxos, estrategia de dados,
/// i18n, observabilidade, roadmap, plano por camada...) e os documentos saiam com 15 a 45 KB,
/// repetindo o refinamento de negocio que ja chega pronto. O novo template pede o que o
/// desenvolvedor usa: resumo, onde alterar (subprojeto, arquivo, classe, metodo), passo a passo
/// das tasks e o plano de testes DEV com dados reais do banco DEV (usuario, empresa, ciclo,
/// simulacao, menu), objetivo e resultado esperado. No Assistente de Especificacao o pacote SDD
/// ganha o <c>tracker.md</c>, o unico documento que vai para o tracker.
///
/// Atualiza, sempre comparando antes de gravar (idempotente):
/// <list type="bullet">
/// <item>os templates de arquivo em <c>prompt_templates</c> (o do resultado do Systems Architect e
/// os tres do modo tecnico do Assistente), subindo a versao de cada um que mudar;</item>
/// <item>o agente <c>SystemsArchitect</c>: descricao, palavras de busca, secoes da instrucao,
/// guardrails, formato de saida e reuso do SDD, copiados do <c>Seed/agents.json</c>, com a
/// versao do agente subindo um patch quando algo muda;</item>
/// <item>no projeto <c>hr-peoplebudget</c>, o bloco de instrucao que diz onde esta cada dado do
/// plano de testes no banco DEV e qual tool o le;</item>
/// <item>os espelhos em <c>catalog_files</c> (instrucao, guardrails e agente do Systems
/// Architect), para o arquivo em disco nao contradizer o banco.</item>
/// </list>
/// Banco novo: a M002 ja carrega o seed atualizado; os templates de arquivo entram pela carga
/// inicial da Sincronizacao do Ambiente a partir de <c>.ai/_shared/templates</c>.
/// </summary>
public class M027_LeanTechnicalRefinement : IMigration
{
  public string Version => "1.26.0";
  public string Name => "Refinamento tecnico enxuto: onde alterar, tasks e plano de testes DEV; tracker so com o resumo";

  private const string AgentName = "SystemsArchitect";
  private const string ProjectSlug = "hr-peoplebudget";
  private const string DevTestPlanCategory = "plano-testes-dev";
  private const int DevTestPlanOrder = 95;

  private static readonly Guid DevTestPlanInstructionId = new("6f1d2c3b-4a5e-4f60-9b7a-27c0e5d1a027");

  private static readonly (string Name, string Resource)[] FileTemplates =
  [
    ("_shared/templates/agents/result/systems-architect.technical-refinement.md",
      "file-template:agents/result/systems-architect.technical-refinement.md"),
    ("_shared/templates/spec-assistant/prompt/tecnico.md", "file-template:spec-assistant/prompt/tecnico.md"),
    ("_shared/templates/spec-assistant/result/tecnico.md", "file-template:spec-assistant/result/tecnico.md"),
    ("_shared/templates/spec-assistant/continuation/tecnico.md", "file-template:spec-assistant/continuation/tecnico.md"),
  ];

  private static readonly string[] SectionKeys = ["objetivo", "ferramentas", "tarefa", "saida", "criterios"];

  private static readonly string[] InstructionCategories =
    ["guardrails", "output-format:systems-architect.technical-refinement", "sdd-reuse"];

  private const string InstructionsMirror = "_shared/instructions/systems-architect.instructions.md";
  private const string GuardrailsMirror = "_shared/guardrails/systems-architect.guardrails.md";
  private const string AgentMirror = "_shared/agents/systems-architect.agent.md";

  /// <summary>
  /// O que e do hr-peoplebudget no plano de testes: a tool, o tenant DEV e onde cada dado mora.
  /// Fica no projeto, nao no template compartilhado: outro produto tem outro banco.
  /// </summary>
  internal const string DevTestPlanContent = """
    Plano de testes DEV no hr-peoplebudget: todo dado vem de consulta, nunca de suposicao.

    - Tool: as `product_db_*` do servidor MCP `orchestrator` (na CLI aparecem como
      `mcp__peoplebudget__orchestrator__product_db_find`, `..._count`, `..._aggregate` e
      `..._list_collections`). Somente leitura, cluster de desenvolvimento, tenant
      `tenant0159a3f6aec1457ca9700341d88ce49a` (o unico liberado). Filtre `{"Active": true}`.
    - Onde esta cada dado:
      - usuario e perfil: `Person` (`PortalUser.UserId` e o login; `PortalUser.ProfileAccessId`),
        `AccessProfile` (`ListAllowedMenus`) e `PermissionDataAccess` (grupos e empresas que o
        usuario enxerga);
      - empresa: `CompanyGroup`, `Employer` e `Establishment`;
      - ciclo: `BudgetCycle` (tipo e status);
      - simulacao: `SimulationManagement` (cenario gerencial) e `SimulationPlanning` (planejamento).
      Catalogo completo em `docs/peoplebudget/database/` do hr-workflow-ai.
    - Menu: nao esta no banco. O caminho sai de
      `hr-peoplebudget-ui/src/app/shared/settings/menu.settings.ts` (`MENU_ITEMS`, com os rotulos
      de i18n) e de `app.routes.ts`; o perfil do usuario precisa ter o menu em
      `AccessProfile.ListAllowedMenus` (enum `EProfileMenus` da library).
    - Os dados tem de fechar entre si: o usuario enxerga a empresa (`PermissionDataAccess`), o
      ciclo e do grupo da empresa e a simulacao e do ciclo. Confira com `product_db_count` /
      `product_db_find` antes de citar, e registre a consulta na coluna "Como foi confirmado".
    - Sem a tool nesta execucao, diga isso no plano e marque cada dado como
      `[DADO DEV NAO LOCALIZADO: tool de leitura do banco indisponivel]`.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;

    await UpdateFileTemplatesAsync(db.GetCollection<BsonDocument>("prompt_templates"), now);

    var seedAgent = SeedResources.ReadArray("agents.json").OfType<BsonDocument>()
      .First(agent => agent["name"].AsString == AgentName);
    var agents = db.GetCollection<BsonDocument>("agents");
    var agentFilter = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("name", AgentName),
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value));
    var agent = await agents.Find(agentFilter).FirstOrDefaultAsync();
    if (agent is null)
    {
      Console.WriteLine($"  [SKIP] agente '{AgentName}' compartilhado ausente (rode a M002).");
      return;
    }

    var changed = UpdateAgentTexts(agent, seedAgent);
    changed |= await AddDevTestPlanInstructionAsync(db, agent);
    if (changed)
    {
      BumpPatch(agent);
      agent["updatedAt"] = now;
      await agents.ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", agent["_id"]), agent);
      Console.WriteLine($"  [OK] agente '{AgentName}' atualizado.");
    }
    else
    {
      Console.WriteLine($"  [SKIP] agente '{AgentName}' ja esta com o texto novo.");
    }

    await UpdateMirrorsAsync(db.GetCollection<BsonDocument>("catalog_files"), seedAgent, now);
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    var pulled = await agents.UpdateManyAsync(
      Builders<BsonDocument>.Filter.Eq("name", AgentName),
      Builders<BsonDocument>.Update.PullFilter<BsonDocument>("instructions",
        Builders<BsonDocument>.Filter.Eq("_id", new BsonBinaryData(DevTestPlanInstructionId, GuidRepresentation.CSharpLegacy))));
    Console.WriteLine(pulled.ModifiedCount == 0
      ? "  [SKIP] bloco do plano de testes DEV ausente."
      : "  [OK] bloco do plano de testes DEV removido.");
    Console.WriteLine("  [SKIP] o texto anterior dos templates e do agente nao e restaurado; ele vive no historico do git.");
  }

  private static async Task UpdateFileTemplatesAsync(IMongoCollection<BsonDocument> templates, DateTime now)
  {
    foreach (var (name, resource) in FileTemplates)
    {
      var content = SeedResources.ReadResourceText(resource);
      var filter = Builders<BsonDocument>.Filter.Eq("name", name);
      var current = await templates.Find(filter).FirstOrDefaultAsync();
      if (current is null)
      {
        Console.WriteLine($"  [SKIP] template '{name}' ausente; a carga inicial da Sincronizacao do Ambiente o importa do disco.");
        continue;
      }

      if (SameText(current.GetValue("content", BsonString.Empty).ToString(), content))
      {
        Console.WriteLine($"  [SKIP] template '{name}' ja esta atualizado.");
        continue;
      }

      var version = NextTemplateVersion(current.GetValue("version", BsonNull.Value));
      await templates.UpdateOneAsync(filter, Builders<BsonDocument>.Update
        .Set("content", content)
        .Set("version", version)
        .Set("updatedAt", now));
      Console.WriteLine($"  [OK] template '{name}' atualizado ({version}).");
    }
  }

  /// <summary>Copia do seed os textos do agente compartilhado. Devolve se algo mudou.</summary>
  private static bool UpdateAgentTexts(BsonDocument agent, BsonDocument seed)
  {
    var changed = false;

    foreach (var field in new[] { "description", "searchKeywords" })
      changed |= SetIfDifferent(agent, field, seed[field].AsString);

    if (agent.GetValue("sectionData", BsonNull.Value) is BsonDocument sections)
    {
      var seedSections = seed["sectionData"].AsBsonDocument;
      foreach (var key in SectionKeys)
        changed |= SetIfDifferent(sections, key, seedSections[key].AsString);
    }

    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
    var seedInstructions = seed["instructions"].AsBsonArray.OfType<BsonDocument>().ToList();
    foreach (var category in InstructionCategories)
    {
      var source = seedInstructions.First(i => i["category"].AsString == category)["content"].AsString;
      var target = instructions.FirstOrDefault(i =>
        i.TryGetValue("category", out var value) && value.IsString && value.AsString == category && IsShared(i));
      if (target is null)
      {
        Console.WriteLine($"  [SKIP] bloco '{category}' ausente no agente; nao e recriado aqui.");
        continue;
      }
      changed |= SetIfDifferent(target, "content", source);
    }

    return changed;
  }

  /// <summary>Acrescenta (ou atualiza) o bloco do plano de testes DEV no projeto hr-peoplebudget.</summary>
  private static async Task<bool> AddDevTestPlanInstructionAsync(IMongoDatabase db, BsonDocument agent)
  {
    var project = await db.GetCollection<BsonDocument>("projects")
      .Find(Builders<BsonDocument>.Filter.Eq("slug", ProjectSlug)).FirstOrDefaultAsync();
    if (project is null)
    {
      Console.WriteLine($"  [SKIP] projeto '{ProjectSlug}' nao existe neste banco; bloco do plano de testes DEV nao criado.");
      return false;
    }

    var id = new BsonBinaryData(DevTestPlanInstructionId, GuidRepresentation.CSharpLegacy);
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
    var existing = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("_id", BsonNull.Value).Equals(id));
    var content = Lf(DevTestPlanContent);
    if (existing is not null)
      return SetIfDifferent(existing, "content", content);

    instructions.Add(new BsonDocument
    {
      { "_id", id },
      { "agentId", BsonNull.Value },
      { "category", DevTestPlanCategory },
      { "content", content },
      { "order", DevTestPlanOrder },
      { "projectId", project["_id"] },
      { "provenance", BsonNull.Value },
    });
    agent["instructions"] = instructions;
    Console.WriteLine($"  [OK] bloco '{DevTestPlanCategory}' criado no projeto {ProjectSlug}.");
    return true;
  }

  /// <summary>Reescreve os espelhos em disco (catalog_files) para nao contradizerem o agente.</summary>
  private static async Task UpdateMirrorsAsync(IMongoCollection<BsonDocument> files, BsonDocument seed, DateTime now)
  {
    var sections = seed["sectionData"].AsBsonDocument;
    var guardrails = seed["instructions"].AsBsonArray.OfType<BsonDocument>()
      .First(i => i["category"].AsString == "guardrails")["content"].AsString;

    await RewriteMirrorAsync(files, InstructionsMirror, now, text =>
    {
      foreach (var key in SectionKeys)
        text = ReplaceSection(text, key, sections[key].AsString);
      return ReplaceSection(text, "busca", seed["searchKeywords"].AsString);
    });

    await RewriteMirrorAsync(files, GuardrailsMirror, now, text =>
    {
      var start = text.IndexOf("# Guardrails - Systems Architect", StringComparison.Ordinal);
      return start < 0 ? text : text[..start] + Lf(guardrails).TrimEnd() + "\n";
    });

    await RewriteMirrorAsync(files, AgentMirror, now, text => Regex.Replace(
      text, "(?m)^description: \".*\"$",
      "description: \"" + seed["description"].AsString.Replace("\"", "\\\"") + "\"",
      RegexOptions.None, TimeSpan.FromSeconds(1)));
  }

  private static async Task RewriteMirrorAsync(
    IMongoCollection<BsonDocument> files, string name, DateTime now, Func<string, string> rewrite)
  {
    var filter = Builders<BsonDocument>.Filter.Eq("name", name);
    var mirror = await files.Find(filter).FirstOrDefaultAsync();
    if (mirror is null || !mirror.TryGetValue("content", out var value) || !value.IsString)
    {
      Console.WriteLine($"  [SKIP] espelho '{name}' ausente.");
      return;
    }

    var current = Lf(value.AsString);
    var updated = rewrite(current);
    if (current == updated)
    {
      Console.WriteLine($"  [SKIP] espelho '{name}' ja esta atualizado.");
      return;
    }

    await files.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set("content", updated).Set("updatedAt", now));
    Console.WriteLine($"  [OK] espelho '{name}' atualizado.");
  }

  /// <summary>Troca o corpo de uma secao <c>#chave</c> do espelho da instrucao (ate a proxima
  /// secao <c>#outra</c>). Sem a secao, devolve o texto como esta.</summary>
  internal static string ReplaceSection(string text, string key, string body)
  {
    var pattern = $@"(?ms)^#{Regex.Escape(key)}\n.*?(?=\n\n#[a-z]+\n|\n*\z)";
    return Regex.Replace(text, pattern, _ => $"#{key}\n{Lf(body).TrimEnd()}", RegexOptions.None, TimeSpan.FromSeconds(1));
  }

  /// <summary>Versao do template de arquivo: <c>vN</c> vira <c>vN+1</c>; semver sobe o patch;
  /// vazio vira <c>v2</c> (o primeiro texto era a v1).</summary>
  internal static string NextTemplateVersion(BsonValue current)
  {
    var text = current.IsString ? current.AsString.Trim() : string.Empty;
    var plain = Regex.Match(text, @"^v(\d+)$", RegexOptions.IgnoreCase);
    if (plain.Success)
      return $"v{int.Parse(plain.Groups[1].Value) + 1}";

    var semver = Regex.Match(text, @"^(v?)(\d+)\.(\d+)\.(\d+)$", RegexOptions.IgnoreCase);
    if (semver.Success)
      return $"{semver.Groups[1].Value}{semver.Groups[2].Value}.{semver.Groups[3].Value}.{int.Parse(semver.Groups[4].Value) + 1}";

    return "v2";
  }

  private static void BumpPatch(BsonDocument agent)
  {
    if (agent.GetValue("version", BsonNull.Value) is BsonDocument version && version.Contains("patch"))
      version["patch"] = version["patch"].ToInt32() + 1;
  }

  private static bool SetIfDifferent(BsonDocument document, string field, string value)
  {
    if (document.TryGetValue(field, out var current) && current.IsString && SameText(current.AsString, value))
      return false;

    document[field] = value;
    return true;
  }

  private static bool IsShared(BsonDocument instruction)
    => !instruction.TryGetValue("projectId", out var project) || project.IsBsonNull;

  private static bool SameText(string left, string right) => Lf(left).TrimEnd() == Lf(right).TrimEnd();

  private static string Lf(string text) => text.Replace("\r\n", "\n");
}
