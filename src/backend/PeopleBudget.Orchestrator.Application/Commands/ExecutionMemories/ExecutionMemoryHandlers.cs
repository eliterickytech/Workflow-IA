using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.ExecutionMemories;

namespace PeopleBudget.Orchestrator.Application.Commands.ExecutionMemories;

/// <summary>
/// Leitura e curadoria das memorias de execucao. A memoria e PRODUZIDA pelo MAF ao fim de cada
/// execucao (<c>MemoryDistiller</c>); aqui nao se cria nem se edita conteudo, so se aprova,
/// descarta ou restaura. O escopo e ESTRITO pelo projeto da execucao de origem.
/// </summary>
public class ExecutionMemoryHandlers :
  IRequestHandler<ListExecutionMemoriesQuery, IReadOnlyList<ExecutionMemoryDto>>,
  IRequestHandler<GetExecutionMemoryByIdQuery, ExecutionMemoryDetailDto?>,
  IRequestHandler<CurateExecutionMemoryCommand, ExecutionMemoryDetailDto?>
{
  /// <summary>Alias aceito pelo <see cref="IRagMemoryCurator"/> para <c>rag_execution_memories</c>.</summary>
  public const string CuratorCollection = "execution_memories";

  private readonly IExecutionMemoryReader _reader;
  private readonly IRagMemoryCurator _curator;
  private readonly ICurrentUserService _currentUser;

  public ExecutionMemoryHandlers(
    IExecutionMemoryReader reader,
    IRagMemoryCurator curator,
    ICurrentUserService currentUser)
  {
    _reader = reader;
    _curator = curator;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<ExecutionMemoryDto>> Handle(ListExecutionMemoriesQuery q, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(q.ProjectId, ct);
    if (scope.IsEmpty)
      return Array.Empty<ExecutionMemoryDto>();

    var records = await _reader.ListAsync(scope, q.Limit, ct);
    return records.Where(r => scope.AllowsOwned(r.ProjectId)).Select(ToDto).ToList();
  }

  public async Task<ExecutionMemoryDetailDto?> Handle(GetExecutionMemoryByIdQuery q, CancellationToken ct)
  {
    var record = await LoadVisibleAsync(q.Id, q.ProjectId, ct);
    return record is null ? null : ToDetail(record);
  }

  public async Task<ExecutionMemoryDetailDto?> Handle(CurateExecutionMemoryCommand cmd, CancellationToken ct)
  {
    var record = await LoadVisibleAsync(cmd.Id, cmd.ProjectId, ct);
    if (record is null)
      return null;

    var updated = cmd.Action switch
    {
      ExecutionMemoryCuration.Approve => await _curator.ApproveAsync(CuratorCollection, record.Id, ct),
      ExecutionMemoryCuration.Discard => await _curator.DiscardAsync(CuratorCollection, record.Id, ct),
      ExecutionMemoryCuration.Restore => await _curator.RestoreAsync(CuratorCollection, record.Id, ct),
      _ => throw new ArgumentOutOfRangeException(nameof(cmd), cmd.Action, "Acao de curadoria desconhecida.")
    };
    if (!updated)
      return null;

    var reloaded = await _reader.GetByIdAsync(record.Id, ct);
    return reloaded is null ? null : ToDetail(reloaded);
  }

  private async Task<ExecutionMemoryRecord?> LoadVisibleAsync(Guid id, Guid? projectId, CancellationToken ct)
  {
    var record = await _reader.GetByIdAsync(id, ct);
    if (record is null)
      return null;

    var scope = await _currentUser.GetProjectScopeAsync(projectId, ct);
    return scope.AllowsOwned(record.ProjectId) ? record : null;
  }

  private static ExecutionMemoryDto ToDto(ExecutionMemoryRecord r) => new(
    r.Id.ToString(),
    r.ExecutionId.ToString(),
    r.ActivityId?.ToString(),
    r.Issue,
    r.ActivityName ?? (string.IsNullOrWhiteSpace(r.Activity) ? null : r.Activity),
    r.WorkflowName,
    r.ProjectId?.ToString(),
    r.ProjectName,
    r.Status,
    r.Agents,
    r.ModuleScope,
    r.ChangedFiles.Count,
    r.Confidence,
    r.BuildSucceeded,
    r.TestsSucceeded,
    r.HumanApproved,
    r.Discarded,
    !string.IsNullOrWhiteSpace(r.FailureReason),
    r.CreatedAt,
    r.UpdatedAt,
    r.FreshUntil);

  private static ExecutionMemoryDetailDto ToDetail(ExecutionMemoryRecord r) => new(
    ToDto(r),
    r.Title,
    r.Content,
    r.ChangedFiles,
    r.ApprovalFeedback,
    r.FailureReason);
}
