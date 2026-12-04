using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

public class ExecuteActivityCommandHandler : IRequestHandler<ExecuteActivityCommand, ExecutionDto>
{
  private readonly IActivityRepository _activityRepository;
  private readonly IWorkflowRepository _workflowRepository;
  private readonly IWorkflowExecutionRepository _executionRepository;
  private readonly IUserRepository _userRepository;
  private readonly ISubProjectRepository _subProjectRepository;
  private readonly ILlmProviderReadinessService _readiness;
  private readonly Interfaces.ICurrentUserService _currentUser;

  public ExecuteActivityCommandHandler(
    IActivityRepository activityRepository,
    IWorkflowRepository workflowRepository,
    IWorkflowExecutionRepository executionRepository,
    IUserRepository userRepository,
    ISubProjectRepository subProjectRepository,
    ILlmProviderReadinessService readiness,
    Interfaces.ICurrentUserService currentUser)
  {
    _activityRepository = activityRepository;
    _workflowRepository = workflowRepository;
    _executionRepository = executionRepository;
    _userRepository = userRepository;
    _subProjectRepository = subProjectRepository;
    _readiness = readiness;
    _currentUser = currentUser;
  }

  public async Task<ExecutionDto> Handle(ExecuteActivityCommand command, CancellationToken ct)
  {
    var activity = await _activityRepository.GetByIdAsync(ActivityId.FromString(command.Id), ct)
      ?? throw new DomainException($"Atividade '{command.Id}' nao encontrada.");

    ActivitySquadAccessPolicy.EnsureCanAccess(activity, await _currentUser.GetSquadScopeAsync(ct));

    if (command.Request?.RequestId == Guid.Empty) throw new DomainException("RequestId nao pode ser vazio.");
    var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
      System.Text.Json.JsonSerializer.Serialize(new { command.Id, Request = command.Request, User = _currentUser.UserId }))));
    if (command.Request?.RequestId is Guid retryId && await _executionRepository.GetByIdAsync(retryId, ct) is { } previous)
      return await ReconcileAsync(activity, previous, fingerprint, ct);

    if (!activity.IsActive)
      throw new DomainException("Nao e permitido executar uma atividade inativa.");

    await EnsureNoOpenExecutionAsync(activity, ct);

    var workflow = await _workflowRepository.GetByIdAsync(activity.WorkflowId, ct)
      ?? throw new DomainException($"Workflow '{activity.WorkflowId.Value}' nao encontrado.");

    if (!workflow.IsActive)
      throw new DomainException("Nao e permitido executar uma atividade com workflow inativo.");

    if (workflow.IsHarness)
      throw new DomainException(
        "Esta atividade e conduzida pela sessao do harness (workflow Harness) e nao executa no servidor. "
        + "Continue pela CLI ou pelo chat do editor.");

    var projects = (command.Request?.Projects ?? new List<string>())
      .Where(project => !string.IsNullOrWhiteSpace(project))
      .Select(project => project.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();

    if (projects.Count == 0)
      projects = await ResolveProjectsFromActivityAsync(activity, ct);

    if (projects.Count == 0 && workflow.Steps.OrderBy(s => s.Order).FirstOrDefault()?.AgentName is "ExpertDeveloper" or "FrontendSpecialist" or "CodeReviewer")
      throw new DomainException("Selecione o subprojeto de destino antes de executar este workflow de desenvolvimento. O padrao do agente nao define o repositorio da atividade.");

    var userId = !string.IsNullOrWhiteSpace(command.Request?.UserId)
      ? UserId.FromString(command.Request!.UserId!)
      : null;

    if (projects.Count > 0 && userId is null)
      throw new DomainException("UserId e obrigatorio quando houver projetos gerenciados na execucao.");

    var context = string.IsNullOrWhiteSpace(command.Request?.Context)
      ? activity.Description
      : command.Request!.Context!.Trim();

    Guid? llmProviderId = Guid.TryParse(command.Request?.LlmProviderId, out var providerId)
      ? providerId
      : null;

    if (command.Request?.ExecutionChannel is { } requestedChannel && requestedChannel != "Local")
      throw new DomainException("Canal remoto exige executor e prontidao proprios. Nenhuma execucao local sera criada no lugar do canal solicitado.");

    if (llmProviderId is Guid chosenProvider)
      await _readiness.EnsureUsableAsync(new AiProviderId(chosenProvider), ct, command.Request?.ExecutionRouteMode);

    var user = userId is not null ? await _userRepository.GetByIdAsync(userId, ct) : null;

    var execution = WorkflowExecution.Enqueue(
      activity.WorkflowId,
      activity.Sprint,
      $"{activity.Code} - {activity.Title}",
      context,
      projects,
      ownerUserId: userId?.Value.ToString(),
      ownerEmail: user?.MembershipForProjectOrFirst(activity.ProjectId.ToString())?.Email ?? user?.PrimaryEmail,
      activityId: activity.Id.Value,
      projectId: activity.ProjectId,
      projectName: null,
      llmProviderOverrideId: llmProviderId,
      executionRouteMode: command.Request?.ExecutionRouteMode,
      workflowName: workflow.Name,
      plan: workflow.Steps,
      estimate: activity.Estimate,
      targetMachineName: Environment.MachineName,
      requestId: command.Request?.RequestId,
      clientRequestFingerprint: command.Request?.RequestId is null ? null : fingerprint);

    try { await _executionRepository.AddAsync(execution, ct); }
    catch (DuplicateExecutionException) when (command.Request?.RequestId is not null)
    {
      return await ReconcileAsync(activity, await _executionRepository.GetByIdAsync(execution.Id, ct)
        ?? throw new DomainException("Inicio concorrente ainda sem confirmacao. Consulte o mesmo RequestId; nao envie outro inicio."), fingerprint, ct);
    }

    ActivityExecutionProjection.Apply(activity, execution);
    await _activityRepository.UpdateAsync(activity, ct);

    return execution.ToDto();
  }

  private async Task<ExecutionDto> ReconcileAsync(Domain.Aggregates.Activity.Activity activity, WorkflowExecution execution, string fingerprint, CancellationToken ct)
  {
    if (execution.ClientRequestFingerprint != fingerprint)
      throw new DomainException("RequestId pertence a outra solicitacao. Nenhuma execucao adicional foi criada.");
    if (activity.LastExecutionStartedAt is null || activity.LastExecutionStartedAt <= execution.StartedAt)
    {
      ActivityExecutionProjection.Apply(activity, execution);
      await _activityRepository.UpdateAsync(activity, ct);
    }
    return execution.ToDto();
  }

  /// <summary>
  /// Deriva os projetos da execucao dos SUBPROJETOS DA ATIVIDADE (RIC-227, Frente 1).
  ///
  /// O disparo pelo Portal nunca mandou essa lista — o front so envia provider e rota —
  /// e o resultado era execucao sem repositorio: os agentes nao sabiam em que repo estavam
  /// trabalhando e chegavam a varrer o ecossistema inteiro atras do codigo. O dado sempre
  /// existiu no cadastro da atividade; faltava chegar na execucao.
  ///
  /// Uma lista explicita no request continua vencendo: quem chama por API sabendo o alvo
  /// nao pode ser sobrescrito pelo cadastro.
  /// </summary>
  /// <summary>
  /// Recusa o disparo quando a atividade ja tem execucao em aberto (RIC-227, Frente 6).
  ///
  /// <para>Em 03/08 a mesma atividade aceitou tres disparos, com duas CLIs trabalhando nela em
  /// paralelo: gastam token em dobro, escrevem no mesmo repositorio e a tela segue apenas a
  /// mais recente — a anterior continua rodando, invisivel. A mensagem diz COMO sair da
  /// situacao, porque so recusar deixaria o operador sem saida.</para>
  /// </summary>
  private async Task EnsureNoOpenExecutionAsync(
    Domain.Aggregates.Activity.Activity activity,
    CancellationToken ct)
  {
    var open = await _executionRepository.FindOpenByActivityAsync(activity.Id.Value, ct);
    if (open is null)
      return;

    var situacao = open.Status == Domain.Enums.EExecutionStatus.AwaitingApproval
      ? "parada aguardando aprovacao"
      : "em andamento";

    throw new DomainException(
      $"Esta atividade ja tem uma execucao {situacao} (iniciada em "
      + $"{open.StartedAt:dd/MM/yyyy HH:mm}). Acompanhe ou cancele a execucao atual antes de "
      + "disparar outra — duas execucoes da mesma atividade escrevem no mesmo repositorio.");
  }

  private async Task<List<string>> ResolveProjectsFromActivityAsync(
    Domain.Aggregates.Activity.Activity activity,
    CancellationToken ct)
  {
    var subProjectIds = activity.SubProjectIds;
    if (subProjectIds.Count == 0)
      return new List<string>();

    var all = await _subProjectRepository.GetAllAsync(ct);

    return all
      .Where(subProject => subProjectIds.Contains(subProject.Id.Value))
      .Select(subProject => subProject.Name)
      .Where(name => !string.IsNullOrWhiteSpace(name))
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();
  }
}
