using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Mappings;

// Cobre ExecutionMappings: ToDto(WorkflowExecution) com todas as colecoes-filhas,
// os ToDto dos filhos (StepResult/Workspace/Action/Artifact) e ToSummaryDto nos
// dois ramos de "step atual" (run aberto vs fallback ultimo iniciado).
public class ExecutionMappingsTests
{
  [Fact]
  public void Execution_ToDto_FullExecution_MapsAllCollectionsAndComputed()
  {
    var workflowId = new WorkflowId(Guid.NewGuid());
    var activityId = Guid.NewGuid();
    var projectId = Guid.NewGuid();
    var exec = WorkflowExecution.Start(
      workflowId, "sprint-1", "DRH-1 - Titulo", "Backend",
      new List<string> { "HR-PEOPLEBUDGET" },
      ownerUserId: "owner-1", ownerEmail: "owner@x.com",
      activityId: activityId, projectId: projectId, projectName: "HR-PEOPLEBUDGET");

    exec.SetWorkspace(new ExecutionWorkspaceInfo("/root", "/src", "/repo", "feature/x", "/artifacts", "/logs"));

    var agentId = new AgentId(Guid.NewGuid());
    exec.AddStepResult(agentId, "ProductOwner", 1, 100, 1.5m, "output do PO");

    var actionStart = DateTime.UtcNow.AddMinutes(-5);
    var actionEnd = DateTime.UtcNow.AddMinutes(-4);
    exec.AddActionResult("git", "branch", "ok", "criado", null, actionStart, actionEnd);

    exec.AddArtifact("spec.md", "data/out/spec.md", "markdown");

    var runStart = DateTime.UtcNow.AddMinutes(-3);
    exec.StartStepRun(agentId.Value, "ProductOwner", 1, runStart, projectId, "Worker", "cli");
    exec.EndStepRun(agentId.Value, "ProductOwner", 1, runStart.AddMinutes(1), 60, "resumo", 200, 2m);

    var wf = Workflow.Create("WF", "d", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    wf.AddStep(new AgentId(Guid.NewGuid()), "ProductOwner", 1, requiresApproval: true, timeoutMinutes: 30);
    wf.AddStep(new AgentId(Guid.NewGuid()), "Architect", 2, requiresApproval: false, timeoutMinutes: 30);
    exec.SnapshotPlan(wf.Steps);

    var dto = exec.ToDto();

    Assert.Equal(exec.Id.ToString(), dto.Id);
    Assert.Equal(workflowId.Value.ToString(), dto.WorkflowId);
    Assert.Equal("sprint-1", dto.Sprint);
    Assert.Equal("DRH-1 - Titulo", dto.Activity);
    Assert.Equal("Running", dto.Status);
    Assert.Equal("Backend", dto.Context);
    Assert.Single(dto.Projects);

    // Workspace (ramo preenchido).
    Assert.NotNull(dto.Workspace);
    Assert.Equal("/root", dto.Workspace!.RootPath);
    Assert.Equal("feature/x", dto.Workspace.WorkingBranch);
    Assert.Equal("/logs", dto.Workspace.LogsPath);

    // Steps (ExecutionStepResult.ToDto).
    Assert.Single(dto.Steps);
    Assert.Equal(agentId.Value.ToString(), dto.Steps[0].AgentId);
    Assert.Equal("ProductOwner", dto.Steps[0].AgentName);
    Assert.Equal(1, dto.Steps[0].StepOrder);
    Assert.Equal("output do PO", dto.Steps[0].Output);

    // Actions (ExecutionActionResult.ToDto).
    Assert.Single(dto.Actions);
    Assert.Equal("git", dto.Actions[0].ActionType);
    Assert.Equal("branch", dto.Actions[0].Target);
    Assert.Equal("ok", dto.Actions[0].Status);

    // Artifacts (ExecutionArtifact.ToDto).
    Assert.Single(dto.Artifacts);
    Assert.Equal("spec.md", dto.Artifacts[0].Name);
    Assert.Equal("markdown", dto.Artifacts[0].ArtifactType);

    // StepRuns.
    Assert.NotNull(dto.StepRuns);
    Assert.Single(dto.StepRuns!);
    Assert.Equal("ProductOwner", dto.StepRuns![0].AgentName);
    Assert.Equal(agentId.Value.ToString(), dto.StepRuns[0].AgentId);
    Assert.Equal(1m, dto.StepRuns[0].StepOrder);
    Assert.Equal("Worker", dto.StepRuns[0].SubProjectName);
    Assert.Equal("Cli", dto.StepRuns[0].ExecutionMode);
    Assert.NotNull(dto.StepRuns[0].EndedAt);

    // PlannedSteps (snapshot).
    Assert.NotNull(dto.PlannedSteps);
    Assert.Equal(2, dto.PlannedSteps!.Count);
    Assert.Equal(1m, dto.PlannedSteps[0].Order);
    Assert.Equal("ProductOwner", dto.PlannedSteps[0].AgentName);
    Assert.True(dto.PlannedSteps[0].RequiresApproval);
    Assert.Equal("Normal", dto.PlannedSteps[0].StepType);

    // Totais acumulados (step result + step run).
    Assert.Equal(300, dto.TotalTokens);
    Assert.Equal(3.5m, dto.TotalCostUsd);

    // FKs denormalizadas + status derivado.
    Assert.Equal(activityId.ToString(), dto.ActivityId);
    Assert.Equal(projectId.ToString(), dto.ProjectId);
    Assert.Equal("HR-PEOPLEBUDGET", dto.ProjectName);
    Assert.Equal("Em andamento", dto.StatusName);
    Assert.False(string.IsNullOrEmpty(dto.StatusId));
    Assert.Contains(":", dto.Duration);
  }

  [Fact]
  public void Execution_ToDto_Minimal_NullWorkspaceAndEmptyCollections()
  {
    var exec = WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "DRH-3 - Y", "basic");

    var dto = exec.ToDto();

    Assert.Null(dto.Workspace);
    Assert.Empty(dto.Steps);
    Assert.Empty(dto.Actions);
    Assert.Empty(dto.Artifacts);
    Assert.Empty(dto.StepRuns!);
    Assert.Empty(dto.PlannedSteps!);
    Assert.Equal("Pending", dto.Status);
    Assert.Equal("DRH-3 - Y", dto.ActivityName);
    Assert.Equal("basic", dto.WorkflowName);
    Assert.Null(dto.Sprint);
    Assert.Contains(":", dto.Duration);
  }

  [Fact]
  public void Execution_ToSummaryDto_WithOpenRun_UsesOpenAsCurrent()
  {
    var activityId = Guid.NewGuid();
    var exec = WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), activityId, "DRH-2 - X", "SDD",
      ownerUserId: "owner-2");

    exec.StartStepRun(null, "StepClosed", 1, DateTime.UtcNow.AddMinutes(-10));
    exec.EndStepRun(null, "StepClosed", 1, DateTime.UtcNow.AddMinutes(-9));
    exec.StartStepRun(null, "StepOpen", 2, DateTime.UtcNow.AddMinutes(-5));

    var summary = exec.ToSummaryDto();

    Assert.Equal(exec.Id.ToString(), summary.Id);
    Assert.Equal(activityId.ToString(), summary.ActivityId);
    Assert.Equal("DRH-2 - X", summary.ActivityName);
    Assert.Equal("SDD", summary.WorkflowName);
    Assert.Equal("Running", summary.Status);
    // Step atual = ultimo run aberto.
    Assert.Equal("StepOpen", summary.CurrentStepAgentId);
    Assert.Equal(2, summary.CurrentStepOrder);
    Assert.Equal(1, summary.StepsDone);
    Assert.Equal(2, summary.StepsTotal);
    Assert.Equal("owner-2", summary.OwnerUserId);
  }

  [Fact]
  public void Execution_ToSummaryDto_AllRunsClosed_FallsBackToLastStarted()
  {
    var exec = WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "DRH-4 - Z", "SDD");

    exec.StartStepRun(null, "First", 1, DateTime.UtcNow.AddMinutes(-10));
    exec.EndStepRun(null, "First", 1, DateTime.UtcNow.AddMinutes(-9));
    exec.StartStepRun(null, "Second", 2, DateTime.UtcNow.AddMinutes(-8));
    exec.EndStepRun(null, "Second", 2, DateTime.UtcNow.AddMinutes(-7));

    var summary = exec.ToSummaryDto();

    // Sem run aberto => fallback para o ultimo iniciado.
    Assert.Equal("Second", summary.CurrentStepAgentId);
    Assert.Equal(2, summary.CurrentStepOrder);
    Assert.Equal(2, summary.StepsDone);
    Assert.Equal(2, summary.StepsTotal);
  }

  /// <summary>Painel Workflow: a coluna ISSUE da tabela ao vivo mostrava o id da execucao
  /// porque o resumo nao trazia a ISSUE. Agora traz chave e titulo, separados do
  /// ActivityName ("CHAVE - Titulo").</summary>
  [Fact]
  public void Execution_ToSummaryDto_SplitsIssueKeyAndTitle()
  {
    var exec = WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "DRHOPERACAO-691 - [Hotfix] Ajuste - parte 2", "SDD");

    var summary = exec.ToSummaryDto();

    Assert.Equal("DRHOPERACAO-691", summary.Issue);
    Assert.Equal("[Hotfix] Ajuste - parte 2", summary.IssueTitle);
    Assert.Equal("DRHOPERACAO-691 · [Hotfix] Ajuste - parte 2", exec.IssueLabel());
  }

  [Fact]
  public void Execution_IssueLabel_WithoutTitle_FallsBackToKey()
  {
    var exec = WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "DRH-9", "SDD");

    var summary = exec.ToSummaryDto();

    Assert.Equal("DRH-9", summary.Issue);
    Assert.Null(summary.IssueTitle);
    Assert.Equal("DRH-9", exec.IssueLabel());
  }

  [Fact]
  public void Execution_IssueLabel_WithoutActivityName_FallsBackToIdPrefix()
  {
    var exec = WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "  ", "SDD");

    var summary = exec.ToSummaryDto();

    Assert.Null(summary.Issue);
    Assert.Null(summary.IssueTitle);
    Assert.Equal(exec.Id.ToString()[..8], exec.IssueLabel());
  }

  [Fact]
  public void Execution_ToSummaryDto_NoRuns_CurrentIsNull()
  {
    var exec = WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "DRH-5 - W", "basic");

    var summary = exec.ToSummaryDto();

    Assert.Null(summary.CurrentStepAgentId);
    Assert.Null(summary.CurrentStepOrder);
    Assert.Equal(0, summary.StepsDone);
    Assert.Equal(0, summary.StepsTotal);
  }

  /// <summary>RIC-131: o mapper parou de descartar Verdict/Fields/Feedback do
  /// resultado do step e passou a serializar as travessias por aresta.</summary>
  [Fact]
  public void Execution_ToDto_ExposesVerdictFieldsFeedbackAndLoopIterations()
  {
    var exec = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "s", "a", "Backend", new List<string>());

    var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
    {
      ["scope"] = new[] { "backend", "frontend" }
    };
    exec.AddStepResult(new AgentId(Guid.NewGuid()), "Architect", 1, 10, 0.1m, "out",
      EStepVerdict.Adjust, fields, "faltou tratar o caso vazio");

    var from = Guid.NewGuid();
    var to = Guid.NewGuid();
    exec.RegisterEdgeTraversal(from, to);
    exec.RegisterEdgeTraversal(from, to);

    var dto = exec.ToDto();

    var step = Assert.Single(dto.Steps);
    Assert.Equal("Adjust", step.Verdict);
    Assert.Equal("faltou tratar o caso vazio", step.Feedback);
    Assert.Equal(new[] { "backend", "frontend" }, step.Fields!["scope"]);

    var edge = Assert.Single(dto.LoopIterations!);
    Assert.Equal(from.ToString(), edge.FromStepId);
    Assert.Equal(to.ToString(), edge.ToStepId);
    Assert.Equal(2, edge.Count);
  }

  [Fact]
  public void Execution_ToDto_PlannedSteps_CarryTopology()
  {
    var workflow = Workflow.Create("wf", "d", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());
    var fork = WorkflowStepId.CreateNew();
    var target = WorkflowStepId.CreateNew();
    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(fork, new AgentId(Guid.NewGuid()), "Architect", 1, EStepType.Normal, false, 30, 0, null, null, null, null,
        new[] { new WorkflowStepRoute("scope", EWorkflowRouteOperator.Contains, "backend", target) }),
      new WorkflowStepDraft(target, new AgentId(Guid.NewGuid()), "Dev", 2, EStepType.Normal, false, 30, 0, null, null, null, null),
    });

    var exec = WorkflowExecution.Start(new WorkflowId(Guid.NewGuid()), "s", "a", "Backend", new List<string>());
    exec.SnapshotPlan(workflow.Steps);

    var dto = exec.ToDto();

    var planned = dto.PlannedSteps!.First(p => p.Order == 1);
    Assert.Equal(fork.Value.ToString(), planned.StepId);
    var route = Assert.Single(planned.Routes!);
    Assert.Equal("scope", route.Field);
    Assert.Equal(target.Value.ToString(), route.TargetStepId);
  }

  [Fact]
  public void Execution_ToDto_ExposesIssueAndFailedStepRun()
  {
    var exec = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "s", "DRH-9 - Titulo", "Backend", new List<string>());
    exec.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 4);
    exec.Fail("boom");

    var dto = exec.ToDto();

    Assert.Equal("DRH-9", dto.Issue);
    var run = Assert.Single(dto.StepRuns!);
    Assert.True(run.Failed);
  }
}
