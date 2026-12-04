namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Padrao de solucao do projeto (tela Memoria &gt; Padroes de Solucao).</summary>
public record SolutionPatternDto(
  string Id,
  string? ProjectId,
  string Title,
  string Problem,
  string Solution,
  string? Applicability,
  IReadOnlyList<string> Tags,
  string? SourceIssue,
  string? SourceExecutionId,
  bool IsActive,
  DateTime CreatedAt,
  DateTime? UpdatedAt);

/// <summary>Criacao de padrao de solucao. O projeto e o ativo da sessao.</summary>
public record CreateSolutionPatternRequest(
  string Title,
  string Problem,
  string Solution,
  string? Applicability = null,
  IReadOnlyList<string>? Tags = null,
  string? SourceIssue = null,
  string? SourceExecutionId = null);

/// <summary>Edicao de padrao de solucao. <c>IsActive</c> reativa ou arquiva.</summary>
public record UpdateSolutionPatternRequest(
  string? Title = null,
  string? Problem = null,
  string? Solution = null,
  string? Applicability = null,
  IReadOnlyList<string>? Tags = null,
  string? SourceIssue = null,
  bool? IsActive = null);

/// <summary>Playbook do projeto (tela Memoria &gt; Playbooks).</summary>
public record PlaybookDto(
  string Id,
  string? ProjectId,
  string Title,
  string? Objective,
  string? Trigger,
  IReadOnlyList<string> Steps,
  IReadOnlyList<string> Tags,
  string? SourceIssue,
  string? SourceExecutionId,
  bool IsActive,
  DateTime CreatedAt,
  DateTime? UpdatedAt);

/// <summary>Criacao de playbook. O projeto e o ativo da sessao.</summary>
public record CreatePlaybookRequest(
  string Title,
  IReadOnlyList<string> Steps,
  string? Objective = null,
  string? Trigger = null,
  IReadOnlyList<string>? Tags = null,
  string? SourceIssue = null,
  string? SourceExecutionId = null);

/// <summary>Edicao de playbook. <c>IsActive</c> reativa ou arquiva.</summary>
public record UpdatePlaybookRequest(
  string? Title = null,
  string? Objective = null,
  string? Trigger = null,
  IReadOnlyList<string>? Steps = null,
  IReadOnlyList<string>? Tags = null,
  string? SourceIssue = null,
  bool? IsActive = null);

/// <summary>
/// Memoria de execucao na listagem (tela Memoria &gt; Memorias de Execucao): o resumo que o
/// distiller grava em <c>rag_execution_memories</c> ao fim de cada execucao, ligado a execucao
/// e a ISSUE de origem. Sem o conteudo, que vem no detalhe.
/// </summary>
public record ExecutionMemoryDto(
  string Id,
  string ExecutionId,
  string? ActivityId,
  string? Issue,
  string? ActivityName,
  string? WorkflowName,
  string? ProjectId,
  string? ProjectName,
  string Status,
  IReadOnlyList<string> Agents,
  IReadOnlyList<string> ModuleScope,
  int ChangedFilesCount,
  double Confidence,
  bool BuildSucceeded,
  bool TestsSucceeded,
  bool HumanApproved,
  bool Discarded,
  bool HasFailure,
  DateTime CreatedAt,
  DateTime? UpdatedAt,
  DateTime FreshUntil);

/// <summary>Detalhe de uma memoria de execucao: a listagem mais o conteudo destilado.</summary>
public record ExecutionMemoryDetailDto(
  ExecutionMemoryDto Summary,
  string Title,
  string Content,
  IReadOnlyList<string> ChangedFiles,
  string? ApprovalFeedback,
  string? FailureReason);
