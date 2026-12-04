using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.AskAi;

/// <summary>
/// "Pergunte para IA" (RIC-20). Retrieval pelo pipeline RAG OFICIAL
/// (<see cref="IRagRetriever"/>): quando ha OpenAI key resolvivel,
/// busca vetorial/hibrida (Atlas) nas 5 lanes; sem key, ele ja degrada para regex
/// internamente. Como fallback extra (acento-insensivel), usa
/// <see cref="IRagTextSearch"/> se o oficial nao retornar nada.
/// O estilo (direct/details/guide) so muda a geracao (templates ask-ai).
/// </summary>
public class AskKnowledgeCommandHandler : IRequestHandler<AskKnowledgeCommand, AskKnowledgeResponse>
{
  private const int TopK = 6;
  private readonly IRagRetriever _retrieval;
  private readonly IRagTextSearch _keywordFallback;
  private readonly IRagAnswerGenerator _generator;
  private readonly IDatabaseQuestionAnswerer _databaseAnswerer;
  private readonly ICurrentUserService _currentUser;
  private readonly IProjectRepository _projects;
  private readonly IKnowledgeQaMessageRepository _messages;
  private readonly IRagRetrievalComparer? _comparer;
  private readonly ILogger<AskKnowledgeCommandHandler> _logger;
  private readonly IPromptCompletion? _completion;

  public AskKnowledgeCommandHandler(
    IRagRetriever retrieval,
    IRagTextSearch keywordFallback,
    IRagAnswerGenerator generator,
    IDatabaseQuestionAnswerer databaseAnswerer,
    ICurrentUserService currentUser,
    IProjectRepository projects,
    IKnowledgeQaMessageRepository messages,
    ILogger<AskKnowledgeCommandHandler> logger,
    IRagRetrievalComparer? comparer = null,
    IPromptCompletion? completion = null)
  {
    _retrieval = retrieval;
    _keywordFallback = keywordFallback;
    _generator = generator;
    _databaseAnswerer = databaseAnswerer;
    _currentUser = currentUser;
    _projects = projects;
    _messages = messages;
    _comparer = comparer;
    _completion = completion;
    _logger = logger;
  }

  private static readonly string[] Styles = { "direct", "details", "guide" };

  /// <summary>Modo que troca a ORIGEM da resposta, nao o estilo: em vez de RAG
  /// documental, consulta a base do produto (RIC-229).</summary>
  private const string DatabaseMode = "database";

  /// <summary>Modo do comparativo Vetorial x BM25: a mesma pergunta respondida duas vezes,
  /// uma com as fontes de cada metodo de busca, para o usuario votar na mais assertiva.</summary>
  internal const string CompareMode = "compare";

  public async Task<AskKnowledgeResponse> Handle(AskKnowledgeCommand command, CancellationToken ct)
  {
    var question = (command.Request.Question ?? string.Empty).Trim();
    var requested = (command.Request.Mode ?? string.Empty).Trim().ToLowerInvariant();
    var style = ParseStyle(command.Request.Mode);

    if (string.IsNullOrWhiteSpace(question))
      return new AskKnowledgeResponse(false, null, Array.Empty<KnowledgeSourceDto>(), style);

    var startedAt = DateTime.UtcNow;

    if (requested == DatabaseMode)
    {
      var fromDatabase = await AnswerFromDatabaseAsync(question, ct);
      return await PersistAsync(question, fromDatabase, startedAt, ct);
    }

    var userIdOrEmail = _currentUser.Email ?? _currentUser.UserId?.ToString();
    var projectScope = await ResolveActiveProjectScopeAsync(ct);

    if (requested == CompareMode)
    {
      var compareStyle = ParseStyle(command.Request.Style);
      var compared = await CompareAsync(question, projectScope, compareStyle, ct);
      return await PersistAsync(question, compared, startedAt, ct);
    }

    var results = await _retrieval.SearchAsync(
      new KnowledgeSearchRequest(question, projectScope, null, TopK, null, userIdOrEmail), ct);

    var hits = results.Select(ToHit).ToList();

    if (hits.Count == 0)
      hits = (await _keywordFallback.SearchAsync(question, null, TopK, ct)).ToList();

    if (hits.Count == 0)
      return await PersistAsync(
        question, new AskKnowledgeResponse(false, null, Array.Empty<KnowledgeSourceDto>(), style), startedAt, ct);

    var answer = await _generator.GenerateAsync(question, hits, style, ct);

    var sources = hits
      .Select(h => new KnowledgeSourceDto(h.Title, h.Source, h.Snippet, h.Lane, h.Score))
      .ToList();

    return await PersistAsync(question, new AskKnowledgeResponse(true, answer, sources, style), startedAt, ct);
  }

  /// <summary>
  /// Modo `Base de dados`: nao ha retrieval documental nem citacao de fonte. A
  /// resposta vem de uma consulta EXECUTADA, e as consultas voltam no payload para a
  /// tela oferecer o "Veja a consulta". Quando o agente esta perguntando em vez de
  /// responder, <c>HasAnswer</c> e falso e a lista de consultas vem vazia — a tela
  /// mostra as perguntas e nao oferece o link.
  /// </summary>
  /// <summary>
  /// Grava a troca no historico do usuario e devolve a resposta com o Id gravado —
  /// e ele que a tela usa para oferecer o botao de apagar.
  ///
  /// Falha de gravacao NAO derruba a resposta: o usuario ja esperou a geracao, e
  /// perder a resposta pronta por causa do historico seria o pior dos dois mundos.
  /// </summary>
  private async Task<AskKnowledgeResponse> PersistAsync(
    string question, AskKnowledgeResponse response, DateTime startedAt, CancellationToken ct)
  {
    if (_completion is not null)
    {
      var channels = _completion.UsedChannels.Distinct().ToArray();
      response = response with { GenerationChannel = channels.Length switch
      {
        0 => "None",
        1 => channels[0].ToString(),
        _ => "Mixed",
      } };
    }
    if (_currentUser.UserId is not { } userId)
      return response;

    try
    {
      var message = KnowledgeQaMessage.Create(
        userId,
        _currentUser.ActiveProjectId,
        response.Mode,
        question,
        response.Answer,
        response.HasAnswer,
        (response.Queries ?? Array.Empty<KnowledgeQueryDto>()).Select(q => KnowledgeQaQuery.Create(
          q.Database, q.Collection, q.Operation, q.FilterJson, q.MongoShell, q.Outcome,
          q.ProjectionJson, q.SortJson, q.Limit, q.Translations)),
        (int)(DateTime.UtcNow - startedAt).TotalMilliseconds,
        response.Kind,
        response.Script,
        response.Comparison is { } comparison ? KnowledgeComparisonMapping.ToDomain(comparison) : null,
        response.GenerationChannel);

      await _messages.AddAsync(message, ct);

      return response with { Id = message.Id.Value };
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Pergunte para IA: falha ao gravar a troca no historico.");
      return response;
    }
  }

  /// <summary>
  /// Modo <c>compare</c>: recupera pelos dois metodos (em paralelo, no comparador) e gera UMA
  /// resposta por metodo, com o mesmo gerador e o mesmo estilo, tambem em paralelo. Lado sem
  /// resultado ou indisponivel nao gera resposta: responder sem fonte seria alucinar, e o
  /// comparativo mostraria uma resposta que nenhuma busca sustentou.
  /// </summary>
  private async Task<AskKnowledgeResponse> CompareAsync(
    string question, IReadOnlyCollection<string> projectScope, string style, CancellationToken ct)
  {
    if (_comparer is null)
      throw new InvalidOperationException("Comparativo de busca nao configurado.");

    var result = await _comparer.CompareAsync(question, projectScope, TopK, ct);

    var vectorTask = AnswerSideAsync(question, result.Vector, style, ct);
    var bm25Task = AnswerSideAsync(question, result.Bm25, style, ct);
    await Task.WhenAll(vectorTask, bm25Task);

    var comparison = new KnowledgeComparisonDto(
      await vectorTask,
      await bm25Task,
      new KnowledgeComparisonMetricsDto(
        result.Metrics.CommonSources,
        result.Metrics.Jaccard,
        result.Metrics.VectorTopRankInBm25,
        result.Metrics.Bm25TopRankInVector));

    var hasAnswer = comparison.Vector.Answer is not null || comparison.Bm25.Answer is not null;

    return new AskKnowledgeResponse(
      hasAnswer, null, Array.Empty<KnowledgeSourceDto>(), CompareMode, Comparison: comparison);
  }

  private async Task<KnowledgeComparisonSideDto> AnswerSideAsync(
    string question, RetrievalSideResult side, string style, CancellationToken ct)
  {
    var sources = side.Hits
      .Select(h => new KnowledgeSourceDto(h.Title, h.Source, h.Snippet, side.Method, h.Score))
      .ToList();

    if (side.Hits.Count == 0)
      return new KnowledgeComparisonSideDto(side.Method, side.Status, side.Reason, side.ElapsedMs, 0, null, sources);

    var watch = Stopwatch.StartNew();
    var answer = await _generator.GenerateAsync(question, side.Hits, style, ct);

    return new KnowledgeComparisonSideDto(
      side.Method, side.Status, side.Reason, side.ElapsedMs, (int)watch.ElapsedMilliseconds, answer, sources);
  }

  private async Task<AskKnowledgeResponse> AnswerFromDatabaseAsync(string question, CancellationToken ct)
  {
    var result = await _databaseAnswerer.AnswerAsync(question, ct);

    var queries = result.Queries
      .Select(q => new KnowledgeQueryDto(
        q.Database, q.Collection, q.Operation, q.FilterJson, q.MongoShell, q.Outcome,
        q.ProjectionJson, q.SortJson, q.Limit, q.Translations))
      .ToList();

    return new AskKnowledgeResponse(
      result.Answered,
      result.Message,
      Array.Empty<KnowledgeSourceDto>(),
      DatabaseMode,
      queries,
      Kind: result.Kind.ToString(),
      Script: result.Script,
      Validation: result.Validation is { } validation
        ? new KnowledgeValidationDto(
          validation.Operation.ToString(),
          validation.Passed,
          validation.AffectedCount,
          validation.Sample,
          validation.ElapsedMs,
          validation.RejectionReason,
          validation.Alternative)
        : null);
  }

  /// <summary>Resolves the active project (JWT claim) into its slug so retrieval is
  /// scoped to the current project's knowledge. Returns an empty scope when there is no
  /// active project or it no longer exists — global documents stay visible either way.</summary>
  private async Task<IReadOnlyCollection<string>> ResolveActiveProjectScopeAsync(CancellationToken ct)
  {
    if (_currentUser.ActiveProjectId is not { } projectId)
      return Array.Empty<string>();

    var project = await _projects.GetByIdAsync(new ProjectId(projectId), ct);
    return string.IsNullOrWhiteSpace(project?.Slug)
      ? Array.Empty<string>()
      : new[] { project.Slug };
  }

  private static KeywordKnowledgeHit ToHit(KnowledgeSearchResult r)
    => new(
      Title: DeriveTitle(r),
      Source: string.IsNullOrWhiteSpace(r.Source) ? "(sem fonte)" : r.Source,
      Snippet: Truncate(r.Content, 320),
      Lane: r.Lane.ToString(),
      Score: Math.Round(r.Score, 4));

  private static string DeriveTitle(KnowledgeSearchResult r)
  {
    if (r.Metadata != null && r.Metadata.TryGetValue("title", out var t) && !string.IsNullOrWhiteSpace(t))
      return t;
    var src = r.Source ?? string.Empty;
    if (string.IsNullOrWhiteSpace(src)) return "(sem titulo)";
    var norm = src.Replace('\\', '/').TrimEnd('/');
    var slash = norm.LastIndexOf('/');
    return slash >= 0 && slash < norm.Length - 1 ? norm[(slash + 1)..] : norm;
  }

  private static string Truncate(string content, int max)
  {
    if (string.IsNullOrEmpty(content)) return string.Empty;
    var flat = content.Replace("\r", " ").Replace("\n", " ").Trim();
    return flat.Length <= max ? flat : flat[..max] + "…";
  }

  private static string ParseStyle(string? mode)
    => !string.IsNullOrWhiteSpace(mode) && Styles.Contains(mode.Trim().ToLowerInvariant())
      ? mode.Trim().ToLowerInvariant()
      : "direct";
}
