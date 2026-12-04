using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

/// <summary>Mesmo subagente para o Backend no MAF e para a sessao integrada pelo gateway.</summary>
public sealed class MongoSpecialistRunner(IMongoReviewService reviews, IWorkflowExecutionRepository executions,
  IWorkflowRepository workflows, IAgentRepository agents, ISubAgentInvoker invoker,
  ILlmKeyResolver llms, IWorkspaceResolver workspaces, ICurrentUserService requester,
  IProjectSettingsRepository settings, IProductDatabaseEnvironments databases, IMongoSpecialistJobs jobs) : IMongoSpecialistRunner
{
  public async Task<string> RunAsync(Guid executionId, string task, CancellationToken ct)
  {
    await reviews.RequireAsync(executionId, [], ct);
    var execution = await executions.GetByIdAsync(executionId, ct) ?? throw new DomainException("Execucao ausente.");
    if (execution.ProjectId is not Guid projectId || !Guid.TryParse(execution.OwnerUserId, out var executionOwner))
      throw new DomainException("Revisao MongoDB exige projeto e usuario dono da execucao.");
    using var sessionUser = CliSessionUserScope.Begin(executionOwner, projectId);
    await jobs.PhaseAsync(executionId, "validando-configuracao-dev", ct);
    var environment = (await settings.GetByProjectAsync(projectId, ct))?.ProductDatabases
      .FirstOrDefault(e => e.IsActive && e.Environment == "dev")
      ?? throw new DomainException("Banco DEV nao cadastrado ou inativo no projeto da execucao.");
    await jobs.PhaseAsync(executionId, "testando-conexao-dev", ct);
    using (var probe = CancellationTokenSource.CreateLinkedTokenSource(ct))
    {
      probe.CancelAfter(TimeSpan.FromSeconds(40));
      Application.Interfaces.Data.ProductDatabaseConnectionTest connection;
      try { connection = await databases.TestAsync(projectId, "dev", probe.Token); }
      catch (OperationCanceledException) when (!ct.IsCancellationRequested)
      { throw new DomainException("Teste de leitura DEV excedeu 40 segundos; especialista ainda nao foi invocado."); }
      if (!connection.Ok) throw new DomainException($"Leitura DEV indisponivel: {connection.Message}");
    }
    await jobs.PhaseAsync(executionId, "resolvendo-tenant-base-dev", ct);
    if (string.IsNullOrWhiteSpace(environment.ReviewTenant))
      throw new DomainException("Informe o tenant base de revisao nas configuracoes de banco DEV do projeto.");
    var databaseSession = await databases.OpenAsync(projectId, "dev", ct);
    var reviewDatabase = databaseSession.IsControlDatabase(environment.ReviewTenant)
      ? databaseSession.ControlDatabase! : databaseSession.ResolveTenant(environment.ReviewTenant).Database;
    await jobs.PhaseAsync(executionId, "validando-leitura-tenant-dev", ct);
    using (var tenantProbe = CancellationTokenSource.CreateLinkedTokenSource(ct))
    {
      tenantProbe.CancelAfter(TimeSpan.FromSeconds(40));
      try { await databaseSession.Reader.ListCollectionsAsync(reviewDatabase, tenantProbe.Token); }
      catch (OperationCanceledException) when (!ct.IsCancellationRequested)
      { throw new DomainException("Teste de leitura do tenant base DEV excedeu 40 segundos; especialista nao invocado."); }
    }
    task += "\nMongoReviewTarget: " + JsonSerializer.Serialize(new {
      projectId, environment = "dev", server = "mongodb-dev", tenant = reviewDatabase, configuredTenant = environment.ReviewTenant,
      access = "read-only", credentials = "project-settings" });
    await jobs.PhaseAsync(executionId, "preparando-especialista", ct);
    var available = await agents.FindAsync(new ActiveAgentSpecification(), ct);
    var backend = available.FirstOrDefault(a => a.Name == "ExpertDeveloper" && (a.ProjectId is null || a.ProjectId == execution.ProjectId))
      ?? throw new DomainException("Agente Backend nao cadastrado.");
    var specialist = available.FirstOrDefault(a => a.Name == "MongoDbSpecialist" && (a.ProjectId is null || a.ProjectId == execution.ProjectId))
      ?? throw new DomainException("Especialista MongoDB nao cadastrado.");
    if (!backend.SubAgentIds.Contains(specialist.Id)) throw new DomainException("Especialista nao vinculado ao Backend.");
    var workflow = await workflows.GetByIdAsync(execution.WorkflowId, ct) ?? throw new DomainException("Workflow nao encontrado.");
    var step = workflow.Steps.FirstOrDefault(s => s.AgentName == "ExpertDeveloper");
    if (step is null)
    {
      workflow.AddStep(backend.Id, backend.Name, workflow.Steps.Count == 0 ? 1 : workflow.Steps.Max(s => s.Order) + 1);
      step = workflow.Steps.Last();
    }
    var owner = Guid.TryParse(execution.OwnerUserId, out var userId) ? new UserId(userId) : null;
    var workspace = execution.Workspace is { } recorded && Directory.Exists(recorded.RepositoryPath)
      ? recorded
      : await workspaces.ResolveAsync(execution.Id, execution.Projects,
      execution.Issue ?? execution.Activity ?? string.Empty, WorkspaceOwner(execution, owner), ct, execution.ProjectId);
    var llm = await llms.ResolveAsync(backend, null, ct: ct);
    await jobs.PhaseAsync(executionId, "executando-especialista", ct);
    return await invoker.InvokeAsync(new AgentExecutionRequest(backend,
      execution.Activity ?? execution.Issue ?? string.Empty,
      $"ISSUE: {execution.Issue}; ExecutionId: {execution.Id}; repositorios: {string.Join(", ", execution.Projects)}",
      execution.Projects.ToList(), workflow, step, new ComposedPromptContext(string.Empty, [], 0),
      llm, workspace, owner, execution.Id, ActivityId: execution.ActivityId, ProjectId: execution.ProjectId),
      specialist, task, ct);
  }

  /// <summary>
  /// De quem sao os caminhos dos repositorios. Revisao retroativa de execucao encerrada roda na maquina
  /// de quem pediu a revisao, e nao na de quem executou a atividade: o cadastro do dono aponta para pastas
  /// que podem nao existir aqui.
  /// </summary>
  private UserId? WorkspaceOwner(Domain.Aggregates.Workflow.WorkflowExecution execution, UserId? owner)
    => execution.IsInTerminalState && requester.UserId is Guid current ? new UserId(current) : owner;
}
