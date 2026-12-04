using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.RAG.Indexing;

public class MemoryDistiller : IRagMemoryDistiller
{
  private readonly IMongoCollection<ExecutionMemoryDocument> _executionMemories;
  private readonly IRagEmbeddingGenerator _embeddingService;
  private readonly RagMemorySettings _settings;
  private readonly ILogger<MemoryDistiller> _logger;

  public MemoryDistiller(
    IMongoDatabase database,
    IRagEmbeddingGenerator embeddingService,
    IOptions<RagMemorySettings> settings,
    ILogger<MemoryDistiller> logger)
  {
    _executionMemories = database.GetCollection<ExecutionMemoryDocument>("rag_execution_memories");
    _embeddingService = embeddingService;
    _settings = settings.Value;
    _logger = logger;
  }

  public async Task<MemoryDistillationResult> DistillAsync(
    WorkflowExecution execution,
    CancellationToken ct = default)
  {
    var activity = ResolveActivity(execution);
    var projects = ResolveProjects(execution);
    var changedFiles = await GetChangedFilesAsync(execution.Workspace?.RepositoryPath, ct);
    var moduleScope = ExtractModuleScope(changedFiles);
    var agents = execution.Steps
      .OrderBy(s => s.StepOrder)
      .Select(s => s.AgentName)
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();

    var buildSucceeded = HasSuccessfulAction(execution, "repository.build");
    var testsSucceeded = HasSuccessfulAction(execution, "repository.test");
    var humanApproved = !string.IsNullOrWhiteSpace(execution.ApprovalFeedback);
    var confidence = CalculateConfidence(execution.Status, buildSucceeded, testsSucceeded, humanApproved);
    var episodicContent = BuildEpisodicContent(execution, activity, projects, agents, changedFiles, buildSucceeded, testsSucceeded);

    var episodicDocument = new ExecutionMemoryDocument
    {
      Id = Guid.NewGuid(),
      ExecutionId = execution.Id,
      WorkflowId = execution.WorkflowId.Value,
      Title = $"Execution memory :: {activity}",
      Content = episodicContent,
      ProjectScope = projects.Select(Normalize).Distinct().ToList(),
      ModuleScope = moduleScope,
      Confidence = confidence,
      CreatedAt = DateTime.UtcNow,
      FreshUntil = DateTime.UtcNow.AddDays(_settings.EpisodicFreshnessDays),
      HumanApproved = humanApproved,
      Metadata = BuildMetadata(execution, activity, EKnowledgeLane.Episodic),
      Embedding = await SafeGenerateEmbeddingAsync(episodicContent, ct),
      Activity = activity,
      Status = execution.Status.ToString(),
      Agents = agents,
      ChangedFiles = changedFiles,
      BuildSucceeded = buildSucceeded,
      TestsSucceeded = testsSucceeded,
      ApprovalFeedback = execution.ApprovalFeedback,
      FailureReason = execution.FailureReason
    };

    await PreserveExecutionMemoryIdentityAsync(episodicDocument, ct);
    await _executionMemories.ReplaceOneAsync(
      x => x.ExecutionId == execution.Id,
      episodicDocument,
      new ReplaceOptions { IsUpsert = true },
      ct);

    return new MemoryDistillationResult(1, "Episodic=1");
  }

  /// <summary>
  /// Loads dedup candidates of the same workflow and returns the most similar document
  /// by in-memory cosine similarity when it exceeds the configured threshold. Discarded
  /// documents and documents without a comparable embedding are ignored.
  /// </summary>
  /// <typeparam name="TDocument">Reusable memory document type.</typeparam>
  /// <param name="collection">Target collection.</param>
  /// <param name="scopeFilter">Filter restricting the candidate set.</param>
  /// <param name="embedding">Embedding of the new document.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The most similar document above the threshold, or null.</returns>
  private async Task<TDocument?> FindMostSimilarAsync<TDocument>(
    IMongoCollection<TDocument> collection,
    FilterDefinition<TDocument> scopeFilter,
    float[] embedding,
    CancellationToken ct)
    where TDocument : KnowledgeMemoryDocumentBase
  {
    if (embedding.Length == 0)
      return null;

    var filter = Builders<TDocument>.Filter.And(
      scopeFilter,
      Builders<TDocument>.Filter.Ne(x => x.Discarded, true));

    var candidates = await collection
      .Find(filter)
      .Limit(Math.Max(1, _settings.DedupMaxCandidates))
      .ToListAsync(ct);

    TDocument? best = null;
    var bestSimilarity = 0.0;

    foreach (var candidate in candidates)
    {
      if (candidate.Embedding.Length != embedding.Length)
        continue;

      var similarity = CosineSimilarity(embedding, candidate.Embedding);
      if (similarity > bestSimilarity)
      {
        bestSimilarity = similarity;
        best = candidate;
      }
    }

    return bestSimilarity > _settings.DedupSimilarityThreshold ? best : null;
  }

  private static double CosineSimilarity(float[] a, float[] b)
  {
    var dot = 0.0;
    var normA = 0.0;
    var normB = 0.0;

    for (var i = 0; i < a.Length; i++)
    {
      dot += (double)a[i] * b[i];
      normA += (double)a[i] * a[i];
      normB += (double)b[i] * b[i];
    }

    if (normA == 0 || normB == 0)
      return 0;

    return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
  }

  /// <summary>
  /// Resolves the activity label: the in-memory Activity when present (MAF path) or
  /// the persisted ActivityName (tracking-only executions loaded for backfill).
  /// </summary>
  /// <param name="execution">Execution being distilled.</param>
  private static string ResolveActivity(WorkflowExecution execution)
    => execution.Activity ?? execution.ActivityName ?? string.Empty;

  /// <summary>
  /// Resolves the project scope: the in-memory Projects list when present (MAF path)
  /// or the persisted ProjectName (tracking-only executions loaded for backfill).
  /// </summary>
  /// <param name="execution">Execution being distilled.</param>
  private static List<string> ResolveProjects(WorkflowExecution execution)
  {
    if (execution.Projects.Count > 0)
      return execution.Projects.ToList();

    return string.IsNullOrWhiteSpace(execution.ProjectName)
      ? new List<string>()
      : new List<string> { execution.ProjectName! };
  }

  private async Task PreserveExecutionMemoryIdentityAsync(
    ExecutionMemoryDocument document,
    CancellationToken ct)
  {
    var existing = await _executionMemories
      .Find(x => x.ExecutionId == document.ExecutionId)
      .FirstOrDefaultAsync(ct);

    if (existing is not null)
    {
      document.Id = existing.Id;
      document.UpdatedAt = DateTime.UtcNow;
    }
  }

  private static bool HasSuccessfulAction(WorkflowExecution execution, string actionType)
  {
    return execution.Actions
      .Any(a => string.Equals(a.ActionType, actionType, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(a.Status, "Success", StringComparison.OrdinalIgnoreCase));
  }

  private static double CalculateConfidence(
    EExecutionStatus status,
    bool buildSucceeded,
    bool testsSucceeded,
    bool humanApproved)
  {
    var confidence = status == EExecutionStatus.Completed ? 0.45 : 0.2;

    if (buildSucceeded)
      confidence += 0.2;

    if (testsSucceeded)
      confidence += 0.2;

    if (humanApproved)
      confidence += 0.1;

    return Math.Min(0.98, confidence);
  }

  private static string BuildEpisodicContent(
    WorkflowExecution execution,
    string activity,
    IReadOnlyCollection<string> projects,
    IReadOnlyCollection<string> agents,
    IReadOnlyCollection<string> changedFiles,
    bool buildSucceeded,
    bool testsSucceeded)
  {
    var builder = new StringBuilder();
    var lastOutput = execution.Steps.OrderByDescending(s => s.StepOrder).FirstOrDefault()?.Output ?? string.Empty;

    builder.AppendLine($"Activity: {activity}");
    builder.AppendLine($"Status: {execution.Status}");
    builder.AppendLine($"Projects: {string.Join(", ", projects)}");
    builder.AppendLine($"Agents: {string.Join(", ", agents)}");
    builder.AppendLine($"BuildSucceeded: {buildSucceeded}");
    builder.AppendLine($"TestsSucceeded: {testsSucceeded}");
    builder.AppendLine($"HumanApproval: {!string.IsNullOrWhiteSpace(execution.ApprovalFeedback)}");

    if (!string.IsNullOrWhiteSpace(execution.FailureReason))
      builder.AppendLine($"FailureReason: {execution.FailureReason}");

    if (changedFiles.Count > 0)
      builder.AppendLine($"ChangedFiles: {string.Join(", ", changedFiles)}");

    if (!string.IsNullOrWhiteSpace(execution.Context))
    {
      builder.AppendLine("Context:");
      builder.AppendLine(Truncate(execution.Context, 1200));
    }

    if (!string.IsNullOrWhiteSpace(lastOutput))
    {
      builder.AppendLine("LastStepOutput:");
      builder.AppendLine(Truncate(lastOutput, 2200));
    }

    return builder.ToString().Trim();
  }

  private static Dictionary<string, string> BuildMetadata(
    WorkflowExecution execution,
    string activity,
    EKnowledgeLane lane)
  {
    return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["lane"] = lane.ToString(),
      ["workflowId"] = execution.WorkflowId.Value.ToString(),
      ["executionId"] = execution.Id.ToString(),
      ["status"] = execution.Status.ToString(),
      ["activity"] = activity
    };
  }

  private static string Normalize(string value)
    => value.Trim().ToLowerInvariant();

  private static List<string> ExtractModuleScope(IReadOnlyCollection<string> changedFiles)
  {
    return changedFiles
      .Select(file => file.Replace('\\', '/'))
      .Select(file => file.Split('/', StringSplitOptions.RemoveEmptyEntries))
      .Where(parts => parts.Length > 1)
      .Select(parts => parts[0].Trim().ToLowerInvariant())
      .Distinct()
      .Take(6)
      .ToList();
  }

  private async Task<float[]> SafeGenerateEmbeddingAsync(string content, CancellationToken ct)
  {
    try
    {
      return await _embeddingService.GenerateEmbeddingAsync(content, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Knowledge embedding generation failed. Falling back to exact-only retrieval.");
      return Array.Empty<float>();
    }
  }

  private static string Truncate(string content, int maxLength)
  {
    if (string.IsNullOrWhiteSpace(content) || content.Length <= maxLength)
      return content;

    return $"{content[..maxLength]}...";
  }

  private async Task<List<string>> GetChangedFilesAsync(string? repositoryPath, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(repositoryPath) || !Directory.Exists(repositoryPath))
      return new List<string>();

    try
    {
      using var process = new Process
      {
        StartInfo = new ProcessStartInfo
        {
          FileName = "git",
          Arguments = $"-C \"{repositoryPath}\" status --porcelain",
          RedirectStandardOutput = true,
          RedirectStandardError = true,
          UseShellExecute = false,
          CreateNoWindow = true
        }
      };

      process.Start();
      var stdout = await process.StandardOutput.ReadToEndAsync(ct);
      var stderr = await process.StandardError.ReadToEndAsync(ct);
      await process.WaitForExitAsync(ct);

      if (process.ExitCode != 0)
      {
        _logger.LogDebug("git status failed for knowledge distillation: {Error}", stderr);
        return new List<string>();
      }

      return stdout
        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Length > 3 ? line[3..].Trim() : line.Trim())
        .Where(line => !string.IsNullOrWhiteSpace(line))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogDebug(ex, "Could not inspect repository changes for knowledge distillation.");
      return new List<string>();
    }
  }
}
