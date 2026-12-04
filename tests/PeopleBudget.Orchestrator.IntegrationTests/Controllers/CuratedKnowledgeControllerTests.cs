using System.Net;
using System.Net.Http.Json;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PeopleBudget.Orchestrator.API.Controllers.Knowledge;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

[Collection("Integration")]
public class CuratedKnowledgeControllerTests
{
  private readonly HttpClient _client;

  public CuratedKnowledgeControllerTests(CustomWebApplicationFactory factory)
    => _client = factory.CreateClient();

  [Theory]
  [InlineData("execution-memories")]
  [InlineData("solution-patterns")]
  [InlineData("playbooks")]
  public async Task List_ResolvesHandlersAndRepositories(string resource)
  {
    var response = await _client.GetAsync($"/api/{resource}");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var items = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement[]>();
    Assert.NotNull(items);
  }

  [Theory]
  [InlineData("solution-patterns")]
  [InlineData("playbooks")]
  public async Task GlobalAdmin_CanCreateReadArchiveAndRestore(string resource)
  {
    var response = await _client.PostAsJsonAsync($"/api/{resource}", new
    {
      title = $"Conhecimento {Guid.NewGuid()}", problem = "Problema", solution = "Solucao", steps = new[] { "Validar" }, sourceIssue = "RIC-282"
    });
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var created = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
    var id = created.GetProperty("id").GetString();
    var read = await _client.GetAsync($"/api/{resource}/{id}");
    Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/{resource}/{id}")).StatusCode);
    var restored = await _client.PutAsJsonAsync($"/api/{resource}/{id}", new { isActive = true });
    Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
    var body = await restored.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
    Assert.True(body.GetProperty("isActive").GetBoolean());
    Assert.Equal("RIC-282", body.GetProperty("sourceIssue").GetString());
  }

  [Theory]
  [InlineData("approve")]
  [InlineData("discard")]
  [InlineData("restore")]
  public async Task Curate_UnknownMemory_ReturnsNotFound(string action)
  {
    var response = await _client.PostAsync($"/api/execution-memories/{Guid.NewGuid()}/{action}", null);
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task Controllers_RejectWritesWithoutAdministratorClaims()
  {
    var mediator = Substitute.For<IMediator>();
    var context = new ControllerContext { HttpContext = new DefaultHttpContext() };
    var memories = new ExecutionMemoriesController(mediator) { ControllerContext = context };
    var playbooks = new PlaybooksController(mediator) { ControllerContext = context };
    var patterns = new SolutionPatternsController(mediator) { ControllerContext = context };

    Assert.IsType<ForbidResult>((await memories.Discard(Guid.NewGuid(), CancellationToken.None)).Result);
    Assert.IsType<ForbidResult>((await playbooks.Create(new CreatePlaybookRequest("Titulo", new[] { "Passo" }), CancellationToken.None)).Result);
    Assert.IsType<ForbidResult>((await patterns.Create(new CreateSolutionPatternRequest("Titulo", "Problema", "Solucao"), CancellationToken.None)).Result);
    Assert.Empty(mediator.ReceivedCalls());
  }
}
