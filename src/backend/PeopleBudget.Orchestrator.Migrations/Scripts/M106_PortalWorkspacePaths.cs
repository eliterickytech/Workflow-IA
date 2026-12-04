using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M106_PortalWorkspacePaths : IMigration
{
  public string Version => "1.105.0";
  public string Name => "Caminhos pessoais do Portal e credencial local do harness";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    await UpdateAsync(db, "bootstrap_documents", "template",
      Builders<BsonDocument>.Filter.In("fileName", new[] { "AGENTS.md", "PROJECT.md" }),
      content => content
        .Replace(", a `config.json`, as skills", ", as skills", StringComparison.Ordinal)
        .Replace("token do harness guardado em `.ai/<projeto>/config.json`",
          "token do harness guardado no perfil local do usuario", StringComparison.Ordinal)
        .Replace("- `.ai/{{PROJECT_SLUG}}/config.json`: configuracao do projeto nesta maquina, com o token do harness.",
          "- Os caminhos locais vem de Configuracao pessoal > Caminhos de subprojetos, no Portal.", StringComparison.Ordinal));

    await UpdateAsync(db, "prompt_templates", "content",
      Builders<BsonDocument>.Filter.Eq("name", M069_DeliveryCoverageGateTemplates.TemplateName("line-not-located")),
      content => content.Replace("Cadastre o caminho em .ai/{{SLUG}}/config.json (projects.path) ou clone-o ao lado do workflow-ai.",
        "Confira o caminho em Configuracao pessoal > Caminhos de subprojetos, no Portal.", StringComparison.Ordinal));

    await UpdateAsync(db, "skills", "content",
      Builders<BsonDocument>.Filter.In("name", new[]
      {
        "backend-pr-description", "frontend-pr-description", "workflow-sdd-simple", "workflow-basic",
        "devops-azure-gitflow", "cypress-new-tests-generator", "code-review-quality-gate",
        "git-pr-open", "git-branch-setup", "sdd-spec-writer", "update-project-memory"
      }),
      UpdateSkillPaths);
  }

  private static string UpdateSkillPaths(string content)
  {
    const string contextPaths = "caminhos dos subprojetos no CONTEXTO DA SESSAO (Configuracao pessoal do Portal)";
    content = Regex.Replace(content, @"(?m)^([ \t]*)\$repoPath = [^\r\n]*\.projects\.path\.\$repoKey[^\r\n]*",
      "$1# Preencha $repoPath com o caminho de $repoKey no CONTEXTO DA SESSAO ou na Configuracao pessoal do Portal.");
    return content
      .Replace(" O config.json materializado pode confirmar, mas nao substitui o cadastro atual nem autoriza outro subprojeto.", "", StringComparison.Ordinal)
      .Replace(" O config.json materializado nao substitui o cadastro.", "", StringComparison.Ordinal)
      .Replace(", nao mais do config.json.", ".", StringComparison.Ordinal)
      .Replace(" Nao se le `projects.prTemplates` do `config.json`.", "", StringComparison.Ordinal)
      .Replace("1. Ler `.ai/<slug>/config.json` no repositorio `hr-workflow-ai`.", "1. Consultar os caminhos cadastrados no Portal para o projeto ativo.", StringComparison.Ordinal)
      .Replace("## Registry de projetos = `.ai/<slug>/config.json`", "## Caminhos dos subprojetos no Portal", StringComparison.Ordinal)
      .Replace("`.ai/<slug>/config.json`:", "Configuracao pessoal > Caminhos de subprojetos:", StringComparison.Ordinal)
      .Replace("resolver o caminho somente em `projects.path.*` de `.ai/<slug>/config.json`.",
        "resolver o caminho pelo CONTEXTO DA SESSAO ou pelo Portal.", StringComparison.Ordinal)
      .Replace("Sempre resolver caminhos por `.ai/<slug>/config.json`.",
        "Sempre resolver caminhos pelo CONTEXTO DA SESSAO ou pelo Portal.", StringComparison.Ordinal)
      .Replace("Ler `.ai/<slug>/config.json` no repositorio orquestrador (apenas `projects.path.*`).",
        "Consultar os " + contextPaths + ".", StringComparison.Ordinal)
      .Replace("Injetar `.ai/<slug>/config.json` (apenas `projects.path.*`) para resolver caminhos fisicos.",
        "Consultar os " + contextPaths + " para resolver caminhos fisicos.", StringComparison.Ordinal)
      .Replace("Ler `.ai/<slug>/config.json` (apenas `projects.*`).", "Consultar os " + contextPaths + ".", StringComparison.Ordinal)
      .Replace("via config.json -> projects.path.<repoKey>", "pelo cadastro de subprojetos do Portal", StringComparison.Ordinal)
      .Replace("So `projects.path.*` (repos) vem do `.ai/{slug}/config.json`", "Os repos vem dos " + contextPaths, StringComparison.Ordinal)
      .Replace("`config.json` -> `projects.path.{repoKey}` (configuracao pessoal da maquina)", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path.*` (do `.ai/{slug}/config.json`)", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path.*` em `.ai/<slug>/config.json`", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path.*` em `config.json`", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path.*` (config)", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path.*` no config", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path.<repoKey>` em config.json", "caminho cadastrado para o subprojeto no Portal", StringComparison.Ordinal)
      .Replace("`projects.path.hr-workflow-ai`", "caminho cadastrado de hr-workflow-ai no Portal", StringComparison.Ordinal)
      .Replace("`.ai/<slug>/config.json` -> `projects.path`", contextPaths, StringComparison.Ordinal)
      .Replace("`config.json` -> `projects.path`", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path.*`", contextPaths, StringComparison.Ordinal)
      .Replace("`projects.path`", contextPaths, StringComparison.Ordinal);
  }

  private static async Task UpdateAsync(IMongoDatabase db, string name, string field,
    FilterDefinition<BsonDocument> filter, Func<string, string> rewrite)
  {
    var collection = db.GetCollection<BsonDocument>(name);
    foreach (var document in await collection.Find(filter).ToListAsync())
    {
      if (document.GetValue(field, BsonNull.Value) is not BsonString value)
        continue;

      var content = rewrite(value.Value);
      if (content == value.Value)
        continue;

      var target = Builders<BsonDocument>.Filter.Eq("_id", document["_id"])
        & Builders<BsonDocument>.Filter.Eq(field, value);
      var update = Builders<BsonDocument>.Update.Set(field, content).Set("updatedAt", DateTime.UtcNow);
      if ((await collection.UpdateOneAsync(target, update)).ModifiedCount != 1)
        throw new InvalidOperationException($"Cadastro {name} alterado durante a migracao dos caminhos.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar os caminhos cadastrados no Portal e as edicoes do catalogo.");
}
