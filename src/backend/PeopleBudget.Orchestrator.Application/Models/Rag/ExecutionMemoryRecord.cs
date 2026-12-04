using PeopleBudget.Orchestrator.Shared.Git;

namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>
/// Memoria de execucao lida de <c>rag_execution_memories</c>, ja ligada a execucao de origem
/// (projeto, atividade, ISSUE e workflow vem de <c>executions</c>). O documento da memoria
/// guarda o projeto so pelo NOME normalizado; o escopo por projeto sai do <c>projectId</c> da
/// execucao, que e a fonte da verdade. Sem embedding: a tela nao precisa do vetor.
/// </summary>
public record ExecutionMemoryRecord
{
  public Guid Id { get; init; }
  public Guid ExecutionId { get; init; }
  public Guid WorkflowId { get; init; }
  public string Title { get; init; } = string.Empty;
  public string Content { get; init; } = string.Empty;
  public string Activity { get; init; } = string.Empty;
  public string Status { get; init; } = string.Empty;
  public IReadOnlyList<string> Agents { get; init; } = Array.Empty<string>();
  public IReadOnlyList<string> ChangedFiles { get; init; } = Array.Empty<string>();
  public IReadOnlyList<string> ModuleScope { get; init; } = Array.Empty<string>();
  public bool BuildSucceeded { get; init; }
  public bool TestsSucceeded { get; init; }
  public string? ApprovalFeedback { get; init; }
  public string? FailureReason { get; init; }
  public double Confidence { get; init; }
  public bool HumanApproved { get; init; }
  public bool Discarded { get; init; }
  public DateTime CreatedAt { get; init; }
  public DateTime? UpdatedAt { get; init; }
  public DateTime FreshUntil { get; init; }

  /// <summary>Projeto da execucao de origem; nulo quando a execucao sumiu ou nao tinha projeto.</summary>
  public Guid? ProjectId { get; init; }
  public string? ProjectName { get; init; }
  public Guid? ActivityId { get; init; }

  /// <summary>Denormalizacao <c>Code - Title</c> da atividade, como gravada na execucao.</summary>
  public string? ActivityName { get; init; }
  public string? WorkflowName { get; init; }

  /// <summary>Chave da ISSUE: o trecho antes de " - " em <see cref="ActivityName"/>
  /// (mesma regra de <c>WorkflowExecution.Issue</c>), com a atividade da memoria de reserva.</summary>
  public string? Issue
  {
    get
    {
      var source = !string.IsNullOrWhiteSpace(ActivityName) ? ActivityName : Activity;
      if (string.IsNullOrWhiteSpace(source)) return null;
      var key = WorkingBranchName.IssueKeyOf(source);
      return key.Length == 0 ? null : key;
    }
  }
}
