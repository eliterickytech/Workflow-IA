using System.Globalization;
using System.Text;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public class Workflow : AggregateRoot<WorkflowId>, IProjectScoped
{
  public string Name { get; private set; } = default!;
  public string Description { get; private set; } = default!;
  public EWorkflowType Type { get; private set; }
  public EWorkflowContext Context { get; private set; }

  private List<WorkflowStep> _steps = new();
  public IReadOnlyCollection<WorkflowStep> Steps => _steps.AsReadOnly();

  /// <summary>Derivado: workflow exige aprovacao se QUALQUER step exige
  /// (gates sao definidos por step, nao pelo processo). Mantido como
  /// computed para compat de leitura — nao persistido.</summary>
  public bool RequiresApproval => HumanHandoffsRequired || _steps.Any(s => s.RequiresApproval);
  public bool HumanHandoffsRequired { get; private set; }

  public void RequireHumanHandoffs() => HumanHandoffsRequired = true;

  public bool UseRAG { get; private set; }
  public bool EnableCheckpoints { get; private set; }

  /// <summary>Fan-out concorrente (RIC-129). O runner MAF ja executa os ramos de
  /// um fan-out em paralelo; este opt-in controla o TETO de CLIs simultaneas por
  /// execucao: false (padrao) => 1 por vez (os ramos se revezam na CLI, seguro e
  /// efetivamente sequencial); true => ate o teto configurado (paralelo de
  /// verdade). A seguranca de estado (gate + persistencia serializada) vale nos
  /// dois modos. Ramos que escrevem em disco exigem false ate haver isolamento de
  /// workspace por ramo.</summary>
  public bool ParallelFanOut { get; private set; }

  public SemanticVersion Version { get; private set; } = default!;
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono do workflow (RIC-87). Null = catalogo compartilhado
  /// (visivel a todos os projetos; composto pelo MAF em qualquer projeto).</summary>
  public Guid? ProjectId { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }

  /// <summary>Auditoria de atualizacao (RIC-63): antes o Workflow so tinha
  /// CreatedAt/CreatedBy. UpdatedAt bumpa a cada mutacao; UpdatedBy via MarkUpdated.</summary>
  public DateTime UpdatedAt { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  /// <summary>Proveniencia de sync (RIC-63): amarra este doc ao arquivo .ai/ e
  /// habilita a deteccao de drift por hash. Null = nunca sincronizado.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  /// <summary>Titulo no catalogo de selecao: o proprio nome do workflow. Nao existe texto de
  /// catalogo digitado a parte, que envelhece e vira placeholder.</summary>
  public string CatalogTitle => Name;

  /// <summary>Quando usar: a descricao do cadastro, que e quem escreve o workflow que diz para
  /// que ele serve.</summary>
  public string CatalogUseWhen => Description;

  /// <summary>Fases no catalogo: os agentes do grafo, na ordem de execucao.</summary>
  public IReadOnlyList<string> CatalogPhases => _steps
    .OrderBy(s => s.Order)
    .Select(s => s.AgentName)
    .ToList();

  /// <summary>
  /// Identificador ESTAVEL do workflow no catalogo (RIC-254): <c>basic</c>, <c>middle</c>,
  /// <c>sdd-simple</c>. E a chave que skills, hooks e documentacao citam.
  ///
  /// <para>Gerada do nome na criacao e nunca mais alterada: renomear o workflow muda o nome de
  /// exibicao e preserva a chave que hooks e skills resolvem. Quando <c>sdd-simple</c> virou
  /// "SDD - Fullstack", <c>ma-hooks workflow_gates --workflow sdd-simple</c> parou de resolver
  /// e caiu em fail-safe com todos os gates ligados. Nome e para ler; chave e para resolver.</para>
  /// </summary>
  public string? CatalogKey { get; private set; }

  /// <summary>Chave do workflow Harness: a atividade conduzida pela sessao do harness (CLI ou chat
  /// do editor), sem MAF. Ele nao tem grafo e nao e opcao de execucao no Portal.</summary>
  public const string HarnessCatalogKey = "harness";

  /// <summary>Workflow Harness (ver <see cref="HarnessCatalogKey"/>).</summary>
  public bool IsHarness => string.Equals(CatalogKey, HarnessCatalogKey, StringComparison.Ordinal);

  private Workflow() { }

  public static Workflow Create(
    string name,
    string description,
    EWorkflowType type,
    EWorkflowContext context,
    Guid createdBy,
    bool useRAG = true,
    bool enableCheckpoints = true,
    bool parallelFanOut = false)
  {
    var workflow = new Workflow
    {
      Id = WorkflowId.CreateNew(),
      Name = name,
      Description = description,
      Type = type,
      Context = context,
      UseRAG = useRAG,
      EnableCheckpoints = enableCheckpoints,
      ParallelFanOut = parallelFanOut,
      Version = SemanticVersion.Initial,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy,
      UpdatedAt = DateTime.UtcNow
    };
    workflow.EnsureCatalogKey();
    return workflow;
  }

  /// <summary>Registra a proveniencia do ultimo sync (RIC-63): metadado de
  /// sincronizacao, nao alteracao de conteudo.</summary>
  public void SetProvenance(CatalogProvenance provenance)
  {
    Provenance = provenance;
  }

  /// <summary>Gera a chave do catalogo a partir do nome na criacao. Depois de gravada, a chave nao
  /// muda: e ela que hooks e skills citam.</summary>
  private void EnsureCatalogKey()
  {
    if (!string.IsNullOrWhiteSpace(CatalogKey)) return;
    CatalogKey = CatalogKeyFrom(Name);
  }

  /// <summary>Chave ASCII minuscula do nome: sem acento, separada por hifen, sem simbolos.
  /// <c>"SDD - Fullstack"</c> vira <c>sdd-fullstack</c>; <c>"Basico Frontend"</c>, <c>basico-frontend</c>.</summary>
  public static string CatalogKeyFrom(string name)
  {
    var builder = new StringBuilder();
    foreach (var c in name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
    {
      if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
      if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
        builder.Append(c);
      else if (builder.Length > 0 && builder[^1] != '-')
        builder.Append('-');
    }
    var key = builder.ToString().TrimEnd('-');
    return key.Length == 0 ? "workflow" : key;
  }

  public void AddStep(
    AgentId agentId,
    string agentName,
    int order,
    bool requiresApproval = false,
    int timeoutMinutes = 30,
    EStepType stepType = EStepType.Normal,
    string? conditionalField = null,
    int maxRetries = 0,
    string? outputArtifactPath = null)
  {
    if (_steps.Any(s => s.Order == order))
      throw new DomainException($"Step order {order} already exists in workflow '{Name}'.");

    var step = new WorkflowStep(
      WorkflowStepId.CreateNew(),
      Id,
      agentId,
      agentName,
      order,
      requiresApproval,
      timeoutMinutes,
      stepType,
      outputArtifactPath,
      conditionalField,
      nextStepIdOnSuccess: null,
      nextStepIdOnFailure: null,
      maxRetries);

    _steps.Add(step);
  }

  /// <summary>Substitui TODO o grafo (steps + arestas) de forma atomica a partir
  /// de um rascunho vindo do builder. Os ids dos steps sao fornecidos pelo cliente
  /// (WorkflowStepId, CSUUID), permitindo que as arestas referenciem ids reais no
  /// mesmo payload. Valida ids/ordens unicos, arestas apontando para steps do
  /// proprio workflow e campo de roteamento em nos de condicao. Incrementa a
  /// versao. Tudo-ou-nada: so troca `_steps` apos as validacoes passarem.</summary>
  public void ReplaceGraph(IReadOnlyCollection<WorkflowStepDraft> steps)
  {
    if (steps is null || steps.Count == 0)
      throw new DomainException($"Workflow '{Name}' precisa de ao menos um step.");

    var ids = steps.Select(s => s.Id).ToList();
    if (ids.Distinct().Count() != ids.Count)
      throw new DomainException($"Ha steps com o mesmo id no workflow '{Name}'.");

    if (steps.Select(s => s.Order).Distinct().Count() != steps.Count)
      throw new DomainException($"Ha steps com a mesma ordem no workflow '{Name}'.");

    var idSet = ids.ToHashSet();
    var inDegree = BuildInDegree(steps);
    foreach (var s in steps)
    {
      if (s.NextStepIdOnSuccess is not null && !idSet.Contains(s.NextStepIdOnSuccess))
        throw new DomainException($"Aresta de sucesso do step '{s.Id.Value}' aponta para um step inexistente no workflow '{Name}'.");
      if (s.NextStepIdOnFailure is not null && !idSet.Contains(s.NextStepIdOnFailure))
        throw new DomainException($"Aresta de falha do step '{s.Id.Value}' aponta para um step inexistente no workflow '{Name}'.");
      if (s.StepType == EStepType.ConditionalRoute && string.IsNullOrWhiteSpace(s.ConditionalField))
        throw new DomainException($"Step de condicao '{s.Id.Value}' exige um campo de roteamento (conditionalField).");

      if (s.StepType == EStepType.Join && inDegree.GetValueOrDefault(s.Id) < 2)
        throw new DomainException($"Step de Join '{s.Id.Value}' precisa de ao menos duas arestas de entrada no workflow '{Name}'.");

      ValidateRoutes(s, idSet);
    }

    _steps = steps
      .OrderBy(s => s.Order)
      .Select(s =>
      {
        var step = new WorkflowStep(
          s.Id,
          Id,
          s.AgentId,
          s.AgentName ?? string.Empty,
          s.Order,
          s.RequiresApproval,
          s.TimeoutMinutes,
          s.StepType,
          s.OutputArtifactPath,
          s.ConditionalField,
          s.NextStepIdOnSuccess,
          s.NextStepIdOnFailure,
          s.MaxRetries);

        step.SetRoutes(s.Routes);
        step.SetJoinPolicy(s.StepType == EStepType.Join ? s.JoinPolicy ?? EJoinPolicy.AllOf : null);
        return step;
      })
      .ToList();

    Version = Version.Increment();
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>
  /// Conta arestas de entrada por step: hoje o grafo so conhece saidas, e o Join
  /// precisa saber quem aponta para ele. Soma as arestas de sucesso e falha e os
  /// alvos das rotas de todos os steps.
  /// </summary>
  private static Dictionary<WorkflowStepId, int> BuildInDegree(IReadOnlyCollection<WorkflowStepDraft> steps)
  {
    var inDegree = new Dictionary<WorkflowStepId, int>();

    void Bump(WorkflowStepId? target)
    {
      if (target is null)
        return;
      inDegree[target] = inDegree.GetValueOrDefault(target) + 1;
    }

    foreach (var step in steps)
    {
      Bump(step.NextStepIdOnSuccess);
      Bump(step.NextStepIdOnFailure);
      if (step.Routes is null)
        continue;
      foreach (var route in step.Routes)
        Bump(route.TargetStepId);
    }

    return inDegree;
  }

  /// <summary>
  /// Regras das arestas condicionais de um step. Rota orfa (alvo fora do
  /// workflow) e mais de uma default sao os dois erros que passariam silenciosos
  /// ate o runtime, entao morrem no save.
  /// </summary>
  private void ValidateRoutes(WorkflowStepDraft draft, HashSet<WorkflowStepId> idSet)
  {
    var routes = draft.Routes;
    if (routes is null || routes.Count == 0)
    {
      if (draft.StepType == EStepType.ConditionalRoute)
        throw new DomainException($"Step de condicao '{draft.Id.Value}' exige ao menos uma rota.");
      return;
    }

    if (routes.Count(route => route.IsDefault) > 1)
      throw new DomainException($"Step '{draft.Id.Value}' tem mais de uma rota default.");

    foreach (var route in routes)
    {
      if (!idSet.Contains(route.TargetStepId))
        throw new DomainException($"Rota do step '{draft.Id.Value}' aponta para um step inexistente no workflow '{Name}'.");

      if (route.MaxIterations < 0)
        throw new DomainException($"Rota do step '{draft.Id.Value}' tem MaxIterations negativo.");

      if (route.IsDefault)
        continue;

      if (route.IsVerdictRoute)
        continue;

      if (string.IsNullOrWhiteSpace(route.Field))
        throw new DomainException($"Rota nao-default do step '{draft.Id.Value}' exige um campo ou um veredito.");

      if (route.RequiresValue && string.IsNullOrWhiteSpace(route.Value))
        throw new DomainException($"Rota do step '{draft.Id.Value}' com operador '{route.Operator}' exige um valor de comparacao.");
    }
  }

  /// <summary>Define as arestas de um step (grafo por stepId). Valida que os
  /// alvos pertencem a este workflow. Ciclos sao permitidos (retry loops) —
  /// o executor tem guarda de iteracoes.</summary>
  public void SetStepTransitions(WorkflowStepId stepId, WorkflowStepId? onSuccess, WorkflowStepId? onFailure)
  {
    var step = _steps.FirstOrDefault(s => s.Id == stepId)
      ?? throw new DomainException($"Step '{stepId.Value}' not found in workflow '{Name}'.");

    if (onSuccess is not null && _steps.All(s => s.Id != onSuccess))
      throw new DomainException($"Success target '{onSuccess.Value}' not found in workflow '{Name}'.");

    if (onFailure is not null && _steps.All(s => s.Id != onFailure))
      throw new DomainException($"Failure target '{onFailure.Value}' not found in workflow '{Name}'.");

    step.SetTransitions(onSuccess, onFailure);
    UpdatedAt = DateTime.UtcNow;
  }

  public void Update(
    string name, string description, bool useRAG, bool enableCheckpoints, bool parallelFanOut = false)
  {
    Name = name;
    Description = description;
    UseRAG = useRAG;
    EnableCheckpoints = enableCheckpoints;
    ParallelFanOut = parallelFanOut;
    Version = Version.Increment();
    UpdatedAt = DateTime.UtcNow;
  }

  public void Deactivate()
  {
    IsActive = false;
    Version = Version.Increment();
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Define/limpa o projeto dono do workflow (RIC-87). Null = compartilhado.</summary>
  public void AssignProject(Guid? projectId, Guid updatedBy)
  {
    ProjectId = projectId;
    Version = Version.Increment();
    UpdatedAt = DateTime.UtcNow;
    if (updatedBy != default) UpdatedBy = updatedBy;
  }

  /// <summary>Marca uma atualizacao com o autor (RIC-63): usado pelo sync/portal
  /// para registrar quem escreveu. Guid.Empty preserva o UpdatedBy atual.</summary>
  public void MarkUpdated(Guid updatedBy)
  {
    UpdatedAt = DateTime.UtcNow;
    if (updatedBy != default)
      UpdatedBy = updatedBy;
  }
}

/// <summary>Rascunho de um step para reconstruir o grafo via
/// <see cref="Workflow.ReplaceGraph"/>. O `Id` vem do cliente (CSUUID) para que
/// as arestas (NextStepId*) referenciem ids reais no mesmo payload de save.</summary>
public record WorkflowStepDraft(
  WorkflowStepId Id,
  AgentId AgentId,
  string? AgentName,
  int Order,
  EStepType StepType,
  bool RequiresApproval,
  int TimeoutMinutes,
  int MaxRetries,
  string? ConditionalField,
  string? OutputArtifactPath,
  WorkflowStepId? NextStepIdOnSuccess,
  WorkflowStepId? NextStepIdOnFailure,
  IReadOnlyList<WorkflowStepRoute>? Routes = null,
  EJoinPolicy? JoinPolicy = null);
