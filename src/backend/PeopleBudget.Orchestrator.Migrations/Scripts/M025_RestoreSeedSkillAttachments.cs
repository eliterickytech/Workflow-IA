using MongoDB.Bson;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Recoloca os anexos de skill da carga inicial que nao entraram no banco.
///
/// A M006 carregou os arquivos de <c>Seed/skill-attachments/</c>, mas so os que estavam na pasta
/// quando ela rodou. Neste banco ficaram de fora o <c>template.md</c> e o <c>README.md</c> do
/// extrator do TDN, o <c>template.md</c> do relatorio semanal e a referencia do
/// <c>code-review-quality-gate</c>: a Sincronizacao do Ambiente nunca os gravava, e o extrator
/// do TDN falhava por nao achar o template. Idempotente: so grava o anexo cujo caminho falta.
/// </summary>
public class M025_RestoreSeedSkillAttachments : IMigration
{
  public string Version => "1.24.0";
  public string Name => "Skills: recoloca os anexos da carga inicial que faltam (template do TDN e outros)";

  public Task UpAsync(IMongoMigrationContext context)
    => SkillSeedAttachments.AttachMissingAsync(context.Database.GetCollection<BsonDocument>("skills"));

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] anexos nao sao removidos: o banco e a verdade e eles fazem parte das skills.");
    return Task.CompletedTask;
  }
}
