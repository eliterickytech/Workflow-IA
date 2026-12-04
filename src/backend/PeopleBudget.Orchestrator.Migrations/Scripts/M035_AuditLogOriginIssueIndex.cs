using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Audit Logs: indice para o filtro por ISSUE de origem.
///
/// <para>A trilha passou a gravar, em cada chamada auditada, a ISSUE que motivou a acao
/// (<c>originIssueKey</c>, ex.: RIC-282), lida da execucao ou da atividade citada pela rota ou
/// pelo corpo. A tela filtra por ela no servidor e ordena do mais recente para o mais antigo:
/// sem indice, cada filtro varreria a colecao inteira, que cresce a cada hook-event.</para>
///
/// <para>Indice parcial (so documentos COM <c>originIssueKey</c>): o campo so e gravado quando
/// existe (login, configuracao e evento legado nao tem ISSUE), e indexar a ausencia nao serve a
/// consulta nenhuma. Documentos antigos ficam como estao: o campo e dado novo, nao ha historico
/// para preencher sem chutar. Idempotente: criar um indice ja existente com a mesma definicao
/// nao faz nada.</para>
/// </summary>
public class M035_AuditLogOriginIssueIndex : IMigration
{
  private const string IndexName = "ix_audit_logs_origin_issue_ts";

  public string Version => "1.34.0";
  public string Name => "Audit Logs: indice parcial por ISSUE de origem (originIssueKey, timestamp)";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var logs = context.Database.GetCollection<BsonDocument>("audit_logs");

    await logs.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Ascending("originIssueKey").Descending("timestamp"),
      new CreateIndexOptions<BsonDocument>
      {
        Name = IndexName,
        PartialFilterExpression = Builders<BsonDocument>.Filter.Exists("originIssueKey"),
      }));

    Console.WriteLine($"  [OK] indice {IndexName} criado em audit_logs.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var logs = context.Database.GetCollection<BsonDocument>("audit_logs");
    await logs.Indexes.DropOneAsync(IndexName);
    Console.WriteLine($"  [OK] indice {IndexName} removido; os campos de origem sao mantidos (sao dado, nao estrutura).");
  }
}
