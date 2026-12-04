using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IWorkflowExecutionRepository
{
  Task AddAsync(WorkflowExecution execution, CancellationToken ct = default);
  Task UpdateAsync(WorkflowExecution execution, CancellationToken ct = default);
  Task<WorkflowExecution?> GetByIdAsync(Guid id, CancellationToken ct = default);

  /// <summary>
  /// Reivindica a proxima execucao da fila e devolve ja com a posse gravada, ou null se nao
  /// houver nenhuma disponivel.
  ///
  /// A exclusividade e do BANCO, numa unica escrita condicional: ler-e-depois-escrever abriria
  /// janela para duas instancias pegarem a mesma execucao e duplicarem efeito externo (commit,
  /// push, PR, comentario no tracker). Ordem FIFO por entrada na fila.
  ///
  /// So considera execucao do modelo A (dirigida pelo worker): modelo B e conduzido por uma CLI
  /// externa viva e reivindica-lo mataria a orquestracao de quem esta no comando.
  /// </summary>
  Task<WorkflowExecution?> TryClaimNextQueuedAsync(
    string owner, DateTime now, CancellationToken ct = default, string? machineName = null);

  /// <summary>Renova o sinal de vida da posse. Falso se a execucao nao pertencer mais ao dono.</summary>
  Task<bool> TouchClaimAsync(Guid executionId, string owner, DateTime now, CancellationToken ct = default, string? machineName = null);

  /// <summary>
  /// Diz se a execucao deve PARAR: foi cancelada ou nao existe mais (RIC-227, Frentes 6 e 12).
  ///
  /// <para>Leitura barata, feita a cada batida de heartbeat: cancelamento e cooperativo — quem
  /// pede apenas marca a decisao, e quem executa precisa perceber e parar.</para>
  ///
  /// <para>Documento AUSENTE tambem manda parar. Em 03/08 duas execucoes sumiram da colecao
  /// enquanto o worker ainda trabalhava numa delas: a CLI seguiu gastando token e escrevendo em
  /// disco, invisivel para o Portal. Nao se achou o que as removeu — mas seguir trabalhando
  /// para um registro que nao existe mais nao e defensavel em nenhuma hipotese.</para>
  /// </summary>
  Task<bool> IsCancellationRequestedAsync(Guid executionId, CancellationToken ct = default);

  /// <summary>
  /// Execucao ainda EM ABERTO da atividade — enfileirada, em andamento ou parada num gate
  /// (RIC-227, Frente 6). Null quando nao ha nenhuma.
  ///
  /// <para>Existe para impedir disparo duplicado. Em 03/08 a mesma atividade aceitou tres
  /// disparos, com duas CLIs trabalhando nela em paralelo: gastam token em dobro, escrevem no
  /// mesmo repositorio e a tela segue apenas a mais recente, abandonando a que continua
  /// rodando.</para>
  /// </summary>
  Task<WorkflowExecution?> FindOpenByActivityAsync(Guid activityId, CancellationToken ct = default);

  /// <summary>
  /// Execucoes em andamento cujo dono parou de dar sinal de vida — candidatas a readocao.
  /// Nao inclui espera legitima de gate nem execucao do modelo B.
  /// </summary>
  Task<IReadOnlyList<WorkflowExecution>> ListExpiredClaimsAsync(
    DateTime now, TimeSpan maxSilence, CancellationToken ct = default);

  /// <summary>Lista execucoes com filtros opcionais e paginacao (mais recentes primeiro).
  /// <paramref name="allowedProjectIds"/> aplica o escopo por projeto (RIC-87):
  /// <c>null</c> = sem restricao (Administrador Global); lista vazia = nada visivel;
  /// caso contrario restringe a <c>ProjectId IN allowedProjectIds</c>.</summary>
  Task<(IReadOnlyList<WorkflowExecution> Items, int Total)> ListAsync(
    EExecutionStatus? status,
    string? workflow,
    string? issue,
    DateTime? from,
    DateTime? to,
    int page,
    int pageSize,
    string? ownerUserId = null,
    Guid? activityId = null,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default,
    bool latestPerActivity = false);

  /// <summary>Retorna execucoes iniciadas na janela informada, para agregacao de metricas.
  /// Quando ownerUserId e informado, escopa as execucoes ao dono (admin passa null).
  ///
  /// <para><paramref name="activityIds"/> (RIC-235) escopa as metricas a um conjunto de
  /// atividades — e assim que o painel restringe custo, taxa de sucesso e tempo medio a
  /// uma equipe, ja que a execucao nao carrega squad, e sim <c>ActivityId</c>. Null = sem
  /// corte; colecao vazia = nada. Execucao legada sem <c>ActivityId</c> fica de fora
  /// quando o corte se aplica: sem a atividade nao ha como saber de que equipe ela e.</para>
  ///
  /// <para><paramref name="allowedProjectIds"/> aplica o escopo por projeto com a mesma
  /// semantica do <see cref="ListAsync"/>: <c>null</c> = sem restricao; lista vazia = nada
  /// visivel; senao restringe a <c>ProjectId IN allowedProjectIds</c>. E o recorte do Painel
  /// Workflow, que mostra o projeto ativo da sessao.</para></summary>
  Task<IReadOnlyList<WorkflowExecution>> GetForMetricsAsync(
    DateTime from,
    DateTime to,
    string? ownerUserId = null,
    IReadOnlyCollection<Guid>? activityIds = null,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default);

  /// <summary>
  /// Consumo somado de todas as execucoes de cada atividade (Portal e harness), calculado no
  /// banco por agregacao, sem carregar as execucoes em memoria. Atividade sem execucao nao
  /// aparece no resultado; o chamador usa <see cref="ActivityUsageSummary.Empty"/>.
  /// </summary>
  /// <param name="activityIds">Atividades a somar.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Consumo por atividade.</returns>
  Task<IReadOnlyDictionary<Guid, ActivityUsageSummary>> GetUsageByActivitiesAsync(
    IReadOnlyCollection<Guid> activityIds, CancellationToken ct = default);
}
