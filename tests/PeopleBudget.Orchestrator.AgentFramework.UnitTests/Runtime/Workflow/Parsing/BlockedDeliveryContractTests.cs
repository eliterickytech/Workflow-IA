using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Parsing;

public class BlockedDeliveryContractTests
{
  public static readonly AgentFieldSpec[] Contract =
  [
    new("arquivos_tocados", EAgentFieldType.List, true, [], "Arquivos reais",
      new("entrega_status", "bloqueado", "entrega_pendencia")),
    new("entrega_status", EAgentFieldType.Text, true, ["aberto", "bloqueado"], "Status"),
    new("entrega_pendencia", EAgentFieldType.Text, false, [], "Motivo"),
    new("repository_path", EAgentFieldType.Text, true, [], "Checkout"),
  ];
  private static string Block(string json) => "```step-fields\n" + json + "\n```";

  [Fact]
  public void BlockedAttemptWithoutChangesIsValidAndDoesNotNeedInventedFiles()
  {
    var result = StepFieldsParser.Parse(Block("""{"arquivos_tocados":[],"entrega_status":"bloqueado","entrega_pendencia":"Aguardando ampliacao de escopo","repository_path":"repo"}"""), Contract);
    Assert.False(result.HasViolations);
    Assert.Empty(result.Fields["arquivos_tocados"]);
  }

  [Theory]
  [InlineData("""{"arquivos_tocados":[],"entrega_status":"aberto","entrega_pendencia":"Motivo","repository_path":"repo"}""")]
  [InlineData("""{"arquivos_tocados":[],"entrega_status":"bloqueado","entrega_pendencia":"  ","repository_path":"repo"}""")]
  [InlineData("""{"entrega_status":"bloqueado","entrega_pendencia":"Motivo","repository_path":"repo"}""")]
  [InlineData("""{"arquivos_tocados":[" "],"entrega_status":"bloqueado","entrega_pendencia":"Motivo","repository_path":"repo"}""")]
  public void EmptyOrMissingFilesDoNotPassWithoutTheCompleteConfiguredCondition(string json)
    => Assert.True(StepFieldsParser.Parse(Block(json), Contract).HasViolations);

  [Fact]
  public void ExistingRequiredListContractsRemainStrict()
  {
    var contract = Contract.Select(s => s with { EmptyAllowedWhen = null }).ToArray();
    Assert.True(StepFieldsParser.Parse(Block("""{"arquivos_tocados":[],"entrega_status":"bloqueado","entrega_pendencia":"Motivo","repository_path":"repo"}"""), contract).HasViolations);
  }

  [Fact]
  public void PartialRepairKeepsTheExactOriginalReasonAndRecordsRewordingAsWarning()
  {
    var original = StepFieldsParser.Parse(Block("""{"arquivos_tocados":[],"entrega_status":"bloqueado","entrega_pendencia":"Seis testes falharam; escopo pendente."}"""), Contract);
    var patch = StepFieldsParser.ParsePatch(Block("""{"repository_path":"repo","entrega_pendencia":"Aguardando aprovacao."}"""), Contract);
    var result = StepFieldsParser.MergeRepair(original, patch, Contract);
    Assert.False(result.HasViolations);
    Assert.Equal("Seis testes falharam; escopo pendente.", result.Fields["entrega_pendencia"].Single());
    Assert.Equal("bloqueado", result.Fields["entrega_status"].Single());
    Assert.Empty(result.Fields["arquivos_tocados"]);
    Assert.Single(result.Warnings!);
    Assert.Equal(["repository_path"], StepFieldsParser.InvalidFields(original, Contract).Select(s => s.Name));
  }

  [Theory]
  [InlineData("""{"repository_path":"repo","entrega_status":"aberto"}""")]
  [InlineData("""{"repository_path":"repo","arquivos_tocados":["inventado.cs"]}""")]
  public void RepairCannotPromoteTheDecisionOrInventFiles(string json)
  {
    var original = StepFieldsParser.Parse(Block("""{"arquivos_tocados":[],"entrega_status":"bloqueado","entrega_pendencia":"Escopo pendente"}"""), Contract);
    var result = StepFieldsParser.MergeRepair(original, StepFieldsParser.ParsePatch(Block(json), Contract), Contract);
    Assert.True(result.HasViolations);
    Assert.Equal("bloqueado", result.Fields["entrega_status"].Single());
    Assert.Empty(result.Fields["arquivos_tocados"]);
  }

  [Fact]
  public void RepairCannotFillAnExplicitlyEmptyFileListToMakeAnOpenDeliveryAppearValid()
  {
    var original = StepFieldsParser.Parse(Block("""{"arquivos_tocados":[],"entrega_status":"aberto","repository_path":"repo"}"""), Contract);
    var patch = StepFieldsParser.ParsePatch(Block("""{"arquivos_tocados":["inventado.cs"]}"""), Contract);
    var result = StepFieldsParser.MergeRepair(original, patch, Contract);
    Assert.True(result.HasViolations);
    Assert.Empty(result.Fields["arquivos_tocados"]);
  }

  [Theory]
  [InlineData("Relato em prosa: bloqueado por escopo, sem alterar arquivos.")]
  [InlineData("```step-fields\n{\"arquivos_tocados\":[],\"entrega_status\":\"bloqueado\",\"entrega_pendencia\":\"\"}\n```")]
  public void RepairIncludesTheMissingJustificationDependencyWithoutInventingFiles(string output)
  {
    var original = StepFieldsParser.Parse(output, Contract);
    Assert.Contains(StepFieldsParser.InvalidFields(original, Contract), field => field.Name == "entrega_pendencia");
    var patch = StepFieldsParser.ParsePatch(Block("""{"arquivos_tocados":[],"entrega_status":"bloqueado","entrega_pendencia":"Escopo pendente","repository_path":"repo"}"""), Contract);
    var result = StepFieldsParser.MergeRepair(original, patch, Contract);
    Assert.False(result.HasViolations);
    Assert.Empty(result.Fields["arquivos_tocados"]);
    Assert.Equal("bloqueado", result.Fields["entrega_status"].Single());
  }
}
