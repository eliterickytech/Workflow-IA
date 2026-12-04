using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

[Collection("Integration")]
public class ProjectsControllerTests
{
  private readonly HttpClient _client;

  public ProjectsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOkAndEmptyList()
  {
    var response = await _client.GetAsync("/api/projects");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var projects = await response.Content.ReadFromJsonAsync<List<ProjectDto>>();
    Assert.NotNull(projects);
  }

  [Fact]
  public async Task Create_ReturnsCreated()
  {
    var request = new CreateProjectRequest(
      "Test Project", "test-project", "Integration test project");

    var response = await _client.PostAsJsonAsync("/api/projects", request);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var project = await response.Content.ReadFromJsonAsync<ProjectDto>();
    Assert.NotNull(project);
    Assert.Equal("Test Project", project!.Name);
    Assert.Equal("test-project", project.Slug);
  }

  [Fact]
  public async Task GetById_AfterCreate_ReturnsProject()
  {
    var request = new CreateProjectRequest(
      "GetById Project", "getbyid-project", "GetById test");

    var createResponse = await _client.PostAsJsonAsync("/api/projects", request);
    var created = await createResponse.Content.ReadFromJsonAsync<ProjectDto>();

    var getResponse = await _client.GetAsync($"/api/projects/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var project = await getResponse.Content.ReadFromJsonAsync<ProjectDto>();
    Assert.Equal(created.Id, project!.Id);
  }

  [Fact]
  public async Task Update_ReturnsOk()
  {
    var createRequest = new CreateProjectRequest(
      "Update Project", "update-project", "Before update");

    var createResponse = await _client.PostAsJsonAsync("/api/projects", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<ProjectDto>();

    var updateRequest = new UpdateProjectRequest(
      "Updated Project", "After update");

    var updateResponse = await _client.PutAsJsonAsync(
      $"/api/projects/{created!.Id}", updateRequest);

    Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
    var updated = await updateResponse.Content.ReadFromJsonAsync<ProjectDto>();
    Assert.Equal("Updated Project", updated!.Name);
    Assert.Equal("After update", updated.Description);
  }

  [Fact]
  public async Task Deactivate_ReturnsOk()
  {
    var createRequest = new CreateProjectRequest(
      "Deactivate Project", "deactivate-project", "To deactivate");

    var createResponse = await _client.PostAsJsonAsync("/api/projects", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<ProjectDto>();

    var deleteResponse = await _client.DeleteAsync($"/api/projects/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    var deactivated = await deleteResponse.Content.ReadFromJsonAsync<ProjectDto>();
    Assert.False(deactivated!.IsActive);
  }
}
