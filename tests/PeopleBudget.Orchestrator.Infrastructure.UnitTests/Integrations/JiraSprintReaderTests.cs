using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

public class JiraSprintReaderTests
{
  [Fact]
  public void EuNoPeriodoBuscaCandidatosParaValidarConclusaoSemRestringirProjeto()
  {
    var jql = JiraSprintReader.BuildJql(new JiraSprintQuery("TEAM",
      StartDate: new DateOnly(2026, 1, 1), EndDate: new DateOnly(2026, 10, 13), OnlyMine: true));

    Assert.Contains("updated >= \"2026-01-01\"", jql);
    Assert.Contains("assignee WAS currentUser()", jql);
    Assert.DoesNotContain("issuetype", jql);
    Assert.DoesNotContain("project =", jql);
    Assert.DoesNotContain("worklogAuthor", jql);
    Assert.DoesNotContain("sprint in", jql);
    Assert.DoesNotContain("assignee =", jql);
  }

  [Fact]
  public void TimePreservaProjetoEPeriodoInclusivo()
  {
    var jql = JiraSprintReader.BuildJql(new JiraSprintQuery("TEAM",
      StartDate: new DateOnly(2026, 1, 1), EndDate: new DateOnly(2026, 10, 13)));

    Assert.Contains("project = TEAM", jql);
    Assert.Contains("status CHANGED DURING (\"2026-01-01\",\"2026-10-13 23:59\")", jql);
    Assert.DoesNotContain("assignee", jql);
  }

  [Theory]
  [InlineData(null, "sprint in openSprints()")]
  [InlineData("Sprint A", "sprint = \"Sprint A\"")]
  public void TimePorSprintPreservaSprint(string? sprint, string expected)
  {
    var jql = JiraSprintReader.BuildJql(new JiraSprintQuery("TEAM", SprintName: sprint));

    Assert.Contains(expected, jql);
    Assert.Contains("project = TEAM", jql);
  }

  [Fact]
  public void TimeComBoardsConsultaPeloFiltroDosBoardsENaoPeloProjeto()
  {
    var jql = JiraSprintReader.BuildJql(new JiraSprintQuery("DRHCALCORC", BoardIds: [8993, 10947]), [501, 502]);

    Assert.Contains("filter in (501,502)", jql);
    Assert.Contains("sprint in openSprints()", jql);
    Assert.DoesNotContain("project =", jql);
  }

  [Fact]
  public void TimeDesconhecidoCaiNoPrimeiroTimeEConfiguracaoSubstituiOsPadroes()
  {
    var padrao = SprintPanelSettings.Default("DRHOPERACAO");
    Assert.Equal("operacoes", padrao.ResolveTeam("inexistente").Key);
    Assert.Equal([13206L], padrao.ResolveTeam("PERFORMANCE").BoardIds);

    var configurado = padrao with { Teams = [new("x", "X", [1])] };
    Assert.Equal("x", Assert.Single(configurado.EffectiveTeams).Key);
  }

  [Fact]
  public void CampoDesenvolvedorEResolvidoPeloNomeSemAcentoNemCaixa()
  {
    var fields = JsonNode.Parse("""
      [
        { "id": "assignee", "name": "Responsável", "custom": false },
        { "id": "customfield_99999", "name": "Desenvolvedores Externos", "custom": true },
        { "id": "customfield_12345", "name": "DESENVOLVEDOR", "custom": true }
      ]
      """) as JsonArray;

    Assert.Equal("customfield_12345", JiraSprintReader.FindDeveloperField(fields));
    Assert.Null(JiraSprintReader.FindDeveloperField(new JsonArray()));
    Assert.Null(JiraSprintReader.FindDeveloperField(null));
  }

  [Theory]
  [InlineData("""{ "customfield_1": { "name": "pedro.almeida", "displayName": "Pedro Rafael da Cruz Almeida" } }""", "Pedro Rafael da Cruz Almeida")]
  [InlineData("""{ "customfield_1": { "name": "pedro.almeida" } }""", "pedro.almeida")]
  [InlineData("""{ "customfield_1": [ { "displayName": "Pedro" }, { "displayName": "Ana" } ] }""", "Pedro")]
  [InlineData("""{ "customfield_1": "Pedro" }""", "Pedro")]
  [InlineData("""{ "customfield_1": null }""", null)]
  [InlineData("""{ "customfield_1": { "displayName": " " } }""", null)]
  [InlineData("""{ "summary": "sem o campo" }""", null)]
  public void ParseDesenvolvedorLeUsuarioDoCampoCustomizado(string json, string? expected)
  {
    var fields = JsonNode.Parse(json)!.AsObject();

    Assert.Equal(expected, JiraSprintReader.ParseDeveloper(fields, "customfield_1"));
    Assert.Null(JiraSprintReader.ParseDeveloper(fields, null));
  }

  [Fact]
  public void IssueTrazDesenvolvedorDistintoDoResponsavelAtual()
  {
    var reader = new JiraSprintReader(null!, new ConfigurationBuilder().Build(), NullLogger<JiraSprintReader>.Instance);
    var node = JsonNode.Parse("""
      {
        "key": "DRHCALCORC-5719",
        "fields": {
          "summary": "Entrega", "status": { "name": "Concluído" }, "issuetype": { "name": "Story" },
          "assignee": { "displayName": "Taila Aparecida Rodrigues" },
          "customfield_1": { "displayName": "Pedro Rafael da Cruz Almeida" }
        }
      }
      """)!.AsObject();

    var issue = reader.ParseIssue(node, "customfield_1")!;
    Assert.Equal("Taila Aparecida Rodrigues", issue.AssigneeName);
    Assert.Equal("Pedro Rafael da Cruz Almeida", issue.DeveloperName);
    Assert.Null(reader.ParseIssue(node)!.DeveloperName);
  }
}
