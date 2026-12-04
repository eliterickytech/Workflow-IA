using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

public class JiraDevelopmentCompletionTests
{
  private static readonly JsonObject Me = new() { ["name"] = "dev", ["key"] = "dev-key" };
  private static readonly JiraSprintQuery Query = new("TEAM", StartDate: new(2026, 9, 1), EndDate: new(2026, 9, 30), OnlyMine: true);
  private static JsonObject Parent => JsonNode.Parse("""{"key":"ABC-1","fields":{"issuetype":{"name":"Story"},"summary":"Dataload de entidades"}}""")!.AsObject();

  private static JsonObject Issue(string type = "Codificação (Sub-tarefa)", string closedBy = "dev", bool hours = false)
  {
    var issue = JsonNode.Parse("""
      {"key":"ABC-2","fields":{"issuetype":{"name":""},"summary":"Entrega","status":{"name":"Closed"},"assignee":{"name":"dev"},
       "worklog":{"worklogs":[]}},"changelog":{"total":1,"histories":[{"created":"2026-09-10T15:00:00-03:00","author":{"name":"dev"},
       "items":[{"field":"status","fromString":"Em Andamento","toString":"Closed"}]}]}}
      """)!.AsObject();
    issue["fields"]!["issuetype"]!["name"] = type;
    issue["changelog"]!["histories"]![0]!["author"]!["name"] = closedBy;
    if (hours) issue["fields"]!["worklog"]!["worklogs"]!.AsArray().Add(JsonNode.Parse("""{"author":{"name":"dev"},"timeSpentSeconds":3600,"started":"2026-09-09T10:00:00-03:00"}"""));
    return issue;
  }

  [Fact]
  public void StoryExigeCodificacaoEncerradaComIdentidadeDoDesenvolvedor()
  {
    var evidence = JiraDevelopmentCompletion.Find(Issue(), Me, Query, Parent);
    Assert.NotNull(evidence);
    Assert.Equal("ABC-2", evidence.SourceKey);
    Assert.Equal(new DateOnly(2026, 9, 10), DateOnly.FromDateTime(evidence.CompletedAt.Date));
    Assert.Null(JiraDevelopmentCompletion.Find(Issue("Execução de TI (Sub-tarefa)"), Me, Query, Parent));
    Assert.Null(JiraDevelopmentCompletion.Find(Issue("Story"), Me, Query, null));
  }

  [Theory]
  [InlineData("Apoio")]
  [InlineData("Spike")]
  public void ApoioESpikeContamNaPropriaIssueQuandoEncerradosPorMim(string type)
  {
    var issue = Issue(type);
    var selected = JiraDevelopmentCompletion.Select([issue], new Dictionary<string, JsonObject>(), Me, Query);
    Assert.Single(selected);
    Assert.Equal("ABC-2", selected[0].Issue["key"]!.GetValue<string>());
    Assert.NotNull(JiraDevelopmentCompletion.Find(issue, Me, Query, null));
    Assert.Null(JiraDevelopmentCompletion.Find(Issue(type, "outro", hours: true), Me, Query, null));
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query with { StartDate = new(2026, 9, 11) }, null));
    issue["fields"]!["status"]!["name"] = "Em Andamento";
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query, null));
  }

  [Theory]
  [InlineData("Apoio")]
  [InlineData("Spike")]
  public void ApoioESpikeNaoContamFechamentoAntigoSeOutraPessoaConcluiuDepois(string type)
  {
    var issue = Issue(type);
    issue["changelog"]!["histories"]!.AsArray().Add(JsonNode.Parse("""
      {"created":"2026-09-12T12:00:00-03:00","author":{"name":"outro"},
       "items":[{"field":"status","fromString":"Em Andamento","toString":"Closed"}]}
      """));
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query, null));
  }

  [Fact]
  public void CodificacaoAbertaOuForaDoPeriodoNaoConta()
  {
    var issue = Issue();
    issue["fields"]!["status"]!["name"] = "Em Andamento";
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query, Parent));
    Assert.Null(JiraDevelopmentCompletion.Find(Issue(), Me, Query with { StartDate = new(2026, 9, 11) }, Parent));
  }

  [Fact]
  public void AtribuicaoDepoisDoFechamentoNaoTornaEntregaMinha()
  {
    var issue = Issue(closedBy: "outro");
    issue["changelog"]!["histories"]!.AsArray().Add(JsonNode.Parse("""
      {"created":"2026-09-11T10:00:00-03:00","items":[{"field":"assignee","from":"outro","to":"dev"}]}
      """));
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query, Parent));
  }

  [Fact]
  public void ManutencaoUsaConclusaoPropriaOuResponsabilidadeComHoras()
  {
    Assert.NotNull(JiraDevelopmentCompletion.Find(Issue("Manutenção"), Me, Query, null));
    Assert.Null(JiraDevelopmentCompletion.Find(Issue("Manutenção", "qa"), Me, Query, null));
    var issue = Issue("Manutenção", hours: true);
    issue["changelog"]!["histories"]![0]!["items"]![0]!["toString"] = "Desenvolvimento Concluído";
    issue["fields"]!["status"]!["name"] = "Em Code Review";
    Assert.NotNull(JiraDevelopmentCompletion.Find(issue, Me, Query, null));
  }

  [Fact]
  public void DataloadAssociadoMantemChaveOriginalMesmoFechadoPorOutraPessoa()
  {
    var issue = Issue("Associado (Sub-tarefa)", "qa", hours: true);
    issue["fields"]!["assignee"]!["name"] = "qa";
    Assert.NotNull(JiraDevelopmentCompletion.Find(issue, Me, Query, Parent));
    Assert.Null(JiraDevelopmentCompletion.Find(Issue("Associado (Sub-tarefa)", "qa"), Me, Query, Parent));
    var parent = Parent;
    parent["fields"]!["summary"] = "Outra atividade";
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query, parent));
  }

  [Fact]
  public void HorasDeOutraPessoaNaoComprovamMeuDesenvolvimento()
  {
    var issue = Issue("Manutenção", "qa", hours: true);
    issue["fields"]!["worklog"]!["worklogs"]![0]!["author"]!["name"] = "outro";
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query, null));
  }

  [Fact]
  public void ConsultaDeEvidenciasIncluiSubtasksSemLimitarProjetoOuResponsavelAtual()
  {
    var jql = JiraSprintReader.BuildDevelopmentJql(Query);
    Assert.Contains("assignee WAS currentUser()", jql);
    Assert.DoesNotContain("issuetype", jql);
    Assert.DoesNotContain("worklogAuthor", jql);
    Assert.DoesNotContain("project =", jql);
    Assert.DoesNotContain("assignee =", jql);
  }

  [Fact]
  public void DuasCodificacoesDaMesmaStoryContamUmaEntrega()
  {
    var first = Issue();
    var second = Issue();
    second["key"] = "ABC-3";
    foreach (var issue in new[] { first, second }) issue["fields"]!["parent"] = new JsonObject { ["key"] = "ABC-1" };
    var selected = JiraDevelopmentCompletion.Select([first, second], new Dictionary<string, JsonObject> { ["ABC-1"] = Parent }, Me, Query);
    Assert.Equal("ABC-1", Assert.Single(selected).Issue["key"]!.GetValue<string>());
  }

  [Fact]
  public void DataloadMigradoContaAssociadasSemDuplicarPai()
  {
    var coding = Issue();
    var associated = Issue("Associado (Sub-tarefa)", "qa", hours: true);
    associated["key"] = "ABC-3";
    foreach (var issue in new[] { coding, associated }) issue["fields"]!["parent"] = new JsonObject { ["key"] = "ABC-1" };
    var selected = JiraDevelopmentCompletion.Select([coding, associated], new Dictionary<string, JsonObject> { ["ABC-1"] = Parent }, Me, Query);
    Assert.Equal("ABC-3", Assert.Single(selected).Issue["key"]!.GetValue<string>());
  }

  [Fact]
  public void ManutencaoUsaDataDoDesenvolvimentoNaoDoFechamentoPosterior()
  {
    var issue = Issue("Manutenção", hours: true);
    issue["changelog"]!["histories"]![0]!["items"]![0]!["toString"] = "Desenvolvimento Concluído";
    issue["changelog"]!["histories"]!.AsArray().Add(JsonNode.Parse("""
      {"created":"2026-10-01T10:00:00-03:00","author":{"name":"dev"},"items":[{"field":"status","toString":"Concluído"}]}
      """));
    Assert.Null(JiraDevelopmentCompletion.Find(issue, Me, Query with { StartDate = new(2026,10,1), EndDate = new(2026,10,13) }, null));
    Assert.NotNull(JiraDevelopmentCompletion.Find(issue, Me, Query, null));
  }
}
