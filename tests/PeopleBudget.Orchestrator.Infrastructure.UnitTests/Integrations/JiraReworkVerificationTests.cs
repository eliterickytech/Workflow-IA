using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

public class JiraReworkVerificationTests
{
  private static readonly JsonObject Me = new() { ["name"] = "dev" };
  private static readonly JiraDevelopmentEvidence Development = new("A-2", DateTimeOffset.Parse("2026-09-10T12:00:00Z"), "Codificacao encerrada");
  private static JsonObject Origin() => JsonNode.Parse("""
    {"key":"A-1","fields":{"customfield_25307":{"name":"qa"},"issuelinks":[
      {"type":{"name":"Causado por"},"outwardIssue":{"key":"M-1"}}]}}
    """)!.AsObject();
  private static JsonObject Maintenance() => JsonNode.Parse("""
    {"key":"M-1","fields":{"creator":{"name":"qa","displayName":"Analista QA"},"created":"2026-09-11T12:00:00Z"}}
    """)!.AsObject();
  private static JiraBoardIssue Parsed => new("M-1", "Bug", "Manutenção", "Aberto", null, 3, true, "Outro desenvolvedor", null, [], []);

  [Fact]
  public void ContaBugAbertoPeloQaMesmoCorrigidoPorOutraPessoa()
  {
    var result = JiraReworkVerification.Verify(Origin(), Origin(), Development, Maintenance(), Parsed, Me);
    Assert.NotNull(result);
    Assert.Equal("A-1", result.OriginKey);
    Assert.Equal("Analista QA", result.QaName);
    Assert.Equal("Outro desenvolvedor", result.Maintenance.AssigneeName);
  }

  [Theory]
  [InlineData("Cloners", "outwardIssue")]
  [InlineData("Causado por", "inwardIssue")]
  public void NaoConfundeCloneOuDirecaoInversaComCausa(string type, string direction)
  {
    var origin = Origin();
    origin["fields"]!["issuelinks"] = new JsonArray(new JsonObject
      { ["type"] = new JsonObject { ["name"] = type }, [direction] = new JsonObject { ["key"] = "M-1" } });
    Assert.Null(JiraReworkVerification.Verify(origin, origin, Development, Maintenance(), Parsed, Me));
  }

  [Theory]
  [InlineData("outwardIssue")]
  [InlineData("inwardIssue")]
  public void AceitaManutencaoAssociadaAPaiDesenvolvidoPeloUsuario(string direction)
  {
    var origin = Origin();
    origin["fields"]!["issuelinks"] = new JsonArray(new JsonObject
      { ["type"] = new JsonObject { ["name"] = "Associado" }, [direction] = new JsonObject { ["key"] = "M-1" } });
    Assert.NotNull(JiraReworkVerification.Verify(origin, origin, Development, Maintenance(), Parsed, Me));
  }

  [Fact]
  public void DefeitoPreCriadoPeloDevContaQuandoQaRegistraAnaliseDepoisDaEntrega()
  {
    var origin = Origin();
    origin["fields"]!["issuelinks"] = new JsonArray();
    origin["fields"]!["subtasks"] = JsonNode.Parse("""[{"key":"M-1","fields":{"issuetype":{"name":"Defeito (Sub-tarefa)"}}}]""");
    var maintenance = Maintenance();
    maintenance["fields"]!["creator"]!["name"] = "dev";
    maintenance["fields"]!["created"] = "2026-09-01T12:00:00Z";
    maintenance["fields"]!["parent"] = new JsonObject { ["key"] = "A-1" };
    maintenance["changelog"] = JsonNode.Parse("""
      {"histories":[{"author":{"name":"qa"},"created":"2026-09-11T12:00:00Z",
      "items":[{"field":"status","toString":"Em Análise do Defeito"}]}]}
      """);
    var result = JiraReworkVerification.Verify(origin, origin, Development, maintenance, Parsed with { IssueType = "Defeito (Sub-tarefa)" }, Me);
    Assert.NotNull(result);
    Assert.Equal("Subtarefa", result.OriginLinkType);
    Assert.Equal(DateTimeOffset.Parse("2026-09-11T12:00:00Z"), result.ReportedAt);
    maintenance["changelog"]!["histories"]![0]!["items"]![0]!["toString"] = "Concluído";
    Assert.Null(JiraReworkVerification.Verify(origin, origin, Development, maintenance, Parsed with { IssueType = "Defeito (Sub-tarefa)" }, Me));
  }

  [Theory]
  [InlineData("dev")]
  [InlineData("outro")]
  public void ExigeAutorDoRegistroIdentificadoComoQaDaEntrega(string creator)
  {
    var maintenance = Maintenance();
    maintenance["fields"]!["creator"]!["name"] = creator;
    Assert.Null(JiraReworkVerification.Verify(Origin(), Origin(), Development, maintenance, Parsed, Me));
  }

  [Fact]
  public void NaoContaBugAnteriorAoDesenvolvimentoNemTipoDiferenteDeManutencao()
  {
    var maintenance = Maintenance();
    maintenance["fields"]!["created"] = "2026-09-09T12:00:00Z";
    Assert.Null(JiraReworkVerification.Verify(Origin(), Origin(), Development, maintenance, Parsed, Me));
    Assert.Null(JiraReworkVerification.Verify(Origin(), Origin(), Development, Maintenance(), Parsed with { IssueType = "Story" }, Me));
  }

  [Fact]
  public void AceitaVinculoNaSubtaskDeCodificacaoSemTrocarAOrigemPelaSubtask()
  {
    var origin = Origin();
    origin["fields"]!["issuelinks"] = new JsonArray();
    var source = Origin();
    source["key"] = "A-2";
    var result = JiraReworkVerification.Verify(origin, source, Development, Maintenance(), Parsed, Me);
    Assert.NotNull(result);
    Assert.Equal("A-1", result.OriginKey);
  }
}
