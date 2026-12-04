using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Pacote tecnico enxuto no Assistente de Especificacao (Refinamento de ISSUE, modo tecnico).
///
/// <para>O gabarito v2 (M027) pedia o quarteto SDD completo (spec com 11 secoes, plan com 11,
/// tasks com gates e DoD, progress com checklists) e ainda o <c>tracker.md</c>, que repetia
/// onde alterar, tasks e testes. Os pacotes reais no banco tinham 19 a 36 mil caracteres
/// (mediana ~22 mil), reemitidos inteiros a cada turno e lidos inteiros pelos agentes que
/// implementam. O gabarito v3 pede so o que o agente usa para comecar: resumo, escopo, CA do
/// negocio por numero e pendencias (spec); onde alterar, decisoes e plano de testes DEV com dado
/// real (plan); tasks com aceite (tasks); status por task (progress). Sem <c>tracker.md</c>: o
/// <c>SpecPublisher</c> monta o resumo do tracker de spec + plan + tasks. O prompt ganha teto
/// explicito (~8 mil caracteres no pacote) e regras de estilo terso.</para>
///
/// <para>Atualiza, comparando antes de gravar (idempotente), os tres templates de arquivo do
/// modo tecnico em <c>prompt_templates</c>, subindo a versao de cada um que mudar (v2 -> v3).
/// Nao ha espelho em <c>catalog_files</c> para estes templates. Banco novo: a carga inicial da
/// Sincronizacao do Ambiente importa o texto de <c>.ai/_shared/templates</c>.</para>
/// </summary>
public class M032_LeanSpecAssistantTechnicalPackage : IMigration
{
  public string Version => "1.31.0";
  public string Name => "Assistente tecnico enxuto: pacote SDD curto com orcamento e sem tracker.md";

  private static readonly (string Name, string Resource)[] FileTemplates =
  [
    ("_shared/templates/spec-assistant/prompt/tecnico.md", "file-template:spec-assistant/prompt/tecnico.md"),
    ("_shared/templates/spec-assistant/result/tecnico.md", "file-template:spec-assistant/result/tecnico.md"),
    ("_shared/templates/spec-assistant/continuation/tecnico.md", "file-template:spec-assistant/continuation/tecnico.md"),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var now = DateTime.UtcNow;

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

      var version = M027_LeanTechnicalRefinement.NextTemplateVersion(current.GetValue("version", BsonNull.Value));
      await templates.UpdateOneAsync(filter, Builders<BsonDocument>.Update
        .Set("content", content)
        .Set("version", version)
        .Set("updatedAt", now));
      Console.WriteLine($"  [OK] template '{name}' atualizado ({version}).");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior dos templates nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }

  private static bool SameText(string left, string right) => Lf(left).TrimEnd() == Lf(right).TrimEnd();

  private static string Lf(string text) => text.Replace("\r\n", "\n");
}
