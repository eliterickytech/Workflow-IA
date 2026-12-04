using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Api;

/// <summary>Parser puro do corpo de <c>GET /api/users/me/session-context</c> (RIC-236).</summary>
public class OrchestratorApiClientSessionContextTests
{
  private const string FullPayload = """
    {
      "user": {
        "id": "be577142-d017-46d6-9cff-8ded1411d998",
        "email": "pessoa@totvs.com.br",
        "displayName": "Pessoa Exemplo",
        "isGlobalAdmin": false
      },
      "squads": [{ "id": "sq1", "name": "Squad Alpha", "slug": "squad-alpha" }],
      "projects": [
        { "id": "p1", "name": "HR-PEOPLEBUDGET", "slug": "hr-peoplebudget", "role": "Desenvolvedor", "isActive": true },
        { "id": "p2", "name": "AppMeuRH", "slug": "appmeurh", "role": "Membro", "isActive": false }
      ],
      "activeProject": { "id": "p1", "name": "HR-PEOPLEBUDGET", "slug": "hr-peoplebudget", "role": "Desenvolvedor", "isActive": true },
      "subProjects": [
        { "id": "s1", "name": "AI", "displayName": "AI", "stackKey": "ai", "isDefault": true, "path": "C:\\Projetos\\hr-workflow-ai", "isKnowledgeBaseHub": true },
        { "id": "s2", "name": "FrontEnd", "displayName": null, "stackKey": "frontend", "isDefault": false, "path": null, "isKnowledgeBaseHub": false }
      ],
      "workflows": [
        { "id": "w1", "name": "basic", "title": "Workflow Basic", "useWhen": "Fluxo padrao", "phases": [], "isShared": true }
      ]
    }
    """;

  [Fact]
  public void ParsesEveryBlockOfTheContext()
  {
    var result = OrchestratorApiClient.ParseSessionContextPayload(FullPayload);

    Assert.True(result.IsAvailable);
    var context = result.Context!;
    Assert.Equal("Pessoa Exemplo", context.DisplayName);
    Assert.Equal(["Squad Alpha"], context.Squads);
    Assert.Equal(2, context.Projects.Count);
    Assert.Equal("HR-PEOPLEBUDGET", context.ActiveProject!.Name);
    Assert.Equal(2, context.SubProjects.Count);
    Assert.Single(context.Workflows);
  }

  [Fact]
  public void KeepsSubProjectWithoutLocalPath()
  {
    var result = OrchestratorApiClient.ParseSessionContextPayload(FullPayload);

    var frontend = result.Context!.SubProjects.Single(s => s.Name == "FrontEnd");
    Assert.Null(frontend.Path);
    Assert.False(frontend.IsKnowledgeBaseHub);
  }

  [Fact]
  public void SessionWithoutActiveProjectParsesAsNull()
  {
    var payload = """
      { "user": { "id": "u", "email": "e", "displayName": "d" }, "projects": [], "activeProject": null,
        "squads": [], "subProjects": [], "workflows": [] }
      """;

    var result = OrchestratorApiClient.ParseSessionContextPayload(payload);

    Assert.True(result.IsAvailable);
    Assert.Null(result.Context!.ActiveProject);
    Assert.Empty(result.Context.Projects);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("nao e json")]
  [InlineData("[]")]
  [InlineData("{\"projects\": []}")]
  public void MalformedBodyIsInvalidPayloadNotEmptyContext(string? raw)
  {
    var result = OrchestratorApiClient.ParseSessionContextPayload(raw);

    Assert.False(result.IsAvailable);
    Assert.Equal(ESessionContextFailure.InvalidPayload, result.Failure);
  }

  [Fact]
  public void DiscardsEntriesWithoutTheMinimumIdentification()
  {
    var payload = """
      { "user": { "id": "u", "email": "e", "displayName": "d" },
        "projects": [{ "id": "p1", "name": "", "slug": "x", "role": "r", "isActive": true }],
        "workflows": [{ "id": "w1", "name": "semtitulo", "title": "", "isShared": true }],
        "subProjects": [{ "id": "s1", "name": "", "path": null }],
        "squads": [{ "id": "sq", "name": "" }] }
      """;

    var result = OrchestratorApiClient.ParseSessionContextPayload(payload);

    Assert.True(result.IsAvailable);
    Assert.Empty(result.Context!.Projects);
    Assert.Empty(result.Context.Workflows);
    Assert.Empty(result.Context.SubProjects);
    Assert.Empty(result.Context.Squads);
  }
}
