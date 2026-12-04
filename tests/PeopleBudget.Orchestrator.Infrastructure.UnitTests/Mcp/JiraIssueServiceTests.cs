using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

// Cobre a leitura de issue do Jira: validacao de chave, credenciais, mapeamento de
// status HTTP e o parse de summary/description/status/story points/sprint (objeto,
// selecao ACTIVE e string greenhopper "lossy" que busca o nome via Agile API).
public class JiraIssueServiceTests
{
  private readonly IMcpServerRepository _serverRepo = Substitute.For<IMcpServerRepository>();
  private readonly IConfiguration _config = Substitute.For<IConfiguration>();
  private readonly ISecretProtector _secrets = Substitute.For<ISecretProtector>();
  private readonly ILogger<JiraIssueService> _logger = Substitute.For<ILogger<JiraIssueService>>();

  public JiraIssueServiceTests()
    => _secrets.Unprotect(Arg.Any<string>()).Returns(ci => ci.Arg<string>());

  /// <summary>Servico com a credencial PESSOAL do usuario — o unico caminho que existe desde
  /// 07/08. O registro do catalogo segue mockado apenas para provar que ninguem mais o le.</summary>
  private JiraIssueService NewService(HttpMessageHandler handler)
  {
    _caller.GetForCurrentUserAsync(Arg.Any<CancellationToken>())
      .Returns(new CallerJiraTrackerCredential("https://jira.example.com", "token"));
    return new(_serverRepo, new HttpClient(handler), _config, _secrets, _logger, _caller);
  }

  private void ActiveJira()
    => _serverRepo.GetByNameAsync("jira", Arg.Any<CancellationToken>())
        .Returns(McpServerAggregate.Create("jira", "stdio", null, "https://jira.example.com"));

  private readonly ICallerJiraTrackerCredentials _caller = Substitute.For<ICallerJiraTrackerCredentials>();

  private JiraIssueService NewServiceWithCaller(HttpMessageHandler handler)
    => new(_serverRepo, new HttpClient(handler), _config, _secrets, _logger, _caller);

  /// <summary>Servico SEM credencial pessoal — o cenario em que nada pode sair.</summary>
  private JiraIssueService NewServiceWithoutCredential(HttpMessageHandler handler)
  {
    _caller.GetForCurrentUserAsync(Arg.Any<CancellationToken>())
      .Returns((CallerJiraTrackerCredential?)null);
    return NewServiceWithCaller(handler);
  }

  [Fact]
  public async Task GetIssueAsync_PersonalCredential_TakesPrecedenceOverSharedChain()
  {
    ActiveJira();
    _caller.GetForCurrentUserAsync(Arg.Any<CancellationToken>())
      .Returns(new CallerJiraTrackerCredential("https://jira.pessoal.example/", "pat-pessoal"));
    HttpRequestMessage? captured = null;
    var handler = new StubHandler(req =>
    {
      captured = req;
      return Ok("""{ "fields": { "summary": "Ok" } }""");
    });

    var dto = await NewServiceWithCaller(handler).GetIssueAsync("RIC-1");

    Assert.Equal("Ok", dto.Summary);
    Assert.Equal("jira.pessoal.example", captured!.RequestUri!.Host);
    Assert.Equal("pat-pessoal", captured.Headers.Authorization!.Parameter);
  }

  /// <summary>
  /// Sem credencial PESSOAL o servico falha — nao existe credencial compartilhada. Antes ele
  /// caia na apiKey do registro `jira` do catalogo, e quem nao tinha cadastro agia com a
  /// credencial de outra pessoa: autoria errada no Jira e trilha perdida.
  /// </summary>
  [Fact]
  public async Task GetIssueAsync_WithoutPersonalCredential_FailsInsteadOfUsingSomeoneElsesKey()
  {
    ActiveJira();
    _caller.GetForCurrentUserAsync(Arg.Any<CancellationToken>())
      .Returns((CallerJiraTrackerCredential?)null);
    var reached = false;
    var handler = new StubHandler(_ =>
    {
      reached = true;
      return Ok("{}");
    });

    var error = await Assert.ThrowsAsync<DomainException>(
      () => NewServiceWithCaller(handler).GetIssueAsync("RIC-1"));

    Assert.Contains("Configuracao pessoal", error.Message);
    Assert.False(reached, "nenhuma chamada pode sair sem credencial do proprio usuario");
  }

  [Fact]
  public async Task GetIssueAsync_NoPersonalAndNoSharedSource_Throws()
  {
    _serverRepo.GetByNameAsync("jira", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    _caller.GetForCurrentUserAsync(Arg.Any<CancellationToken>())
      .Returns((CallerJiraTrackerCredential?)null);

    await Assert.ThrowsAsync<DomainException>(
      () => NewServiceWithCaller(new StubHandler(_ => Ok("{}"))).GetIssueAsync("RIC-1"));
  }

  [Fact]
  public async Task GetIssueAsync_ConfigAndEnvAreIgnored_DatabaseIsTheOnlySource()
  {
    _serverRepo.GetByNameAsync("jira", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    _config["Jira:Host"].Returns("https://config.example.com");
    _config["JIRA_HOST"].Returns("https://env.example.com");
    _config["Jira:ApiToken"].Returns("token-config");
    _config["JIRA_API_TOKEN"].Returns("token-env");

    await Assert.ThrowsAsync<DomainException>(
      () => NewServiceWithoutCredential(new StubHandler(_ => Ok("{}"))).GetIssueAsync("RIC-1"));
  }

  // ==== Validacoes ====

  [Fact]
  public async Task GetIssueAsync_WithInvalidKey_Throws()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => Ok("{}"))).GetIssueAsync("chave-invalida com espaco"));
  }

  [Fact]
  public async Task GetIssueAsync_WithoutCredentials_Throws()
  {
    _serverRepo.GetByNameAsync("jira", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(
      () => NewServiceWithoutCredential(new StubHandler(_ => Ok("{}"))).GetIssueAsync("DRHX-1"));
  }

  [Fact]
  public async Task GetIssueAsync_WhenNotFound_Throws()
  {
    ActiveJira();

    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound))).GetIssueAsync("DRHX-1"));
  }

  [Fact]
  public async Task GetIssueAsync_OnServerError_Throws()
  {
    ActiveJira();

    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway))).GetIssueAsync("DRHX-1"));
  }

  // ==== Sucesso / parsing ====

  [Fact]
  public async Task GetIssueAsync_MapsSummaryDescriptionStatus()
  {
    ActiveJira();
    var json = """{ "fields": { "summary": "Titulo", "description": "Corpo", "status": { "name": "Em andamento" } } }""";

    var dto = await NewService(new StubHandler(_ => Ok(json))).GetIssueAsync("drhx-123");

    Assert.Equal("DRHX-123", dto.Key);  // normalizado (upper)
    Assert.Equal("Titulo", dto.Summary);
    Assert.Equal("Corpo", dto.Description);
    Assert.Equal("Em andamento", dto.Status);
    Assert.Null(dto.Sprint);
    Assert.Null(dto.StoryPoints);
  }

  [Fact]
  public async Task GetIssueAsync_ResolvesStoryPointsFromNumberCustomfield()
  {
    ActiveJira();
    var json = """{ "fields": { "summary": "S", "customfield_10026": 5 } }""";

    var dto = await NewService(new StubHandler(_ => Ok(json))).GetIssueAsync("DRHX-1");

    Assert.Equal(5m, dto.StoryPoints);
  }

  [Fact]
  public async Task GetIssueAsync_ResolvesStoryPointsFromStringCustomfield()
  {
    ActiveJira();
    var json = """{ "fields": { "summary": "S", "customfield_10006": "13" } }""";

    var dto = await NewService(new StubHandler(_ => Ok(json))).GetIssueAsync("DRHX-1");

    Assert.Equal(13m, dto.StoryPoints);
  }

  /// <summary>Trava a lista de candidatos. A RIC-255 trocou os campos (o correto no
  /// Jira da TOTVS e o 10006) e quebrou o teste acima, que usava um campo removido —
  /// a quebra so apareceu agora porque a suite da Infrastructure nao foi executada
  /// naquele PR. Este teste faz a proxima alteracao da lista ser deliberada.</summary>
  [Fact]
  public void StoryPointsFieldCandidates_ComecaPeloCampoDaInstanciaTotvs()
  {
    Assert.Equal("customfield_10006", JiraIssueService.StoryPointsFieldCandidates[0]);
    Assert.All(
      JiraIssueService.StoryPointsFieldCandidates,
      field => Assert.StartsWith("customfield_", field, StringComparison.Ordinal));
    Assert.Equal(
      JiraIssueService.StoryPointsFieldCandidates.Length,
      JiraIssueService.StoryPointsFieldCandidates.Distinct().Count());
  }

  [Fact]
  public async Task GetIssueAsync_ResolvesStoryPointsFromConfiguredFieldOverride()
  {
    ActiveJira();
    _config["Jira:StoryPointsField"].Returns("customfield_88888");
    var json = """{ "fields": { "summary": "S", "customfield_88888": 8 } }""";

    var dto = await NewService(new StubHandler(_ => Ok(json))).GetIssueAsync("DRHX-1");

    Assert.Equal(8m, dto.StoryPoints);
  }

  [Fact]
  public async Task GetIssueAsync_ResolvesSprintFromObjectCandidate_WithoutAgileFetch()
  {
    ActiveJira();
    var json = """
      { "fields": { "summary": "S", "customfield_10020": [ { "id": 5, "name": "Sprint 5", "state": "ACTIVE", "boardId": 1 } ] } }
      """;

    var dto = await NewService(new StubHandler(_ => Ok(json))).GetIssueAsync("DRHX-1");

    Assert.Equal("Sprint 5", dto.Sprint);
  }

  [Fact]
  public async Task GetIssueAsync_SelectsActiveSprintAmongMultiple()
  {
    ActiveJira();
    var json = """
      { "fields": { "summary": "S", "customfield_10020": [
        { "id": 1, "name": "Sprint Antiga", "state": "CLOSED", "boardId": 1 },
        { "id": 2, "name": "Sprint Ativa", "state": "ACTIVE", "boardId": 1 } ] } }
      """;

    var dto = await NewService(new StubHandler(_ => Ok(json))).GetIssueAsync("DRHX-1");

    Assert.Equal("Sprint Ativa", dto.Sprint);
  }

  [Fact]
  public async Task GetIssueAsync_ResolvesLossyGreenhopperSprintViaAgileApi()
  {
    ActiveJira();
    // String "greenhopper toString" (Jira DC) -> Lossy -> busca nome autoritativo na Agile API.
    var issueJson = """
      { "fields": { "summary": "S", "customfield_10020": [
        "com.atlassian.greenhopper.service.sprint.Sprint@1[id=42,rapidViewId=3,state=ACTIVE,name=Nome Truncado" ] } }
      """;
    var handler = new StubHandler(req =>
      req.RequestUri!.AbsolutePath.Contains("/rest/agile/1.0/sprint/")
        ? Ok("""{ "name": "Sprint Autoritativa" }""")
        : Ok(issueJson));

    var dto = await NewService(handler).GetIssueAsync("DRHX-1");

    Assert.Equal("Sprint Autoritativa", dto.Sprint);
  }

  [Fact]
  public async Task SearchIssuesAsync_MapsKeySummaryStatus()
  {
    ActiveJira();
    var json = """
      { "issues": [
        { "key": "RIC-1", "fields": { "summary": "Primeira", "status": { "name": "Done" } } },
        { "key": "RIC-2", "fields": { "summary": "Segunda" } } ] }
      """;

    var items = await NewService(new StubHandler(_ => Ok(json))).SearchIssuesAsync("project = RIC");

    Assert.Equal(2, items.Count);
    Assert.Equal("RIC-1", items[0].Key);
    Assert.Equal("Primeira", items[0].Summary);
    Assert.Equal("Done", items[0].Status);
    Assert.Equal("RIC-2", items[1].Key);
    Assert.Null(items[1].Status);
  }

  [Fact]
  public async Task SearchIssuesAsync_ClampsMaxResultsAndEncodesJql()
  {
    ActiveJira();
    HttpRequestMessage? captured = null;
    var handler = new StubHandler(req =>
    {
      captured = req;
      return Ok("""{ "issues": [] }""");
    });

    await NewService(handler).SearchIssuesAsync("project = RIC", 999);

    Assert.Contains("maxResults=100", captured!.RequestUri!.Query);
    Assert.Contains("project%20%3D%20RIC", captured.RequestUri!.Query);
  }

  [Fact]
  public async Task SearchIssuesAsync_WithBlankJql_Throws()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => NewServiceWithoutCredential(new StubHandler(_ => Ok("{}"))).SearchIssuesAsync("   "));
  }

  [Fact]
  public async Task SearchIssuesAsync_WithoutCredentials_Throws()
  {
    _serverRepo.GetByNameAsync("jira", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(
      () => NewServiceWithoutCredential(new StubHandler(_ => Ok("{}"))).SearchIssuesAsync("project = RIC"));
  }

  [Fact]
  public async Task SearchIssuesAsync_WhenJqlInvalid_SurfacesJiraErrorMessages()
  {
    ActiveJira();
    var errorBody = """{ "errorMessages": [ "Field 'foo' does not exist." ], "errors": {} }""";
    var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
    {
      Content = new StringContent(errorBody, Encoding.UTF8, "application/json")
    });

    var ex = await Assert.ThrowsAsync<DomainException>(
      () => NewService(handler).SearchIssuesAsync("foo = 1"));

    Assert.Contains("Field 'foo' does not exist.", ex.Message);
  }

  [Fact]
  public async Task SearchIssuesAsync_OnServerError_Throws()
  {
    ActiveJira();

    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway)))
        .SearchIssuesAsync("project = RIC"));
  }

  [Fact]
  public async Task AddCommentAsync_PostsToCommentEndpointAndMapsResponse()
  {
    ActiveJira();
    HttpRequestMessage? captured = null;
    string? sentBody = null;
    var handler = new StubHandler(req =>
    {
      if (req.RequestUri!.AbsolutePath.EndsWith("/myself", StringComparison.Ordinal))
        return Session();
      captured = req;
      sentBody = req.Content!.ReadAsStringAsync().Result;
      return Ok("""{ "id": "10001", "created": "2026-07-30T10:00:00.000-0300" }""");
    });

    var dto = await NewService(handler).AddCommentAsync("ric-1", "feito e validado");

    Assert.Equal(HttpMethod.Post, captured!.Method);
    Assert.Equal(SessionCookie, captured.Headers.GetValues("Cookie").Single());
    Assert.Equal("/rest/api/2/issue/RIC-1/comment", captured.RequestUri!.AbsolutePath);
    Assert.Contains("feito e validado", sentBody);
    Assert.Equal("10001", dto.Id);
    Assert.Equal("2026-07-30T10:00:00.000-0300", dto.Created);
  }

  [Fact]
  public async Task AddCommentAsync_WithInvalidKey_Throws()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => Ok("{}"))).AddCommentAsync("chave invalida", "corpo"));
  }

  [Fact]
  public async Task AddCommentAsync_WithBlankBody_Throws()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => Ok("{}"))).AddCommentAsync("RIC-1", "   "));
  }

  [Fact]
  public async Task AddCommentAsync_WhenIssueNotFound_Throws()
  {
    ActiveJira();

    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)))
        .AddCommentAsync("RIC-1", "corpo"));
  }

  [Fact]
  public async Task AddCommentAsync_OnServerError_Throws()
  {
    ActiveJira();

    await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)))
        .AddCommentAsync("RIC-1", "corpo"));
  }

  [Fact]
  public async Task GetIssueAsync_MapsLinkTypeAssigneeLabelsAndComments()
  {
    var handler = new StubHandler(_ => Ok("""
      { "key": "RIC-9", "fields": {
          "summary": "Resumo", "status": { "name": "Done" },
          "issuetype": { "name": "Story" }, "priority": { "name": "High" },
          "assignee": { "name": "ricardo", "displayName": "Ricardo P" },
          "labels": ["hotfix"],
          "comment": { "comments": [ { "id": "7", "author": { "displayName": "Ana" }, "created": "2026-10-01", "body": "ok" } ] } } }
      """));

    var dto = await NewService(handler).GetIssueAsync("ric-9");

    Assert.Equal("https://jira.example.com/browse/RIC-9", dto.Url);
    Assert.Equal("Story", dto.IssueType);
    Assert.Equal("High", dto.Priority);
    Assert.Equal("Ricardo P", dto.Assignee);
    Assert.Equal(["hotfix"], dto.Labels!);
    var comment = Assert.Single(dto.Comments!);
    Assert.Equal(("7", "Ana", "ok"), (comment.Id, comment.Author, comment.Body));
  }

  [Fact]
  public async Task SearchIssuesAsync_ReturnsLinkAndAssignee()
  {
    HttpRequestMessage? captured = null;
    var handler = new StubHandler(req =>
    {
      captured = req;
      return Ok("""{ "issues": [ { "key": "RIC-1", "fields": { "summary": "S", "status": { "name": "To Do" }, "issuetype": { "name": "Bug" }, "assignee": { "displayName": "Ana" }, "updated": "2026-10-10" } } ] }""");
    });

    var item = Assert.Single(await NewService(handler).SearchIssuesAsync("project = RIC"));

    Assert.Contains("fields=summary,status,issuetype,assignee,updated", captured!.RequestUri!.Query);
    Assert.Equal(("Bug", "Ana", "2026-10-10", "https://jira.example.com/browse/RIC-1"),
      (item.IssueType, item.Assignee, item.Updated, item.Url));
  }

  [Fact]
  public async Task AddWorklogAsync_PostsSecondsAndStartedWithOffsetInsideSession()
  {
    HttpRequestMessage? captured = null;
    string? sent = null;
    var handler = new StubHandler(req =>
    {
      if (req.RequestUri!.AbsolutePath.EndsWith("/myself", StringComparison.Ordinal))
        return Session();
      captured = req;
      sent = req.Content!.ReadAsStringAsync().Result;
      return Ok("""{ "id": "55", "author": { "name": "ricardo", "displayName": "Ricardo P" }, "started": "2026-05-21T08:00:00.000-0300", "timeSpentSeconds": 10800 }""");
    });

    var dto = await NewService(handler).AddWorklogAsync(
      "ric-1", 10800, new DateTimeOffset(2026, 5, 21, 8, 0, 0, TimeSpan.FromHours(-3)), "analise");

    Assert.Equal("/rest/api/2/issue/RIC-1/worklog", captured!.RequestUri!.AbsolutePath);
    Assert.Equal(SessionCookie, captured.Headers.GetValues("Cookie").Single());
    Assert.Contains("\"started\":\"2026-05-21T08:00:00.000-0300\"", sent);
    Assert.Contains("\"timeSpentSeconds\":10800", sent);
    Assert.Equal(("55", "ricardo", 10800), (dto.Id, dto.Author, dto.TimeSpentSeconds));
  }

  [Fact]
  public async Task AddWorklogAsync_WithoutTime_Throws()
    => await Assert.ThrowsAsync<DomainException>(
      () => NewService(new StubHandler(_ => Ok("{}"))).AddWorklogAsync("RIC-1", 0, null, null));

  [Fact]
  public async Task GetTransitionsAsync_MapsIdNameAndTarget()
  {
    var handler = new StubHandler(_ => Ok("""{ "transitions": [ { "id": "31", "name": "Concluir", "to": { "name": "Done" } } ] }"""));

    var transition = Assert.Single(await NewService(handler).GetTransitionsAsync("RIC-1"));

    Assert.Equal(("31", "Concluir", "Done"), (transition.Id, transition.Name, transition.To));
  }

  [Fact]
  public async Task TransitionAsync_PostsTransitionIdInsideSession()
  {
    HttpRequestMessage? captured = null;
    string? sent = null;
    var handler = new StubHandler(req =>
    {
      if (req.RequestUri!.AbsolutePath.EndsWith("/myself", StringComparison.Ordinal))
        return Session();
      captured = req;
      sent = req.Content!.ReadAsStringAsync().Result;
      return new HttpResponseMessage(HttpStatusCode.NoContent);
    });

    await NewService(handler).TransitionAsync("RIC-1", "31");

    Assert.Equal("/rest/api/2/issue/RIC-1/transitions", captured!.RequestUri!.AbsolutePath);
    Assert.Equal("""{"transition":{"id":"31"}}""", sent);
    Assert.True(captured.Headers.Contains("Cookie"));
  }

  [Fact]
  public async Task CreateIssueAsync_ReturnsKeyAndLink()
  {
    string? sent = null;
    var handler = new StubHandler(req =>
    {
      if (req.RequestUri!.AbsolutePath.EndsWith("/myself", StringComparison.Ordinal))
        return Session();
      sent = req.Content!.ReadAsStringAsync().Result;
      return Ok("""{ "id": "1", "key": "DRH-77" }""");
    });

    var created = await NewService(handler).CreateIssueAsync("drh", "Task", "Titulo", "Corpo");

    Assert.Contains("\"project\":{\"key\":\"DRH\"}", sent);
    Assert.Equal(("DRH-77", "https://jira.example.com/browse/DRH-77"), (created.Key, created.Url));
  }

  [Fact]
  public async Task WriteWithoutValidCredential_StopsAtSessionWith401()
  {
    var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

    var ex = await Assert.ThrowsAsync<DomainException>(
      () => NewService(handler).AddCommentAsync("RIC-1", "corpo"));

    Assert.Contains("401", ex.Message);
  }

  /// <summary>Mesmas JQLs e soma de horas do coletor antigo do <c>ma-hooks</c>: so conta o
  /// apontamento do proprio usuario dentro do periodo.</summary>
  [Fact]
  public async Task BuildWeeklyReportAsync_SumsOnlyUserWorklogsInPeriodAndRendersTemplate()
  {
    var handler = new StubHandler(req =>
    {
      var path = req.RequestUri!.AbsolutePath;
      var query = Uri.UnescapeDataString(req.RequestUri.Query);
      if (path.EndsWith("/myself", StringComparison.Ordinal))
        return Session();
      if (path.EndsWith("/worklog", StringComparison.Ordinal))
        return Ok("""
          { "worklogs": [
            { "author": { "name": "ricardo" }, "started": "2026-10-13T09:00:00.000-0300", "timeSpentSeconds": 7200 },
            { "author": { "name": "outra" }, "started": "2026-10-13T09:00:00.000-0300", "timeSpentSeconds": 3600 },
            { "author": { "name": "ricardo" }, "started": "2026-10-01T09:00:00.000-0300", "timeSpentSeconds": 3600 } ] }
          """);
      if (query.Contains("worklogAuthor", StringComparison.Ordinal))
        return Ok("""{ "issues": [ { "key": "RIC-1", "fields": { "summary": "Ajuste", "status": { "name": "Done" }, "issuetype": { "name": "Story" } } } ] }""");
      return Ok("""{ "issues": [] }""");
    });

    var report = await NewService(handler).BuildWeeklyReportAsync(
      new DateOnly(2026, 10, 12), new DateOnly(2026, 10, 16), "Maria", "{lider}|{total_tempo}|{tabela_atividades}");

    Assert.Equal("2026-W42-ricardo.md", report.FileName);
    Assert.Equal(("2h 00m", 1, 0, 0), (report.TotalTime, report.Activities, report.InProgress, report.Impediments));
    Assert.StartsWith("Maria|2h 00m|| [RIC-1](<https://jira.example.com/browse/RIC-1>) | Ajuste | Story | Done | 2h 00m |", report.Markdown);
  }

  [Fact]
  public void FormatStarted_UsesJiraOffsetWithoutColon()
    => Assert.Equal("2026-05-21T08:00:00.000-0300",
      JiraIssueService.FormatStarted(new DateTimeOffset(2026, 5, 21, 8, 0, 0, TimeSpan.FromHours(-3))));

  private const string SessionCookie = "JSESSIONID=abc123; atlassian.xsrf.token=xyz|lin";

  /// <summary>Resposta do <c>GET /myself</c> que abre a sessao: dois Set-Cookie com atributos.</summary>
  private static HttpResponseMessage Session()
  {
    var response = Ok("""{ "name": "ricardo", "displayName": "Ricardo P" }""");
    response.Headers.Add("Set-Cookie", "JSESSIONID=abc123; Path=/; HttpOnly");
    response.Headers.Add("Set-Cookie", "atlassian.xsrf.token=xyz|lin; Path=/; Secure");
    return response;
  }

  private static HttpResponseMessage Ok(string json)
    => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

  private sealed class StubHandler : HttpMessageHandler
  {
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
      => Task.FromResult(_responder(request));
  }
}
