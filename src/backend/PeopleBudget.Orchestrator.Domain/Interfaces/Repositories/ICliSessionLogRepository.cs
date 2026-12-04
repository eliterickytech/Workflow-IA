using PeopleBudget.Orchestrator.Domain.Aggregates.Cli;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface ICliSessionLogRepository
{
  Task<CliSessionLog?> GetBySessionIdAsync(string sessionId, CancellationToken ct = default);

  /// <summary>
  /// Trilha mais recente da atividade (por StartedAt desc). E o que a tela ao vivo
  /// mostra quando nao ha sessao ativa — sem isso o painel fica vazio depois do fato.
  /// </summary>
  Task<CliSessionLog?> GetLatestByActivityAsync(Guid activityId, CancellationToken ct = default);

  /// <summary>Insere ou atualiza pela chave natural (SessionId).</summary>
  Task UpsertAsync(CliSessionLog log, CancellationToken ct = default);
}
