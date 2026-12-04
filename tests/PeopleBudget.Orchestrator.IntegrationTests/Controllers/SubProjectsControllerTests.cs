using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

[Collection("Integration")]
public class SubProjectsControllerTests
{
  private readonly HttpClient _client;

  public SubProjectsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  private async Task<ProjectDto> CreateProjectAsync()
  {
    var request = new CreateProjectRequest(
      "Parent Project", "parent-project", "Parent for sub-projects");

    var response = await _client.PostAsJsonAsync("/api/projects", request);
    return (await response.Content.ReadFromJsonAsync<ProjectDto>())!;
  }

  [Fact]
  public async Task List_ReturnsOkAndEmptyList()
  {
    var response = await _client.GetAsync("/api/subprojects");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var subProjects = await response.Content.ReadFromJsonAsync<List<SubProjectDto>>();
    Assert.NotNull(subProjects);
  }

  [Fact]
  public async Task Create_ReturnsCreated()
  {
    var parent = await CreateProjectAsync();

    var request = new CreateSubProjectRequest(
      "Test SubProject", "test-subproject", "Integration test sub-project",
      parent.Id, null, "src/test");

    var response = await _client.PostAsJsonAsync("/api/subprojects", request);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var subProject = await response.Content.ReadFromJsonAsync<SubProjectDto>();
    Assert.NotNull(subProject);
    Assert.Equal("Test SubProject", subProject!.Name);
    Assert.Equal(parent.Id, subProject.ProjectId);
  }

  [Fact]
  public async Task GetById_AfterCreate_ReturnsSubProject()
  {
    var parent = await CreateProjectAsync();

    var request = new CreateSubProjectRequest(
      "GetById SubProject", "getbyid-sub", "GetById test",
      parent.Id, null, null);

    var createResponse = await _client.PostAsJsonAsync("/api/subprojects", request);
    var created = await createResponse.Content.ReadFromJsonAsync<SubProjectDto>();

    var getResponse = await _client.GetAsync($"/api/subprojects/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var subProject = await getResponse.Content.ReadFromJsonAsync<SubProjectDto>();
    Assert.Equal(created.Id, subProject!.Id);
  }

  [Fact]
  public async Task ListByProjectId_FiltersCorrectly()
  {
    var parent = await CreateProjectAsync();

    var request = new CreateSubProjectRequest(
      "Filtered SubProject", "filtered-sub", "Filter test",
      parent.Id, null, null);

    await _client.PostAsJsonAsync("/api/subprojects", request);

    var response = await _client.GetAsync($"/api/subprojects?projectId={parent.Id}");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var subProjects = await response.Content.ReadFromJsonAsync<List<SubProjectDto>>();
    Assert.NotNull(subProjects);
    Assert.All(subProjects!, sp => Assert.Equal(parent.Id, sp.ProjectId));
  }

  [Fact]
  public async Task Update_ReturnsOk()
  {
    var parent = await CreateProjectAsync();

    var createRequest = new CreateSubProjectRequest(
      "Update SubProject", "update-sub", "Before update",
      parent.Id, null, null);

    var createResponse = await _client.PostAsJsonAsync("/api/subprojects", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<SubProjectDto>();

    var updateRequest = new UpdateSubProjectRequest(
      "Updated SubProject", null, "After update", null, "new/path");

    var updateResponse = await _client.PutAsJsonAsync(
      $"/api/subprojects/{created!.Id}", updateRequest);

    Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
    var updated = await updateResponse.Content.ReadFromJsonAsync<SubProjectDto>();
    Assert.Equal("Updated SubProject", updated!.Name);
    Assert.Equal("new/path", updated.RepoPath);
  }

  [Fact]
  public async Task Deactivate_ReturnsOk()
  {
    var parent = await CreateProjectAsync();

    var createRequest = new CreateSubProjectRequest(
      "Deactivate Sub", "deactivate-sub", "To deactivate",
      parent.Id, null, null);

    var createResponse = await _client.PostAsJsonAsync("/api/subprojects", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<SubProjectDto>();

    var deleteResponse = await _client.DeleteAsync($"/api/subprojects/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    var deactivated = await deleteResponse.Content.ReadFromJsonAsync<SubProjectDto>();
    Assert.False(deactivated!.IsActive);
  }

  [Fact]
  public async Task AddInstruction_ReturnsOk()
  {
    var parent = await CreateProjectAsync();

    var createRequest = new CreateSubProjectRequest(
      "Instruction Sub", "instruction-sub", "Add instruction test",
      parent.Id, null, null);

    var createResponse = await _client.PostAsJsonAsync("/api/subprojects", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<SubProjectDto>();

    var instructionRequest = new AddSubProjectInstructionRequest(
      "build", "Build Instructions", "dotnet build && dotnet test", 1);

    var response = await _client.PostAsJsonAsync(
      $"/api/subprojects/{created!.Id}/instructions", instructionRequest);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var updated = await response.Content.ReadFromJsonAsync<SubProjectDto>();
    Assert.Single(updated!.Instructions);
    Assert.Equal("build", updated.Instructions[0].Category);
  }

  [Fact]
  public async Task AddDiagram_ReturnsOk()
  {
    var parent = await CreateProjectAsync();

    var createRequest = new CreateSubProjectRequest(
      "Diagram Sub", "diagram-sub", "Add diagram test",
      parent.Id, null, null);

    var createResponse = await _client.PostAsJsonAsync("/api/subprojects", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<SubProjectDto>();

    var diagramRequest = new AddSubProjectDiagramRequest(
      "Architecture", "graph TD; A-->B", "mermaid");

    var response = await _client.PostAsJsonAsync(
      $"/api/subprojects/{created!.Id}/diagrams", diagramRequest);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var updated = await response.Content.ReadFromJsonAsync<SubProjectDto>();
    Assert.Single(updated!.Diagrams);
    Assert.Equal("Architecture", updated.Diagrams[0].Name);
  }
}
