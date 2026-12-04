namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Pergunta do "Pergunte para IA". <see cref="Mode"/> = lane/escopo
/// (Documentation, Code, Memory, SolutionPattern, Playbook) ou null/"all" p/ todas.
/// <para>Com <see cref="Mode"/> = <c>compare</c>, roda o comparativo Vetorial x BM25 e
/// <see cref="Style"/> escolhe o estilo das duas respostas (padrao <c>direct</c>).</para></summary>
public record AskKnowledgeRequest(
  string Question,
  string? Mode = null,
  string? Style = null);

/// <summary>Fonte citada na resposta (documento + trecho usado).</summary>
public record KnowledgeSourceDto(
  string Title,
  string Source,
  string Snippet,
  string Lane,
  double Score);

/// <summary>Resposta do Q&amp;A. <see cref="HasAnswer"/>=false quando nao houve
/// contexto suficiente (estado "sem resposta" — sem alucinar).</summary>
public record AskKnowledgeResponse(
  bool HasAnswer,
  string? Answer,
  IReadOnlyList<KnowledgeSourceDto> Sources,
  string Mode,
  IReadOnlyList<KnowledgeQueryDto>? Queries = null,
  /// <summary>Id da troca gravada no historico — a tela usa para oferecer o apagar.
  /// Nulo quando a gravacao falhou ou nao havia usuario.</summary>
  Guid? Id = null,
  /// <summary>Rota do modo `Base de dados`: `Query`, `Script` ou `Extraction`
  /// (RIC-229). A tela usa para decidir o que mostrar no slider.</summary>
  string? Kind = null,
  /// <summary>Script `mongosh` completo, nas rotas de script. O conteudo INTEIRO vai e
  /// volta: o usuario reabre o historico e copia dali sem refazer a pergunta.</summary>
  string? Script = null,
  /// <summary>Prova de que o script foi conferido antes de sair.</summary>
  KnowledgeValidationDto? Validation = null,
  /// <summary>Comparativo Vetorial x BM25, so no modo <c>compare</c>.</summary>
  KnowledgeComparisonDto? Comparison = null,
  string? GenerationChannel = null);

/// <summary>Um metodo de busca no comparativo: status, tempos, resposta e fontes.</summary>
/// <param name="Method"><c>vector</c> ou <c>bm25</c>.</param>
/// <param name="Status"><c>ok</c>, <c>sem-resultado</c> ou <c>indisponivel</c>.</param>
/// <param name="Reason">Motivo quando o lado nao rodou ou nao achou nada.</param>
/// <param name="ElapsedMs">Tempo da recuperacao.</param>
/// <param name="GenerationMs">Tempo da geracao da resposta (0 quando nao gerou).</param>
/// <param name="Answer">Resposta gerada so com as fontes deste lado.</param>
/// <param name="Sources">Fontes com o score do metodo.</param>
public record KnowledgeComparisonSideDto(
  string Method,
  string Status,
  string? Reason,
  int ElapsedMs,
  int GenerationMs,
  string? Answer,
  IReadOnlyList<KnowledgeSourceDto> Sources);

/// <summary>Sobreposicao entre os rankings dos dois metodos.</summary>
public record KnowledgeComparisonMetricsDto(
  int CommonSources,
  double Jaccard,
  int? VectorTopRankInBm25,
  int? Bm25TopRankInVector);

/// <summary>Comparativo Vetorial x BM25 de uma pergunta, com o voto do autor quando houver.</summary>
public record KnowledgeComparisonDto(
  KnowledgeComparisonSideDto Vector,
  KnowledgeComparisonSideDto Bm25,
  KnowledgeComparisonMetricsDto Metrics,
  string? Vote = null);

/// <summary>Voto "qual respondeu melhor?": <c>vector</c>, <c>bm25</c>, <c>tie</c> ou <c>none</c>.</summary>
public record KnowledgeComparisonVoteRequest(string Winner);

/// <summary>Placar de um recorte (usuario ou projeto). Percentuais sobre os comparativos votados.</summary>
public record KnowledgeComparisonScoreDto(
  int TotalComparisons,
  int Voted,
  int VectorWins,
  int Bm25Wins,
  int Ties,
  int None,
  double VectorWinPct,
  double Bm25WinPct,
  double TiePct,
  double NonePct,
  double? AvgVectorMs,
  double? AvgBm25Ms);

/// <summary>Placar do comparativo no projeto ativo: o do usuario e o geral.</summary>
public record KnowledgeComparisonSummaryDto(
  KnowledgeComparisonScoreDto Mine,
  KnowledgeComparisonScoreDto Project);

/// <summary>
/// O que a conferencia apurou antes de o script ser entregue (RIC-229).
///
/// <see cref="AffectedCount"/> e o campo que importa num script de escrita: e o
/// numero que revela um seletor errado ANTES de o usuario descomentar o passo de
/// execucao no Studio 3T.
/// </summary>
public record KnowledgeValidationDto(
  string Operation,
  bool Passed,
  long? AffectedCount,
  IReadOnlyList<IReadOnlyDictionary<string, string>>? Sample,
  int ElapsedMs,
  string? RejectionReason,
  string? Alternative);

/// <summary>
/// Consulta executada no modo `Base de dados`, para o "Veja a consulta" da tela.
/// Nulo nos demais modos: em resposta vinda de RAG nao existe query, e o equivalente
/// seria "veja as fontes", que ja e outro campo.
/// </summary>
public record KnowledgeQueryDto(
  string Database,
  string Collection,
  string Operation,
  string? FilterJson,
  string MongoShell,
  string Outcome,
  string? ProjectionJson = null,
  string? SortJson = null,
  int? Limit = null,
  /// <summary>Mapa coluna -> (valor -> rotulo) aplicado na resposta.</summary>
  IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? Translations = null);

/// <summary>Uma troca do historico do "Pergunte para IA" (RIC-229). O historico e por
/// usuario: cada um le so o que perguntou.</summary>
public record KnowledgeQaMessageDto(
  Guid Id,
  string Mode,
  string Question,
  string? Answer,
  bool HasAnswer,
  int ElapsedMs,
  DateTime CreatedAt,
  IReadOnlyList<KnowledgeQueryDto> Queries,
  /// <summary>Rota do modo `Base de dados`, quando houve.</summary>
  string? Kind = null,
  /// <summary>Script entregue, inteiro — o historico reabre pronto para copiar.</summary>
  string? Script = null,
  /// <summary>Comparativo Vetorial x BM25 inteiro (respostas, fontes e voto), no modo <c>compare</c>.</summary>
  KnowledgeComparisonDto? Comparison = null,
  string? GenerationChannel = null);
