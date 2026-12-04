using MediatR;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

/// <summary>A sessao do harness assume uma ISSUE: cadastra a atividade e inicia a execucao.</summary>
public record StartHarnessActivityCommand(
  string IssueKey,
  Guid ProjectId,
  Guid ActorUserId,
  string? ActorEmail) : IRequest<HarnessActivityDto>;

/// <summary>Atividade assumida pela sessao do harness.</summary>
/// <param name="Created">A atividade foi cadastrada agora (falso = ja existia).</param>
/// <param name="WorkflowChanged">A atividade existia com outro workflow e passou para Harness.</param>
/// <param name="ExecutionReused">Ja havia execucao do harness aberta para ela, e foi retomada.</param>
public record HarnessActivityDto(
  string ActivityId,
  string ExecutionId,
  string IssueKey,
  string Title,
  string? Url,
  string? IssueType,
  string? Status,
  int Attachments,
  bool Created,
  bool WorkflowChanged,
  bool ExecutionReused);

/// <summary>
/// Inicio de atividade pela sessao do harness (CLI ou chat do editor), sem escolha de workflow:
/// a sessao informa a ISSUE e daqui sai a atividade cadastrada no projeto ativo com o workflow
/// Harness e a execucao conduzida pela CLI, ja em andamento. E o que libera a escrita na sessao.
///
/// <para>Atividade que ja existe no projeto passa para o workflow Harness, porque e o harness que a
/// executa a partir de agora. Execucao do harness ja aberta e retomada, nao duplicada. Execucao do
/// Portal em andamento barra: as duas escreveriam no mesmo repositorio.</para>
///
/// <para>O inicio nao indexa nem consulta o RAG: o indice e mantido pelo modulo de conhecimento, e a
/// sessao o consulta quando precisa.</para>
/// </summary>
public class StartHarnessActivityCommandHandler : IRequestHandler<StartHarnessActivityCommand, HarnessActivityDto>
{
  /// <summary>Estimativa de quem nao tem story points no Jira: a atividade exige maior que zero.</summary>
  private const decimal DefaultEstimate = 1m;

  private readonly IMediator _mediator;
  private readonly IJiraIssueService _jira;
  private readonly IWorkflowRepository _workflows;
  private readonly IActivityRepository _activities;
  private readonly IWorkflowExecutionRepository _executions;

  public StartHarnessActivityCommandHandler(
    IMediator mediator,
    IJiraIssueService jira,
    IWorkflowRepository workflows,
    IActivityRepository activities,
    IWorkflowExecutionRepository executions)
  {
    _mediator = mediator;
    _jira = jira;
    _workflows = workflows;
    _activities = activities;
    _executions = executions;
  }

  public async Task<HarnessActivityDto> Handle(StartHarnessActivityCommand command, CancellationToken ct)
  {
    if (command.ProjectId == Guid.Empty)
      throw new DomainException("Projeto ativo nao identificado: entre no Portal com um projeto selecionado.");

    var issue = await _jira.GetIssueAsync(command.IssueKey, ct);
    var harness = (await _workflows.FindAsync(new ActiveWorkflowSpecification(), ct)).FirstOrDefault(w => w.IsHarness)
      ?? throw new DomainException("Workflow Harness nao cadastrado. Rode as migrations do orquestrador.");

    var activity = await _activities.GetByCodeAsync(issue.Key, ct);
    if (activity is not null && activity.ProjectId != command.ProjectId)
      throw new DomainException($"A atividade {issue.Key} pertence a outro projeto.");

    var created = false;
    var workflowChanged = false;
    if (activity is null)
    {
      await _mediator.Send(new CreateActivityCommand(
        new CreateActivityRequest(
          issue.Key,
          string.IsNullOrWhiteSpace(issue.Summary) ? issue.Key : issue.Summary,
          issue.Description ?? string.Empty,
          issue.Sprint ?? string.Empty,
          harness.Id.Value.ToString(),
          command.ProjectId.ToString(),
          issue.StoryPoints is > 0 ? issue.StoryPoints.Value : DefaultEstimate),
        command.ActorUserId), ct);
      activity = await _activities.GetByCodeAsync(issue.Key, ct)
        ?? throw new DomainException($"A atividade {issue.Key} nao foi encontrada depois do cadastro.");
      created = true;
    }
    else if (activity.WorkflowId.Value != harness.Id.Value)
    {
      activity.ChangeWorkflow(harness.Id, command.ActorUserId);
      await _activities.UpdateAsync(activity, ct);
      workflowChanged = true;
    }

    var execution = await _executions.FindOpenByActivityAsync(activity.Id.Value, ct);
    var reused = execution is not null;
    if (execution is not null && execution.Driver != EExecutionDriver.ExternalCli)
      throw new DomainException(
        $"A atividade {issue.Key} tem uma execucao em andamento no Portal (iniciada em "
        + $"{execution.StartedAt:dd/MM/yyyy HH:mm}). Acompanhe ou cancele no Portal antes de conduzi-la pelo harness.");

    if (execution is null)
    {
      await _mediator.Send(new RegisterExecutionTrackingCommand(
        activity.Id.Value, DateTime.UtcNow, command.ActorUserId.ToString(), command.ActorEmail), ct);
      execution = await _executions.FindOpenByActivityAsync(activity.Id.Value, ct)
        ?? throw new DomainException("A execucao do harness nao foi encontrada depois do registro.");
    }

    if (execution.Status != EExecutionStatus.Running)
    {
      execution.StartByExternalCli();
      await _executions.UpdateAsync(execution, ct);
      ActivityExecutionProjection.Apply(activity, execution);
      await _activities.UpdateAsync(activity, ct);
    }

    return new HarnessActivityDto(
      activity.Id.Value.ToString(),
      execution.Id.ToString(),
      issue.Key,
      activity.Title,
      issue.Url,
      issue.IssueType,
      issue.Status,
      issue.Attachments?.Count ?? 0,
      created,
      workflowChanged,
      reused);
  }
}
