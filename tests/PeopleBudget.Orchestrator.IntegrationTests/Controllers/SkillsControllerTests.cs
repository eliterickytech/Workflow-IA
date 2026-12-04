using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

[Collection("Integration")]
public class SkillsControllerTests
{
  private readonly HttpClient _client;

  public SkillsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOkAndEmptyList()
  {
    var response = await _client.GetAsync("/api/skills");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var skills = await response.Content.ReadFromJsonAsync<List<SkillDto>>();
    Assert.NotNull(skills);
  }

  [Fact]
  public async Task Create_ReturnsCreated()
  {
    var request = new CreateSkillRequest(
      "Test Skill", null, "Integration test skill",
      ESkillCategory.Knowledge, null,
      new List<CreateSkillParameterRequest>());

    var response = await _client.PostAsJsonAsync("/api/skills", request);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var skill = await response.Content.ReadFromJsonAsync<SkillDto>();
    Assert.NotNull(skill);
    Assert.Equal("Test Skill", skill!.Name);
  }

  [Fact]
  public async Task GetById_AfterCreate_ReturnsSkill()
  {
    var request = new CreateSkillRequest(
      "GetById Skill", null, "GetById test",
      ESkillCategory.VCS, null,
      new List<CreateSkillParameterRequest>());

    var createResponse = await _client.PostAsJsonAsync("/api/skills", request);
    var created = await createResponse.Content.ReadFromJsonAsync<SkillDto>();

    var getResponse = await _client.GetAsync($"/api/skills/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var skill = await getResponse.Content.ReadFromJsonAsync<SkillDto>();
    Assert.Equal(created.Id, skill!.Id);
  }
}
