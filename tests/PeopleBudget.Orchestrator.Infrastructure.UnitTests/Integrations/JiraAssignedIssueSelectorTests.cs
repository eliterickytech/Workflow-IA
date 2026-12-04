using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

public class JiraAssignedIssueSelectorTests
{
  private static readonly JsonObject Me = new() { ["name"] = "dev", ["key"] = "dev" };

  private static JsonObject Issue(string key, string type, string? assignee = null, string? parent = null)
  {
    var fields = new JsonObject
    {
      ["issuetype"] = new JsonObject { ["name"] = type },
      ["assignee"] = assignee is null ? null : new JsonObject { ["name"] = assignee },
    };
    if (parent is not null) fields["parent"] = new JsonObject { ["key"] = parent };
    return new JsonObject { ["key"] = key, ["fields"] = fields };
  }

  [Fact]
  public void SelecionaQualquerTipoDeIssueAtribuidaMesmoEmFaseAberta()
  {
    var backlog = Issue("A-1", "Spike", "dev");
    var support = Issue("A-2", "Apoio", "dev");
    var result = JiraAssignedIssueSelector.Select([backlog, support], new Dictionary<string, JsonObject>(), Me);
    Assert.Equal(new[] { "A-1", "A-2" }, result.Select(x => x.Issue["key"]!.GetValue<string>()));
  }

  [Fact]
  public void UsaSubtaskDeCodificacaoAtribuidaParaMostrarStoryPaiMesmoComResponsavelQa()
  {
    var story = Issue("A-1", "Story", "qa");
    var coding = Issue("A-2", "Codificação (Sub-tarefa)", "dev", "A-1");
    var result = Assert.Single(JiraAssignedIssueSelector.Select([story, coding],
      new Dictionary<string, JsonObject> { ["A-1"] = story }, Me));
    Assert.Equal("A-1", result.Issue["key"]!.GetValue<string>());
  }

  [Fact]
  public void LocalizaAtribuicaoHistoricaIndependentementeDoTipoOuStatus()
  {
    var issue = Issue("A-3", "Defeito", "qa");
    issue["changelog"] = JsonNode.Parse("""
      {"total":1,"histories":[{"items":[{"field":"assignee","from":"qa","to":"dev"}]}]}
      """);
    Assert.Equal("A-3", Assert.Single(JiraAssignedIssueSelector.Select([issue], new Dictionary<string, JsonObject>(), Me)).Issue["key"]!.GetValue<string>());
  }

  [Fact]
  public void IgnoraIssueAtribuidaSomenteAOutroUsuario()
  {
    Assert.Empty(JiraAssignedIssueSelector.Select([Issue("A-4", "Story", "qa")], new Dictionary<string, JsonObject>(), Me));
  }
}
