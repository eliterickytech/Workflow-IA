using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public partial class WorkflowExecution : AggregateRoot<Guid>
{
  public WorkflowId WorkflowId { get; private set; } = default!;

  /// <summary>Revisao de persistencia para impedir que dois gates sobrescrevam decisoes concorrentes.</summary>
  public long PersistenceRevision { get; private set; }

  public void SetPersistenceRevision(long revision) => PersistenceRevision = revision;
  public string? Sprint { get; private set; }
  public string? Activity { get; private set; }

  /// <summary>
  /// Tamanho estimado da atividade, denormalizado de <c>Activity.Estimate</c> no disparo
  /// (RIC-227, Frente 4).
  ///
  /// <para>O numero ja existia no cadastro e vinha do tracker, mas morria ali: nenhum agente
  /// enxergava o tamanho da demanda, e todos escreviam no mesmo nivel de profundidade. Um
  /// rename de uma palavra (estimate 1) consumiu 1h59 e uma mesa redonda de quatro
  /// especialistas. Serve de ANCORA — o Product Owner confirma ou contesta.</para>
  /// </summary>
  public decimal? Estimate { get; private set; }

  /// <summary>FK para `activities._id` (a demanda cadastrada). Substitui o
  /// campo `issue` legado. Toda execucao em tracking-only tem ActivityId.</summary>
  public Guid? ActivityId { get; private set; }

  /// <summary>Denormalizacao do `Activity.Code + " - " + Activity.Title` para
  /// listagens rapidas no dashboard sem lookup.</summary>
  public string? ActivityName { get; private set; }

  public string? WorkflowName { get; private set; }

  public string? Issue => ActivityName?.Split(" - ", 2)[0];
  public string? FinalVerdict { get; private set; }
  public string Context { get; private set; } = string.Empty;
  public EExecutionStatus Status { get; private set; }

  /// <summary>FK para `execution_statuses._id` (CSUUID). Derivado do enum `Status`
  /// via <see cref="ExecutionStatusCatalog"/> — nao tem campo backing, esta
  /// sempre em sincronia. Persistido no Mongo apenas para suportar joins/labels
  /// customizadas no dashboard (cor, descricao i18n).</summary>
  public Guid StatusId => ExecutionStatusCatalog.GetId(Status);

  /// <summary>Nome amigavel do status (derivado do enum). Denormalizado pra
  /// evitar lookup quando o dashboard quer mostrar `status: 'Em andamento'`.</summary>
  public string StatusName => ExecutionStatusCatalog.GetName(Status);

  /// <summary>FK para `projects._id` (HR-PEOPLEBUDGET). Setado pelo hook
  /// `track_activity.py start-activity --project-name "HR-PEOPLEBUDGET"`.
  /// Null se o projeto nao foi resolvido (ex.: nome desconhecido).</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>Nome do projeto denormalizado (HR-PEOPLEBUDGET). Persistido
  /// junto com ProjectId pra evitar lookup no dashboard.</summary>
  public string? ProjectName { get; private set; }

  /// <summary>Usuario dono da execucao (quem disparou/registrou). Usado para
  /// escopar a visibilidade: nao-admin so ve as proprias execucoes. Pode ser
  /// null em execucoes legadas, criadas antes deste campo existir.</summary>
  public string? OwnerUserId { get; private set; }

  /// <summary>Override do provider (AiProvider) para TODA a execucao (RIC-116,
  /// fluxo A): quando o usuario escolhe o provider no Portal ao disparar,
  /// sobrescreve o binding do agente em todos os steps. Referencia por Id (nunca
  /// por nome). Null = cada agente usa seu binding.</summary>
  public Guid? LlmProviderOverrideId { get; private set; }

  /// <summary>Rota de execucao escolhida para ESTA execucao (RIC-117):
  /// <c>"api"</c> (token do usuario) ou <c>"cli"</c> (sessao da CLI no host).
  /// Null = usa a politica global de <c>ExecutionRouteOptions.Mode</c>. Permite
  /// o usuario escolher o metodo quando o provider tem os dois prontos.</summary>
  public string? ExecutionRouteMode { get; private set; }
  public string? ClientRequestFingerprint { get; private set; }
  public string? OwnerEmail { get; private set; }

  public ExecutionWorkspaceInfo? Workspace { get; private set; }
  public string? ApprovalFeedback { get; private set; }
  public string? FailureReason { get; private set; }

  private List<string> _projects = new();
  public IReadOnlyCollection<string> Projects => _projects.AsReadOnly();

  private List<ExecutionStepResult> _steps = new();
  public IReadOnlyCollection<ExecutionStepResult> Steps => _steps.AsReadOnly();

  private List<ExecutionStepRun> _stepRuns = new();
  public IReadOnlyCollection<ExecutionStepRun> StepRuns => _stepRuns.AsReadOnly();

  private List<ExecutionPlannedStep> _plannedSteps = new();

  /// <summary>Snapshot dos steps do workflow fotografado no registro. Da o
  /// "esqueleto" da timeline (1 card por step) antes de qualquer stepRun existir.
  /// Order ja normalizada para decimal (35 -> 3.5) para casar com os stepRuns.</summary>
  public IReadOnlyCollection<ExecutionPlannedStep> PlannedSteps => _plannedSteps.AsReadOnly();

  private List<ExecutionActionResult> _actions = new();
  public IReadOnlyCollection<ExecutionActionResult> Actions => _actions.AsReadOnly();

  private List<ExecutionHealthWarning> _healthWarnings = new();

  /// <summary>Anomalias do fluxo detectadas durante a conducao — nao sao falhas
  /// (a execucao segue), mas o operador precisa ve-las ANTES de aprovar os gates
  /// seguintes. Nasceram da RIC-227: um workflow chegou ao parecer final sem que o
  /// passo de implementacao tivesse executado agente nenhum.</summary>
  public IReadOnlyCollection<ExecutionHealthWarning> HealthWarnings => _healthWarnings.AsReadOnly();

  private List<ExecutionArtifact> _artifacts = new();
  public IReadOnlyCollection<ExecutionArtifact> Artifacts => _artifacts.AsReadOnly();

  private List<ExecutionLoopIteration> _loopIterations = new();

  /// <summary>Travessias por aresta do grafo nesta execucao. Fica no aggregate
  /// (e nao no escopo do run) porque o escopo e recriado a cada retomada: um
  /// loop que passa por gate humano zeraria a contagem no resume.</summary>
  public IReadOnlyCollection<ExecutionLoopIteration> LoopIterations => _loopIterations.AsReadOnly();

  private List<ExecutionJoinState> _joinStates = new();

  /// <summary>Estado de convergencia de cada no de Join. Vive no aggregate pela
  /// mesma razao do contador de aresta: precisa sobreviver a pausa/retomada e a
  /// reentrancia de loop.</summary>
  public IReadOnlyCollection<ExecutionJoinState> JoinStates => _joinStates.AsReadOnly();

  public int TotalTokens { get; private set; }
  public decimal TotalCostUsd { get; private set; }
  public DateTime StartedAt { get; private set; }
  public DateTime? CompletedAt { get; private set; }

  /// <summary>
  /// Enquanto a execucao espera vaga na fila ela ainda NAO comecou, entao a duracao e zero.
  /// Sem isso, execucao enfileirada exibe um cronometro correndo desde a criacao — foi o que
  /// fez uma execucao orfa aparecer com "21:14:27" na tela (RIC-119).
  /// </summary>
  public TimeSpan Duration => IsQueued
    ? TimeSpan.Zero
    : CompletedAt.HasValue
      ? CompletedAt.Value - StartedAt
      : DateTime.UtcNow - StartedAt;

  /// <summary>Aguardando vaga: enfileirada para o worker e ainda sem dono.</summary>
  public bool IsQueued
    => Status == EExecutionStatus.Pending
    && (Driver == EExecutionDriver.Worker || Driver == EExecutionDriver.LocalWorker)
    && ClaimedBy == null;

  /// <summary>Quem dirige a execucao (modelo A pelo worker x modelo B por CLI externa).</summary>
  public EExecutionDriver Driver { get; private set; } = EExecutionDriver.Worker;

  public string? TargetMachineName { get; private set; }
  public string? TargetProcessUser { get; private set; }

  /// <summary>Identificacao do worker dono da execucao. Null enquanto ninguem reivindicou.</summary>
  public string? ClaimedBy { get; private set; }

  /// <summary>Instante da reivindicacao.</summary>
  public DateTime? ClaimedAt { get; private set; }

  /// <summary>
  /// Ultimo sinal de vida do dono. A posse tem PRAZO: sem isso, um processo morto guardaria a
  /// execucao para sempre e a readocao seria impossivel.
  /// </summary>
  public DateTime? ClaimHeartbeatAt { get; private set; }

  /// <summary>Natureza da falha; distingue interrupcao de infraestrutura de falha de execucao.</summary>
  public EExecutionFailureKind FailureKind { get; private set; } = EExecutionFailureKind.None;

  /// <summary>Instante em que entrou na fila. Null para execucao que nao passou pela fila.</summary>
  public DateTime? QueuedAt { get; private set; }

  private WorkflowExecution() { }

  /// <summary>
  /// Cria a execucao ENFILEIRADA (modelo A): o disparo apenas registra, e quem conduz e o worker.
  /// Difere de <see cref="Start(WorkflowId, string, string, string, List{string}, string?, string?, Guid?, Guid?, string?, Guid?, string?)"/>,
  /// que ja nasce em execucao — comportamento sincrono que dependia do request HTTP ficar aberto.
  /// </summary>
  public static WorkflowExecution Enqueue(
    WorkflowId workflowId,
    string sprint,
    string activity,
    string context,
    List<string> projects,
    string? ownerUserId = null,
    string? ownerEmail = null,
    Guid? activityId = null,
    Guid? projectId = null,
    string? projectName = null,
    Guid? llmProviderOverrideId = null,
    string? executionRouteMode = null,
    string? workflowName = null,
    IEnumerable<WorkflowStep>? plan = null,
    decimal? estimate = null,
    string? targetMachineName = null,
    Guid? requestId = null,
    string? clientRequestFingerprint = null)
  {
    var now = DateTime.UtcNow;
    var execution = new WorkflowExecution
    {
      Id = requestId ?? Guid.NewGuid(),
      ClientRequestFingerprint = clientRequestFingerprint,
      WorkflowId = workflowId,
      Sprint = sprint,
      Activity = activity,
      Context = context,
      Status = EExecutionStatus.Pending,
      Driver = string.IsNullOrWhiteSpace(targetMachineName) ? EExecutionDriver.Worker : EExecutionDriver.LocalWorker,
      TargetMachineName = targetMachineName?.Trim().ToUpperInvariant(),
      TargetProcessUser = string.IsNullOrWhiteSpace(targetMachineName) ? null : $"{Environment.UserDomainName}\\{Environment.UserName}".ToUpperInvariant(),
      OwnerUserId = ownerUserId,
      OwnerEmail = ownerEmail,
      ActivityId = activityId,
      ActivityName = activity,
      ProjectId = projectId,
      ProjectName = projectName,
      LlmProviderOverrideId = llmProviderOverrideId,
      ExecutionRouteMode = executionRouteMode,
      WorkflowName = workflowName,
      Estimate = estimate,
      QueuedAt = now,
      StartedAt = now,
    };
    execution._projects.AddRange(projects);

    if (plan is not null)
      execution.SnapshotPlan(plan);

    return execution;
  }

  public static WorkflowExecution Start(
    WorkflowId workflowId,
    string sprint,
    string activity,
    string context,
    List<string> projects,
    string? ownerUserId = null,
    string? ownerEmail = null,
    Guid? activityId = null,
    Guid? projectId = null,
    string? projectName = null,
    Guid? llmProviderOverrideId = null,
    string? executionRouteMode = null)
  {
    var execution = new WorkflowExecution
    {
      Id = Guid.NewGuid(),
      WorkflowId = workflowId,
      Sprint = sprint,
      Activity = activity,
      Context = context,
      Status = EExecutionStatus.Running,
      OwnerUserId = ownerUserId,
      OwnerEmail = ownerEmail,
      ActivityId = activityId,
      ActivityName = activity,
      ProjectId = projectId,
      ProjectName = projectName,
      LlmProviderOverrideId = llmProviderOverrideId,
      ExecutionRouteMode = executionRouteMode,
      StartedAt = DateTime.UtcNow
    };
    execution._projects.AddRange(projects);

    execution.AddDomainEvent(new WorkflowStartedEvent(
      workflowId, execution.Id, activity));

    return execution;
  }

  public static WorkflowExecution Start(
    WorkflowId workflowId,
    string sprint,
    string activity,
    List<string> projects)
    => Start(workflowId, sprint, activity, string.Empty, projects);

  /// <summary>
  /// Cria uma execucao apenas-tracking, sem invocar MAF orchestrator.
  /// Usada pelos hooks Python (track_activity.py) para registrar ciclo de
  /// vida de atividades do Claude Code. WorkflowId pode ser sintetico se
  /// o nome do workflow nao corresponder a um doc Workflow real.
  /// </summary>
  public static WorkflowExecution RegisterTracking(
    WorkflowId workflowId,
    Guid activityId,
    string activityName,
    string workflowName,
    DateTime? startedAt = null,
    string? ownerUserId = null,
    string? ownerEmail = null,
    Guid? projectId = null,
    string? projectName = null)
  {
    var execution = new WorkflowExecution
    {
      Id = Guid.NewGuid(),
      WorkflowId = workflowId,
      ActivityId = activityId,
      ActivityName = activityName,
      WorkflowName = workflowName,
      Status = EExecutionStatus.Pending,
      Driver = EExecutionDriver.ExternalCli,
      OwnerUserId = ownerUserId,
      OwnerEmail = ownerEmail,
      ProjectId = projectId,
      ProjectName = projectName,
      StartedAt = startedAt?.ToUniversalTime() ?? DateTime.UtcNow
    };

    execution.AddDomainEvent(new WorkflowStartedEvent(
      workflowId, execution.Id, activityName ?? activityId.ToString()));

    return execution;
  }

  /// <summary>Atribui o projeto pai da execucao. Replace, nao merge.</summary>
  public void SetProject(Guid? projectId, string? projectName)
  {
    ProjectId = projectId;
    ProjectName = string.IsNullOrWhiteSpace(projectName) ? null : projectName.Trim();
  }

  /// <summary>Transicao automatica Pending -> Running. Idempotente: se ja
  /// estiver em outro status (Running/Completed/Failed/etc), nao faz nada.</summary>
  private void EnsureRunning()
  {
    if (Status == EExecutionStatus.Pending)
      Status = EExecutionStatus.Running;
  }

  public void SetWorkspace(ExecutionWorkspaceInfo workspace)
  {
    Workspace = workspace;
  }

  /// <summary>
  /// Redefine os repositorios em que a execucao trabalha (RIC-227).
  ///
  /// Quem decide o impacto de uma atividade e o AGENTE ARQUITETO, durante o fluxo — a
  /// atividade normalmente nasce sem subprojeto declarado. Ate aqui a lista era fotografada
  /// no disparo e nunca mais mudava: mesmo depois de o Arquiteto dizer "isto e backend,
  /// repositorios Library e Management", as etapas seguintes continuavam sem repositorio
  /// nenhum e rodavam fora do destino.
  ///
  /// Devolve os nomes que passaram a valer, ja normalizados; lista vazia nao apaga o que
  /// existia (uma etapa que nao se pronuncia sobre impacto nao pode zerar a decisao anterior).
  /// </summary>
  public IReadOnlyCollection<string> ReplaceProjects(IEnumerable<string>? projects)
  {
    var normalized = (projects ?? Enumerable.Empty<string>())
      .Where(project => !string.IsNullOrWhiteSpace(project))
      .Select(project => project.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();

    if (normalized.Count == 0)
      return _projects.AsReadOnly();

    _projects.Clear();
    _projects.AddRange(normalized);

    return _projects.AsReadOnly();
  }

  /// <summary>
  /// Ordens dos passos em que a execucao esta parada esperando aprovacao (RIC-227).
  ///
  /// <para>Sao os passos que as ROTAS escolheram, nao os seguintes por numeracao. Sem isso a
  /// retomada deduzia onde continuar por "maior ordem concluida + 1" e descartava a decisao:
  /// medido em 05/08, o Product Owner declarou aderencia 100, a rota escolheu o Arquiteto
  /// (ordem 3), o gate parou o grafo e a retomada entrou na Mesa Redonda (ordem 2) porque 2
  /// vem depois de 1. Como todo passo do <c>sdd-simple</c> exige aprovacao, NENHUMA rota
  /// condicional sobrevivia a um gate.</para>
  ///
  /// <para>E uma COLECAO porque o grafo abre ramos em paralelo: com o Arquiteto declarando
  /// <c>scope = [backend, frontend]</c>, as duas rotas casam e param dois nos ao mesmo tempo
  /// (gates <c>step-4</c> e <c>step-5</c>). Guardar um escalar fazia o segundo no sobrescrever
  /// o primeiro e a retomada perdia um ramo inteiro — o especialista de frontend nunca
  /// rodava.</para>
  ///
  /// <para>Vazia em execucao que nunca parou num gate e nas anteriores a este campo — nesses
  /// casos a retomada volta a deduzir por ordem, que e o comportamento historico.</para>
  /// </summary>
  public List<int> AwaitingStepOrders { get; private set; } = new();

  /// <summary>Flag de "uma vez": setado por Approve() para o executor pular o
  /// gate de AwaitApproval no PROXIMO step que rodar. Consumido (zera) apos
  /// esse step. Garante o padrao "aprovar = passa 1 step, pausa proximo".</summary>
  public bool ApprovalBypassed { get; private set; }

  /// <summary>Quem pediu o cancelamento. Null quando ninguem pediu ou quando partiu do sistema.</summary>
  public Guid? CancelledBy { get; private set; }

  /// <summary>
  /// Ja houve trabalho nesta execucao. Distingue a PRIMEIRA posse (saiu da fila agora) de uma
  /// RETOMADA depois de gate — so na primeira o inicio conta da reivindicacao.
  /// </summary>
  private bool HasRunBefore => _stepRuns.Count > 0 || _steps.Count > 0;

  /// <summary>
  /// Estado do qual nao se volta. Cancelar o que ja terminou nao muda nada e apagaria o
  /// desfecho real — um "Concluida" virando "Cancelada" por um clique atrasado.
  /// </summary>
  public bool IsInTerminalState
    => Status is EExecutionStatus.Completed
      or EExecutionStatus.Failed
      or EExecutionStatus.Cancelled
      or EExecutionStatus.Rejected;
}
