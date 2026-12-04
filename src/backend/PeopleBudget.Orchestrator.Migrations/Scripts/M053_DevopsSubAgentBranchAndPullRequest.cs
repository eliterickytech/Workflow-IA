using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Branch e Pull Request centralizados no agente Devops, chamado como subagente pelo Backend e
/// pelo Frontend (tool <c>subagente_devops</c>, ver <c>SubAgentInvoker</c>).
///
/// <list type="bullet">
/// <item><c>git-branch-setup</c>: classifica a ISSUE pelo tracker (hotfix ou normal); hotfix parte de
/// <c>origin/master</c> ou <c>origin/main</c>, normal da branch de desenvolvimento (<c>targetBranch</c>,
/// <c>develop</c> ou <c>dev</c>). A regra de hotfix de cada tracker fica na skill dele
/// (<c>jira-connector</c>, <c>linear-connector</c>, <c>azure-devops-connector</c>).</item>
/// <item>Uma skill de PR por tipo de repositorio (<c>pr-azure-devops</c>, <c>pr-github</c>,
/// <c>pr-gitlab</c>, <c>pr-bitbucket</c>), cada uma com o <c>requires</c> do repositorio: o agente
/// recebe so a do repositorio configurado no projeto. A <c>git-pr-open</c> fica generica.</item>
/// <item>Os templates de PR (<c>backend-pr-description</c>, <c>frontend-pr-description</c>) deixam de
/// exigir Azure DevOps: template e premissa para qualquer repositorio.</item>
/// <item>Devops recebe as skills e passa a ser subagente do Backend e do Frontend, que deixam de ter
/// as skills de PR; o Arquiteto deixa de criar branch.</item>
/// </list>
///
/// Idempotente.
/// </summary>
public class M053_DevopsSubAgentBranchAndPullRequest : IMigration
{
  public string Version => "1.52.0";
  public string Name => "Devops como subagente de branch e PR; skills de PR por repositorio";

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  private const string Devops = "DevopsEngineer";
  private const string Architect = "SystemsArchitect";
  private static readonly string[] Implementers = ["ExpertDeveloper", "FrontendSpecialist"];

  private sealed record NewSkill(string Name, string DisplayName, string Requires);

  private static readonly NewSkill[] PullRequestSkills =
  [
    new("pr-azure-devops", "PR no Azure DevOps", "repository:azuredevops"),
    new("pr-github", "PR no GitHub", "repository:github"),
    new("pr-gitlab", "MR no GitLab", "repository:gitlab"),
    new("pr-bitbucket", "PR no Bitbucket", "repository:bitbucket"),
  ];

  private static readonly string[] Rewritten =
  [
    "git-branch-setup", "git-pr-open", "jira-connector", "linear-connector", "azure-devops-connector",
    "backend-pr-description", "frontend-pr-description",
  ];

  /// <summary>Skills que o Devops passa a ter (as de tracker e de PR so chegam a ele quando o
  /// projeto as enxerga, pelo <c>requires</c>).</summary>
  private static readonly string[] DevopsSkills =
  [
    "git-branch-setup", "git-pr-open", "backend-pr-description", "frontend-pr-description",
    "pr-azure-devops", "pr-github", "pr-gitlab", "pr-bitbucket",
    "jira-connector", "linear-connector", "azure-devops-connector",
  ];

  /// <summary>Saem do Backend e do Frontend: quem abre o PR e o Devops.</summary>
  private static readonly string[] ImplementerSkillsRemoved = ["git-pr-open", "backend-pr-description", "frontend-pr-description"];

  private const string ImplementerInstruction = """
    Branch e Pull Request sao do subagente Devops, pela tool `subagente_devops` (campo `tarefa`).

    1. ANTES de alterar codigo: peca a branch. Ex.: "Criar a branch da ISSUE {ISSUE} nos
       repositorios {lista}." Ele classifica a ISSUE no tracker (hotfix parte de master/main,
       normal de develop/dev) e devolve, por repositorio, a branch e a base. Trabalhe na branch
       criada; se ele devolver pergunta (tipo da ISSUE ambiguo), responda com o que a atividade diz
       ou leve a pergunta adiante.
    2. DEPOIS da implementacao com build e testes verdes: peca o PR. Passe a ISSUE, os
       repositorios, os arquivos tocados (o mesmo que vai em `arquivos_tocados`), o caminho do
       documento tecnico e o resumo da implementacao. Ele faz commit, push, preenche o template de
       PR do repositorio (backend ou frontend, obrigatorio) e abre o PR no repositorio do projeto.
    3. Preencha `entrega_status`, `prs` e `entrega_pendencia` com o que o Devops devolveu. URL de
       PR so a que ele devolveu; se ele devolver bloqueado, repasse o motivo e o link.

    Nao crie branch nem abra PR por conta propria.
    """;

  private const string DevopsInstruction = """
    Voce tambem atua como SUBAGENTE do Backend e do Frontend: a tarefa chega em
    "TAREFA DELEGADA POR <agente>" e voce faz so ela.

    - "Criar branch": skill `git-branch-setup`. Classifique a ISSUE pela secao "Hotfix ou normal"
      da skill do tracker do projeto, crie a branch {ISSUE} em cada repositorio e devolva o bloco
      de resultado (repositorio, status, base_branch, base_sha). Tipo ambiguo: devolva a pergunta,
      nao suponha.
    - "Abrir PR": skill `git-pr-open`. Template backend ou frontend preenchido por completo
      (`backend-pr-description` / `frontend-pr-description`) e PR pela skill de PR do repositorio do
      projeto. Devolva, por repositorio, `aberto` com a URL real ou `bloqueado` com o motivo e,
      quando houver, o link para abrir manualmente.

    Responda de forma objetiva: quem chamou copia o seu resultado para a entrega.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var skills = db.GetCollection<BsonDocument>("skills");
    var agents = db.GetCollection<BsonDocument>("agents");
    var now = DateTime.UtcNow;

    foreach (var name in Rewritten)
    {
      var content = SeedResources.ReadResourceText($"skill-content:{name}.SKILL.txt");
      var update = Builders<BsonDocument>.Update
        .Set("content", content)
        .Set("description", FrontmatterDescription(content, name))
        .Set("updatedAt", now);
      if (name is "backend-pr-description" or "frontend-pr-description")
        update = update.Set("requires", new BsonArray());
      var result = await skills.UpdateManyAsync(Builders<BsonDocument>.Filter.Eq("name", name), update);
      Console.WriteLine(result.MatchedCount > 0 ? $"  [OK] skill '{name}' atualizada." : $"  [SKIP] skill '{name}' nao cadastrada.");
    }

    foreach (var seed in PullRequestSkills)
      await UpsertSkillAsync(skills, seed, now);

    var skillIds = new Dictionary<string, BsonValue>(StringComparer.Ordinal);
    foreach (var doc in await skills.Find(Builders<BsonDocument>.Filter.In("name", DevopsSkills.Concat(ImplementerSkillsRemoved))).ToListAsync())
      skillIds[doc["name"].AsString] = doc["_id"];

    var devops = await agents.Find(Builders<BsonDocument>.Filter.Eq("name", Devops)).FirstOrDefaultAsync();
    if (devops is null)
    {
      Console.WriteLine($"  [SKIP] agente {Devops} nao cadastrado; nada a centralizar.");
      return;
    }

    await AssignSkillsAsync(agents, devops, DevopsSkills.Where(skillIds.ContainsKey).Select(n => skillIds[n]), now);
    await AddInstructionAsync(agents, devops, "papel-subagente", DevopsInstruction, now);
    Console.WriteLine($"  [OK] {Devops}: skills de branch, PR e tracker.");

    var removed = ImplementerSkillsRemoved.Where(skillIds.ContainsKey).Select(n => skillIds[n]).ToList();
    foreach (var name in Implementers)
    {
      foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.Eq("name", name)).ToListAsync())
      {
        var update = Builders<BsonDocument>.Update
          .AddToSet("subAgentIds", devops["_id"])
          .PullFilter("skills", Builders<BsonDocument>.Filter.In("skillId", removed))
          .Set("updatedAt", now);
        await agents.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", agent["_id"]), update);
        await AddInstructionAsync(agents, agent, "subagente-devops", ImplementerInstruction, now);
        Console.WriteLine($"  [OK] {name}: Devops como subagente; skills de PR passaram para ele.");
      }
    }

    if (skillIds.TryGetValue("git-branch-setup", out var branchSkill))
      await RelieveArchitectAsync(agents, branchSkill, now);
  }

  /// <summary>O Arquiteto declara o impacto; a branch passa a ser do Devops.</summary>
  private static async Task RelieveArchitectAsync(IMongoCollection<BsonDocument> agents, BsonValue branchSkill, DateTime now)
  {
    foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.Eq("name", Architect)).ToListAsync())
    {
      var description = agent.GetValue("description", string.Empty).AsString
        .Replace("; declara o impacto por subprojeto e prepara as branches.", "; declara o impacto por subprojeto.");

      var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
      foreach (var instruction in instructions)
      {
        var content = instruction.GetValue("content", string.Empty).AsString;
        instruction["content"] = content
          .Replace("vao executar exatamente nos repositorios que voce declarar, e e voce quem cria as branches\nneles.",
                   "vao executar exatamente nos repositorios que voce declarar, e e neles que o Devops cria as\nbranches.")
          .Replace("vao executar exatamente nos repositorios que voce declarar, e e voce quem cria as branches\r\nneles.",
                   "vao executar exatamente nos repositorios que voce declarar, e e neles que o Devops cria as\r\nbranches.");
      }

      await agents.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", agent["_id"]),
        Builders<BsonDocument>.Update
          .Set("description", description)
          .Set("instructions", new BsonArray(instructions))
          .PullFilter("skills", Builders<BsonDocument>.Filter.Eq("skillId", branchSkill))
          .Set("updatedAt", now));
      Console.WriteLine($"  [OK] {Architect}: deixa de criar branch.");
    }
  }

  private static async Task UpsertSkillAsync(IMongoCollection<BsonDocument> skills, NewSkill seed, DateTime now)
  {
    var content = SeedResources.ReadResourceText($"skill-content:{seed.Name}.SKILL.txt");
    var description = FrontmatterDescription(content, seed.Name);
    var existing = await skills.Find(Builders<BsonDocument>.Filter.Eq("name", seed.Name)).FirstOrDefaultAsync();
    if (existing is not null)
    {
      await skills.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", existing["_id"]),
        Builders<BsonDocument>.Update
          .Set("content", content)
          .Set("description", description)
          .Set("requires", new BsonArray { seed.Requires })
          .Set("updatedAt", now));
      Console.WriteLine($"  [OK] skill '{seed.Name}' ja existia; conteudo atualizado.");
      return;
    }

    await skills.InsertOneAsync(new BsonDocument
    {
      { "_id", NewId() },
      { "name", seed.Name },
      { "displayName", seed.DisplayName },
      { "description", description },
      { "category", "VCS" },
      { "content", content },
      { "mCPServerName", BsonNull.Value },
      { "mCPToolName", BsonNull.Value },
      { "autoInvoke", false },
      { "isReadOnly", false },
      { "isActive", true },
      { "requires", new BsonArray { seed.Requires } },
      { "projectId", BsonNull.Value },
      { "createdAt", now },
      { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
      { "updatedAt", now },
      { "provenance", BsonNull.Value },
      { "parameters", new BsonArray() },
    });
    Console.WriteLine($"  [OK] skill '{seed.Name}' criada ({seed.Requires}).");
  }

  private static async Task AssignSkillsAsync(
    IMongoCollection<BsonDocument> agents, BsonDocument agent, IEnumerable<BsonValue> skillIds, DateTime now)
  {
    var current = agent.GetValue("skills", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
      .Select(s => s.GetValue("skillId", BsonNull.Value)).ToHashSet();
    var missing = skillIds.Where(id => !current.Contains(id)).Select(id => (BsonValue)new BsonDocument
    {
      { "_id", NewId() },
      { "skillId", id },
      { "isActive", true },
      { "projectId", BsonNull.Value },
      { "createdAt", now },
      { "updatedAt", BsonNull.Value },
    }).ToList();
    if (missing.Count > 0)
      await agents.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", agent["_id"]),
        Builders<BsonDocument>.Update.PushEach("skills", missing).Set("updatedAt", now));
  }

  /// <summary>Instrucao identificada pela categoria: existente tem o texto trocado, nova entra no fim.</summary>
  private static async Task AddInstructionAsync(
    IMongoCollection<BsonDocument> agents, BsonDocument agent, string category, string content, DateTime now)
  {
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
    var existing = instructions.FirstOrDefault(i => i.GetValue("category", BsonNull.Value) == category);
    if (existing is not null)
      existing["content"] = content;
    else
      instructions.Add(new BsonDocument
      {
        { "_id", NewId() },
        { "agentId", agent["_id"] },
        { "category", category },
        { "content", content },
        { "order", 95 },
        { "projectId", BsonNull.Value },
        { "provenance", BsonNull.Value },
      });

    await agents.UpdateOneAsync(
      Builders<BsonDocument>.Filter.Eq("_id", agent["_id"]),
      Builders<BsonDocument>.Update.Set("instructions", new BsonArray(instructions)).Set("updatedAt", now));
  }

  private static BsonBinaryData NewId() => new(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);

  private static string FrontmatterDescription(string content, string fallback)
  {
    foreach (var line in content.Split('\n'))
    {
      var trimmed = line.Trim();
      if (trimmed.StartsWith("description:", StringComparison.Ordinal))
        return trimmed["description:".Length..].Trim().Trim('"');
    }
    return fallback;
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta automatica: reatribua as skills pelo Portal se preciso.");
    return Task.CompletedTask;
  }
}
