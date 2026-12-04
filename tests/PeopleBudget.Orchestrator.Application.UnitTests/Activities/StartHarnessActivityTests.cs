using MediatR;
using PeopleBudget.Orchestrator.Application.Commands.Activities;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Activities;

/// <summary>
/// A sessao do harness assume a ISSUE sem escolher workflow: a atividade fica com o workflow
/// Harness e a execucao e conduzida pela CLI, ja em andamento.
/// </summary>
public class StartHarnessActivityTests
{
  private readonly Guid _projectId = Guid.NewGuid();
  private readonly Guid _actor = Guid.NewGuid();
  private readonly IMediator _mediator = Substitute.For<IMediator>();
  private readonly IJiraIssueService _jira = Substitute.For<IJiraIssueService>();
  private readonly IWorkflowRepository _workflows = Substitute.For<IWorkflowRepository>();
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly Workflow _harness = Workflow.Create("Harness", "d", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());
  private readonly Workflow _sdd = Workflow.Create("SDD - Fullstack", "d", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());
  private Activity? _stored;
  private WorkflowExecution? _open;

  public StartHarnessActivityTests()
  {
    _jira.GetIssueAsync("drh-9", Arg.Any<CancellationToken>()).Returns(new JiraIssueDto(
      "DRH-9", "Corrigir calculo", "descricao", "Sprint 5", "Em analise", 3m,
      Url: "https://jira/browse/DRH-9", IssueType: "Story",
      Attachments: [new JiraAttachmentDto("1", "tela.png", "image/png", 10, null, null)]));
    _workflows.FindAsync(Arg.Any<ActiveWorkflowSpecification>(), Arg.Any<CancellationToken>()).Returns([_sdd, _harness]);
    _activities.GetByCodeAsync("DRH-9", Arg.Any<CancellationToken>()).Returns(_ => _stored);
    _executions.FindOpenByActivityAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => _open);

    _mediator.Send(Arg.Any<CreateActivityCommand>(), Arg.Any<CancellationToken>()).Returns(ci =>
    {
      var r = ci.Arg<CreateActivityCommand>().Request;
      _stored = Activity.Create(r.Code, r.Title, r.Description, r.Sprint, WorkflowId.FromString(r.WorkflowId),
        Guid.Parse(r.ProjectId), null, _actor, r.Estimate);
      return (ActivityDto)null!;
    });
    _mediator.Send(Arg.Any<RegisterExecutionTrackingCommand>(), Arg.Any<CancellationToken>()).Returns(ci =>
    {
      _open = WorkflowExecution.RegisterTracking(_harness.Id, ci.Arg<RegisterExecutionTrackingCommand>().ActivityId, "DRH-9", "Harness");
      return (ExecutionDto)null!;
    });
  }

  private Task<HarnessActivityDto> Start() => new StartHarnessActivityCommandHandler(
      _mediator, _jira, _workflows, _activities, _executions)
    .Handle(new StartHarnessActivityCommand("drh-9", _projectId, _actor, "ana@totvs.com.br"), CancellationToken.None);

  [Fact]
  public async Task IssueNova_EhCadastradaComOWorkflowHarnessEExecucaoEmAndamento()
  {
    var result = await Start();

    Assert.True(result.Created);
    Assert.DoesNotContain(_open!.Actions, a => a.ActionType.StartsWith("knowledge.", StringComparison.Ordinal));
    Assert.Equal(_harness.Id.Value, _stored!.WorkflowId.Value);
    Assert.Equal("Corrigir calculo", _stored.Title);
    Assert.Equal(3m, _stored.Estimate);
    Assert.Equal(EExecutionStatus.Running, _open!.Status);
    Assert.Equal(EExecutionDriver.ExternalCli, _open.Driver);
    Assert.Equal((1, "https://jira/browse/DRH-9"), (result.Attachments, result.Url));
    await _executions.Received(1).UpdateAsync(_open, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AtividadeDeOutroWorkflow_PassaParaHarness()
  {
    _stored = Activity.Create("DRH-9", "T", "d", "S", _sdd.Id, _projectId, null, _actor, 2m);

    var result = await Start();

    Assert.False(result.Created);
    Assert.True(result.WorkflowChanged);
    Assert.Equal(_harness.Id.Value, _stored.WorkflowId.Value);
    await _mediator.DidNotReceive().Send(Arg.Any<CreateActivityCommand>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecucaoDoHarnessAberta_EhRetomadaSemDuplicar()
  {
    _stored = Activity.Create("DRH-9", "T", "d", "S", _harness.Id, _projectId, null, _actor, 2m);
    _open = WorkflowExecution.RegisterTracking(_harness.Id, _stored.Id.Value, "DRH-9", "Harness");
    _open.StartByExternalCli();

    var result = await Start();

    Assert.True(result.ExecutionReused);
    Assert.Equal(_open.Id.ToString(), result.ExecutionId);
    await _mediator.DidNotReceive().Send(Arg.Any<RegisterExecutionTrackingCommand>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecucaoDoPortalEmAndamento_Barra()
  {
    _stored = Activity.Create("DRH-9", "T", "d", "S", _sdd.Id, _projectId, null, _actor, 2m);
    _open = WorkflowExecution.Enqueue(_sdd.Id, "S", "DRH-9 - T", "c", ["backend"], activityId: _stored.Id.Value);

    var ex = await Assert.ThrowsAsync<DomainException>(Start);

    Assert.Contains("Portal", ex.Message);
  }

  [Fact]
  public async Task AtividadeDeOutroProjeto_Barra()
  {
    _stored = Activity.Create("DRH-9", "T", "d", "S", _sdd.Id, Guid.NewGuid(), null, _actor, 2m);

    await Assert.ThrowsAsync<DomainException>(Start);
  }

  [Fact]
  public async Task SemWorkflowHarnessCadastrado_PedeAMigration()
  {
    _workflows.FindAsync(Arg.Any<ActiveWorkflowSpecification>(), Arg.Any<CancellationToken>()).Returns([_sdd]);

    var ex = await Assert.ThrowsAsync<DomainException>(Start);

    Assert.Contains("migrations", ex.Message);
  }
}
