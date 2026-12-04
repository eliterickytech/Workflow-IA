using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Activity;

/// <summary>
/// Atividade cadastrada por um usuario (CRUD via Portal Admin / `/api/activities`).
/// Persistida na collection `activities` (workflow-ai).
///
/// Um Activity e uma DEMANDA do produto (issue Jira / DRH-XXXX). Pode ter
/// 0..N <see cref="Workflow.WorkflowExecution"/> (execucoes) — cada
/// `start-activity` do hook cria 1 execucao referenciando esta Activity.
///
/// Multi-project: cada Activity vive em UM projeto pai (ProjectId obrigatorio,
/// FK -> projects). Os subprojetos impactados (`SubProjectIds`) podem ser
/// declarados na criacao OU atualizados depois pelo Architect quando o IMPACTO
/// estiver definido (Round 1 da Mesa Redonda no fluxo SDD).
/// </summary>
public class Activity : AggregateRoot<ActivityId>
{
  public string Code { get; private set; } = default!;
  public string Title { get; private set; } = default!;
  public string Description { get; private set; } = default!;
  public string Sprint { get; private set; } = default!;
  public WorkflowId WorkflowId { get; private set; } = default!;

  /// <summary>Estimativa da atividade (story point cru). A interpretacao
  /// (pontos/horas/dias) vem de <see cref="Configuration.EstimationRule"/>
  /// — quando importada do Jira, vem do campo "Story Points" da issue.
  /// Obrigatorio > 0 no cadastro.</summary>
  public decimal Estimate { get; private set; }

  /// <summary>FK obrigatoria para `projects._id` (qual produto da atividade).</summary>
  public Guid ProjectId { get; private set; }

  /// <summary>FKs opcionais para `projects.subProjects[]._id` (subprojetos sao
  /// filhos embutidos do aggregate Project — nao tem mais collection propria).
  /// Vazio se Architect ainda nao declarou IMPACTO. Todos devem pertencer ao
  /// mesmo <see cref="ProjectId"/> (invariante garantida na camada de aplicacao).
  /// Atualizavel via <see cref="SetSubProjects"/>.</summary>
  private List<ActivitySubProjectRef> _subProjectIds = new();
  /// <summary>Superficie publica: as FKs (Guid). Persistido como subdocs
  /// `{ _id, subProjectId, materializedPath?, cleanedAt? }` (cada elemento com _id proprio).</summary>
  public IReadOnlyCollection<Guid> SubProjectIds => _subProjectIds.Select(r => r.SubProjectId).ToList().AsReadOnly();

  /// <summary>Refs completas (com o rastro fisico da projecao por subprojeto).</summary>
  public IReadOnlyCollection<ActivitySubProjectRef> SubProjectRefs => _subProjectIds.AsReadOnly();

  /// <summary>Gate 1 (ADR-001 secao 7): o codigo desta ISSUE esta no PR.</summary>
  public bool CodeInPr { get; private set; }

  /// <summary>Gate 2: os artefatos produzidos pela atividade voltaram para o Mongo.</summary>
  public bool ArtifactsSynced { get; private set; }

  /// <summary>Gate 3: o conhecimento gerado pela atividade entrou no indice RAG.</summary>
  public bool RagIndexed { get; private set; }

  public bool IsActive { get; private set; }
  public DateTime CreatedAt { get; private set; }

  /// <summary>FK -> users._id. Persistido como BinData CSUUID (igual aos
  /// outros campos Guid do schema — projectId, subProjectIds, etc).</summary>
  public Guid CreatedBy { get; private set; }

  public DateTime? UpdatedAt { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  /// <summary>FK -> users._id (BinData CSUUID). Usuario responsavel/dono da atividade.</summary>
  public Guid? UserId { get; private set; }

  /// <summary>FK -> squads._id (BinData CSUUID). Equipe (squad) dona da atividade.</summary>
  public Guid? SquadId { get; private set; }

  public Guid? LastExecutionId { get; private set; }

  /// <summary>FK -> `execution_statuses._id` (BinData CSUUID). Status da ultima
  /// execucao referenciado pelo id do catalogo (<see cref="ExecutionStatusCatalog"/>),
  /// em vez do nome do enum em string. Null enquanto nao houver execucao.</summary>
  public Guid? LastExecutionStatusId { get; private set; }
  public DateTime? LastExecutionStartedAt { get; private set; }
  public DateTime? LastExecutionCompletedAt { get; private set; }
  /// <summary>FK -> users._id (BinData CSUUID). Usuario que disparou a ultima
  /// execucao. Null enquanto nao houver execucao.</summary>
  public Guid? LastExecutedBy { get; private set; }

  private Activity() { }

  public static Activity Create(
    string code,
    string title,
    string description,
    string sprint,
    WorkflowId workflowId,
    Guid projectId,
    IEnumerable<Guid>? subProjectIds,
    Guid createdBy,
    decimal estimate)
  {
    if (projectId == Guid.Empty)
      throw new ArgumentException("projectId required", nameof(projectId));
    if (createdBy == Guid.Empty)
      throw new ArgumentException("createdBy required", nameof(createdBy));
    if (estimate <= 0)
      throw new ArgumentException("estimate must be greater than zero", nameof(estimate));

    var activity = new Activity
    {
      Id = ActivityId.CreateNew(),
      Code = code.Trim(),
      Title = title.Trim(),
      Description = description?.Trim() ?? string.Empty,
      Sprint = sprint?.Trim() ?? string.Empty,
      WorkflowId = workflowId,
      ProjectId = projectId,
      Estimate = estimate,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy,
    };

    if (subProjectIds != null)
      activity._subProjectIds.AddRange(
        subProjectIds.Where(g => g != Guid.Empty).Distinct().Select(ActivitySubProjectRef.Create));

    return activity;
  }

  /// <summary>Atualizado pelo Architect quando IMPACTO for declarado. Replace.</summary>
  public void SetSubProjects(IEnumerable<Guid> subProjectIds, Guid updatedBy)
  {
    _subProjectIds.Clear();
    if (subProjectIds != null)
      _subProjectIds.AddRange(
        subProjectIds.Where(g => g != Guid.Empty).Distinct().Select(ActivitySubProjectRef.Create));
    UpdatedAt = DateTime.UtcNow;
    UpdatedBy = updatedBy;
  }

  /// <summary>Atualiza metadata basica (titulo/descricao/sprint/estimativa).</summary>
  public void UpdateInfo(string? title, string? description, string? sprint, decimal? estimate, Guid updatedBy)
  {
    if (!string.IsNullOrWhiteSpace(title)) Title = title.Trim();
    if (description != null) Description = description.Trim();
    if (sprint != null) Sprint = sprint.Trim();
    if (estimate.HasValue)
    {
      if (estimate.Value <= 0)
        throw new ArgumentException("estimate must be greater than zero", nameof(estimate));
      Estimate = estimate.Value;
    }
    UpdatedAt = DateTime.UtcNow;
    UpdatedBy = updatedBy;
  }

  /// <summary>Troca o workflow da atividade. Usado quando a ISSUE passa a ser conduzida pela sessao
  /// do harness: a atividade fica com o workflow Harness, que e quem de fato a executa.</summary>
  public void ChangeWorkflow(WorkflowId workflowId, Guid updatedBy)
  {
    WorkflowId = workflowId;
    UpdatedAt = DateTime.UtcNow;
    UpdatedBy = updatedBy;
  }

  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    UpdatedAt = DateTime.UtcNow;
    UpdatedBy = updatedBy;
  }

  /// <summary>Vincula a atividade a um usuario responsavel e a uma equipe (squad).</summary>
  public void AssignOwnership(Guid? userId, Guid? squadId, Guid updatedBy)
  {
    UserId = userId;
    SquadId = squadId;
    UpdatedAt = DateTime.UtcNow;
    UpdatedBy = updatedBy;
  }

  public void RegisterExecution(
    Guid executionId,
    EExecutionStatus status,
    DateTime startedAt,
    DateTime? completedAt,
    Guid? executedBy)
  {
    LastExecutionId = executionId;
    LastExecutionStatusId = ExecutionStatusCatalog.GetId(status);
    LastExecutionStartedAt = startedAt;
    LastExecutionCompletedAt = completedAt;
    LastExecutedBy = executedBy;
  }

  public void MarkCodeInPr(Guid actor)
  {
    CodeInPr = true;
    Touch(actor);
  }

  public void MarkArtifactsSynced(Guid actor)
  {
    ArtifactsSynced = true;
    Touch(actor);
  }

  public void MarkRagIndexed(Guid actor)
  {
    RagIndexed = true;
    Touch(actor);
  }

  /// <summary>Registra a projecao do subconjunto na raiz do subprojeto (ADR-001 secao 7).
  /// Exige que o subprojeto esteja declarado no IMPACTO da atividade.</summary>
  public void MarkSubProjectMaterialized(Guid subProjectId, string path, Guid actor)
  {
    if (string.IsNullOrWhiteSpace(path))
      throw new ArgumentException("path required", nameof(path));
    RequireRef(subProjectId).SetMaterialized(path.Trim());
    Touch(actor);
  }

  /// <summary>
  /// Registra a limpeza da pasta projetada do subprojeto. So permitida com os TRES
  /// gates satisfeitos (<see cref="CodeInPr"/> + <see cref="ArtifactsSynced"/> +
  /// <see cref="RagIndexed"/>); lanca listando o que falta.
  /// </summary>
  public void MarkSubProjectCleaned(Guid subProjectId, Guid actor)
  {
    var missing = new List<string>();
    if (!CodeInPr) missing.Add("codigo no PR");
    if (!ArtifactsSynced) missing.Add("artefatos sincronizados");
    if (!RagIndexed) missing.Add("RAG indexado");
    if (missing.Count > 0)
      throw new InvalidOperationException($"Limpeza bloqueada; gates faltantes: {string.Join(", ", missing)}.");

    RequireRef(subProjectId).SetCleaned(DateTime.UtcNow);
    Touch(actor);
  }

  private ActivitySubProjectRef RequireRef(Guid subProjectId)
    => _subProjectIds.FirstOrDefault(r => r.SubProjectId == subProjectId)
      ?? throw new InvalidOperationException(
        $"Subprojeto {subProjectId} nao esta declarado no IMPACTO da atividade {Code}.");

  private void Touch(Guid actor)
  {
    UpdatedAt = DateTime.UtcNow;
    UpdatedBy = actor;
  }
}
