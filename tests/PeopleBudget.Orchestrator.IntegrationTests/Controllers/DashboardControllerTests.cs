using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Testes de integracao full-stack do DashboardController.
///
/// As tres agregacoes sao best-effort e resilientes a base vazia: com nenhuma
/// execucao/atividade cadastrada devolvem 200 com DTOs zerados/vazios (o ROI cai
/// no fallback de RoiOptions do appsettings quando roi_settings esta vazia).
/// </summary>
[Collection("Integration")]
public class DashboardControllerTests
{
  private readonly HttpClient _client;
  private readonly CustomWebApplicationFactory _factory;

  public DashboardControllerTests(CustomWebApplicationFactory factory)
  {
    _factory = factory;
    _client = factory.CreateClient();
  }

  private async Task<WorkflowExecution> SeedExecutionAsync(Guid projectId, string owner, string issue, Guid? activityId = null)
  {
    var execution = WorkflowExecution.RegisterTracking(
      WorkflowId.CreateNew(), activityId ?? Guid.NewGuid(), issue, "sdd-simple", DateTime.UtcNow.AddMinutes(-5),
      ownerUserId: owner, projectId: projectId);
    using var scope = _factory.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<IWorkflowExecutionRepository>().AddAsync(execution);
    return execution;
  }

  [Fact]
  public async Task Executions_ShowsAnActivityOnceWhenHarnessHasBeenResumedFourTimes()
  {
    var project = TestAuthHandler.Project.Id.Value;
    var activity = Guid.NewGuid();
    var ids = new HashSet<string>();
    for (var i = 0; i < 4; i++)
    {
      var execution = await SeedExecutionAsync(project, Guid.NewGuid().ToString(), "DRHOPERACAO-49 - Retomada", activity);
      ids.Add(execution.Id.ToString());
    }

    var response = await _client.GetAsync("/api/dashboard/executions?page=1&pageSize=100");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<PagedResult<ExecutionSummaryDto>>();
    Assert.Single(result!.Items.Where(item => ids.Contains(item.Id)));
  }

  /// <summary>Grade "Atividades do periodo": execucoes de qualquer dono do projeto ativo, e
  /// nenhuma de outro projeto.</summary>
  [Fact]
  public async Task Executions_ReturnsEveryOwnerOfActiveProjectAndNothingFromOtherProjects()
  {
    var activeProject = TestAuthHandler.Project.Id.Value;
    var tag = Guid.NewGuid().ToString("N")[..8];
    var mine = await SeedExecutionAsync(activeProject, Guid.NewGuid().ToString(), $"PNL-{tag}-1 - Minha");
    var colleague = await SeedExecutionAsync(activeProject, Guid.NewGuid().ToString(), $"PNL-{tag}-2 - Colega");
    var otherProject = await SeedExecutionAsync(Guid.NewGuid(), Guid.NewGuid().ToString(), $"PNL-{tag}-3 - Outro");

    var response = await _client.GetAsync("/api/dashboard/executions?page=1&pageSize=100");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var paged = await response.Content.ReadFromJsonAsync<PagedResult<ExecutionSummaryDto>>();
    Assert.NotNull(paged);
    var ids = paged!.Items.Select(i => i.Id).ToHashSet();
    Assert.Contains(mine.Id.ToString(), ids);
    Assert.Contains(colleague.Id.ToString(), ids);
    Assert.DoesNotContain(otherProject.Id.ToString(), ids);
    Assert.Equal(100, paged.PageSize);
  }

  [Fact]
  public async Task ExecutionDetail_OtherProject_ReturnsNotFound()
  {
    var other = await SeedExecutionAsync(Guid.NewGuid(), Guid.NewGuid().ToString(), "PNL-X - Outro projeto");

    var response = await _client.GetAsync($"/api/dashboard/executions/{other.Id}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task ExecutionDetail_ActiveProjectOtherOwner_ReturnsOk()
  {
    var exec = await SeedExecutionAsync(
      TestAuthHandler.Project.Id.Value, Guid.NewGuid().ToString(), "PNL-Y - Do colega");

    var response = await _client.GetAsync($"/api/dashboard/executions/{exec.Id}");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }

  [Fact]
  public async Task Metrics_ReturnsOkAndDto()
  {
    var response = await _client.GetAsync("/api/dashboard/metrics");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var metrics = await response.Content.ReadFromJsonAsync<DashboardMetricsDto>();
    Assert.NotNull(metrics);
    Assert.NotNull(metrics!.Kpis);
    Assert.NotNull(metrics.Executive);
    Assert.NotNull(metrics.ByWorkflow);
  }

  [Fact]
  public async Task Metrics_WithDateRange_ReturnsOk()
  {
    var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToString("O");
    var to = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc).ToString("O");

    var response = await _client.GetAsync(
      $"/api/dashboard/metrics?from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var metrics = await response.Content.ReadFromJsonAsync<DashboardMetricsDto>();
    Assert.NotNull(metrics);
  }

  [Fact]
  public async Task WeeklyActivity_ReturnsOkAndSevenDays()
  {
    var response = await _client.GetAsync("/api/dashboard/weekly-activity");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var weekly = await response.Content.ReadFromJsonAsync<WeeklyActivityDto>();
    Assert.NotNull(weekly);
    Assert.NotNull(weekly!.Days);
    // Sempre 7 pontos (segunda a domingo), mesmo sem dados.
    Assert.Equal(7, weekly.Days.Count);
  }

  [Fact]
  public async Task Activities_ReturnsOkAndDto()
  {
    var response = await _client.GetAsync("/api/dashboard/activities");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = await response.Content.ReadFromJsonAsync<ActivityDashboardDto>();
    Assert.NotNull(dto);
    Assert.NotNull(dto!.ByUser);
    Assert.NotNull(dto.Recent);
  }

  [Fact]
  public async Task DevelopmentTime_ReturnsOkAndDto()
  {
    var response = await _client.GetAsync("/api/dashboard/development-time");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = await response.Content.ReadFromJsonAsync<DevelopmentTimeDto>();
    Assert.NotNull(dto);
    Assert.NotNull(dto!.Items);
    Assert.True(dto.Items.Count <= 10);
  }

  [Fact]
  public async Task ExecutionDetail_NonExistent_ReturnsNotFound()
  {
    var response = await _client.GetAsync($"/api/dashboard/executions/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task ExecutionDetail_InvalidId_ReturnsBadRequest()
  {
    var response = await _client.GetAsync("/api/dashboard/executions/nao-e-guid");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }
}
