using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Ciclo da ISSUE no Jira para quem implementa (<c>ExpertDeveloper</c> e <c>FrontendSpecialist</c>,
/// inclusive copias por projeto). A M051 e a M067 ja deram a skill <c>jira-connector</c> e as tools
/// <c>jira_*</c>, mas nenhuma instrucao mandava usa-las: o agente lia a ISSUE, nao comentava e nao
/// lancava horas.
///
/// <list type="bullet">
/// <item>Instrucao <c>ciclo-jira</c> (mesma nos dois): ler a ISSUE e os anexos, comentar no inicio e
/// no fim, lancar horas sem duplicar e mudar status so quando o fluxo pedir. Entra logo apos a
/// <c>subagente-devops</c>; se ja existir, so o texto e trocado.</item>
/// <item>Passo 8 de <c>sectionData.tarefa</c>: ainda mandava o proprio agente fazer commit, push e
/// PR "usando as skills de PR injetadas", que a M053 tirou dele. Passa a delegar ao DevopsEngineer.
/// So troca quando o texto ainda e o original, para nao sobrescrever edicao feita no Portal.</item>
/// </list>
///
/// Idempotente.
/// </summary>
public sealed class M068_ImplementersJiraCycle : IMigration
{
  public string Version => "1.67.0";
  public string Name => "Backend e Frontend: ciclo da ISSUE no Jira e PR pelo DevopsEngineer";

  public const string Category = "ciclo-jira";
  private const string DevopsCategory = "subagente-devops";
  private const int FallbackOrder = 96;
  private static readonly string[] Implementers = ["ExpertDeveloper", "FrontendSpecialist"];

  /// <summary>Passo 8 original do seed, identico nos dois agentes.</summary>
  public const string LegacyDeliveryStep = "8. Feche a SUA entrega: o codigo nao fica parado no worktree. Confira que todo arquivo alterado esta citado nos artefatos da atividade, gere a descricao do PR pelo template padrao do repositorio alvo, faca o commit no padrao do projeto, o push da branch da atividade e abra o Pull Request contra a branch de destino — usando as skills de PR injetadas. Um PR por repositorio que voce tocou. Arquivo fora do escopo documentado, template incompleto ou push rejeitado ABORTAM a entrega: declare bloqueio, nao contorne. Nunca use --no-verify, --force ou --amend em commit ja publicado.";

  /// <summary>Passo 8 que delega commit, push e PR ao subagente DevopsEngineer.</summary>
  public const string DeliveryStep = "8. Feche a SUA entrega pelo subagente DevopsEngineer: o codigo nao fica parado no worktree. Confira que todo arquivo alterado esta citado nos artefatos da atividade e peca o PR pela tool `subagente_devops`, passando a ISSUE, os repositorios, os arquivos tocados, o caminho do documento tecnico e o resumo da implementacao. O Devops faz o commit no padrao do projeto, o push da branch da atividade, preenche o template de PR do repositorio e abre um PR por repositorio tocado contra a branch de destino. Nao faca commit, push nem PR por conta propria. Arquivo fora do escopo documentado, template incompleto ou push rejeitado ABORTAM a entrega: repasse o bloqueio devolvido pelo Devops, nao contorne. Nunca use --no-verify, --force ou --amend em commit ja publicado.";

  public const string Instruction = """
    Ciclo da ISSUE no Jira. Use as tools `jira_*` pela skill `jira-connector`.

    1. Ao iniciar: leia a ISSUE com `jira_get_issue` (descricao, criterios de aceite e comentarios)
       e, quando houver anexos, baixe-os com `jira_download_attachments`. Registre o entendimento:
       objetivo, criterios de aceite e duvidas. Ambiguidade que bloqueia a implementacao: pergunte
       antes de codar, nao suponha.
    2. Comente na ISSUE com `jira_create_comment` ao iniciar (entendimento e plano) e ao concluir
       (resumo do que foi feito, PRs e evidencias). Para atualizar algo ja publicado, edite o seu
       comentario com `jira_update_comment`; nao duplique comentario.
    3. Lance as horas efetivamente trabalhadas com `jira_create_worklog` ao concluir a entrega, ou a
       cada etapa relevante. Antes, confira com `jira_get_worklogs` para nao lancar em dobro.
    4. Status: so mude quando o fluxo pedir, com `jira_get_transitions` e `jira_update_status`.
    5. Branch, commit, push e PR sempre pelo subagente DevopsEngineer (ver `subagente-devops`).
       Nunca por conta propria.
    6. Credencial do Jira so pela skill `jira-connector` e pelas tools do MCP orchestrator. Nunca use
       token, variavel de ambiente ou PAT.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    var now = DateTime.UtcNow;
    var found = await agents.Find(Builders<BsonDocument>.Filter.In("name", Implementers)).ToListAsync();
    if (found.Count == 0)
    {
      Console.WriteLine("  [SKIP] ExpertDeveloper e FrontendSpecialist nao cadastrados.");
      return;
    }

    foreach (var original in found)
    {
      var agent = original.DeepClone().AsBsonDocument;
      SetInstruction(agent);
      var stepFixed = FixDeliveryStep(agent);
      if (agent.Equals(original))
      {
        Console.WriteLine($"  [SKIP] {agent["name"]}: ciclo do Jira e passo 8 ja atualizados.");
        continue;
      }

      var update = Builders<BsonDocument>.Update.Set("instructions", agent["instructions"]).Set("updatedAt", now);
      if (stepFixed)
        update = update.Set("sectionData", agent["sectionData"]);
      await agents.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", original["_id"]), update);
      Console.WriteLine($"  [OK] {agent["name"]}: instrucao {Category}{(stepFixed ? "; passo 8 delegado ao DevopsEngineer" : string.Empty)}.");
    }
  }

  /// <summary>Instrucao identificada pela categoria: existente tem o texto trocado, nova entra logo
  /// apos a <c>subagente-devops</c>.</summary>
  private static void SetInstruction(BsonDocument agent)
  {
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
    var existing = instructions.FirstOrDefault(i => i.GetValue("category", BsonNull.Value) == Category);
    if (existing is not null)
      existing["content"] = Instruction;
    else
    {
      var devops = instructions.FirstOrDefault(i => i.GetValue("category", BsonNull.Value) == DevopsCategory);
      var order = devops?.GetValue("order", BsonNull.Value) is { IsNumeric: true } value ? value.ToInt32() + 1 : FallbackOrder;
      var instruction = new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "agentId", agent["_id"] },
        { "category", Category },
        { "content", Instruction },
        { "order", order },
        { "projectId", BsonNull.Value },
        { "provenance", BsonNull.Value },
      };
      instructions.Insert(devops is null ? instructions.Count : instructions.IndexOf(devops) + 1, instruction);
    }

    agent["instructions"] = new BsonArray(instructions);
  }

  /// <summary>Troca o passo 8 so quando o texto original ainda esta la.</summary>
  private static bool FixDeliveryStep(BsonDocument agent)
  {
    if (agent.GetValue("sectionData", BsonNull.Value) is not BsonDocument sections
        || sections.GetValue("tarefa", BsonNull.Value) is not BsonString tarefa
        || !tarefa.Value.Contains(LegacyDeliveryStep, StringComparison.Ordinal))
      return false;

    sections["tarefa"] = tarefa.Value.Replace(LegacyDeliveryStep, DeliveryStep, StringComparison.Ordinal);
    return true;
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta automatica: ajuste a instrucao ciclo-jira e o passo 8 pelo Portal se preciso.");
    return Task.CompletedTask;
  }
}
