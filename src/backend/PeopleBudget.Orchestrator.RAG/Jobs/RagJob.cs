namespace PeopleBudget.Orchestrator.RAG.Jobs;

/// <summary>Tipo de trabalho pesado do RAG que roda fora da requisicao.</summary>
public enum ERagJobKind
{
  /// <summary>Reindexacao da documentacao configurada.</summary>
  Reindex = 1,

  /// <summary>Geracao dos embeddings pendentes (o antigo <c>rag-audit --repair</c>).</summary>
  RepairEmbeddings = 2,

  /// <summary>Avaliacao da recuperacao sobre o banco de perguntas (o antigo <c>rag-eval</c>).</summary>
  Evaluate = 3,

  /// <summary>Destilacao retroativa das memorias de execucao (o antigo
  /// <c>backfill-distill</c>).</summary>
  BackfillMemories = 4
}

/// <summary>Em que ponto o trabalho esta.</summary>
public enum ERagJobStatus
{
  Queued = 1,
  Running = 2,
  Completed = 3,
  Failed = 4
}

/// <summary>
/// Um trabalho pesado do RAG e seu andamento.
///
/// <para>Reindexar 947 arquivos leva cerca de 10 minutos e vetorizar 9.144 chunks cerca de 40 —
/// nenhuma requisicao HTTP espera isso. Antes esses dois caminhos so existiam na CLI, o que
/// obrigava abrir terminal e informar <c>--user</c> a mao para a chave de embedding ser
/// encontrada.</para>
///
/// <para><b>O usuario que disparou viaja no trabalho.</b> A chave de embedding e credencial
/// PESSOAL, guardada em <c>users[].projects[].llmProviders[]</c>; sem carregar quem pediu, o
/// trabalho rodaria sem chave e gravaria chunk sem vetor — exatamente o que deixou 9.144 chunks
/// sem embedding por meses.</para>
/// </summary>
public sealed class RagJob
{
  public required Guid Id { get; init; }
  public required ERagJobKind Kind { get; init; }

  /// <summary>Quem disparou. Resolve a chave de embedding; nulo indexa sem vetor.</summary>
  public string? UserIdOrEmail { get; init; }
  public Guid? ProjectId { get; init; }

  /// <summary>Categorias a reindexar. Vazio significa todas.</summary>
  public IReadOnlyCollection<string> Categories { get; init; } = [];

  /// <summary>Reindexa arquivo inalterado tambem, ignorando o <c>fileHash</c>.</summary>
  public bool Force { get; init; }

  public ERagJobStatus Status { get; set; } = ERagJobStatus.Queued;
  public DateTime QueuedAt { get; init; } = DateTime.UtcNow;
  public DateTime? StartedAt { get; set; }
  public DateTime? FinishedAt { get; set; }

  /// <summary>Uma linha dizendo o que esta acontecendo, para a tela mostrar sem inventar.</summary>
  public string? Progress { get; set; }

  /// <summary>Resumo do que foi feito, quando termina.</summary>
  public string? Result { get; set; }

  /// <summary>Motivo da falha. So preenchido em <see cref="ERagJobStatus.Failed"/>.</summary>
  public string? Error { get; set; }
}
