using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// Traducao do veredito textual do agente para EStepVerdict. Vocabulario de
/// fronteira ENTREGUE/AJUSTAR/BLOQUEADO; valor ausente ou desconhecido cai em
/// None, preservando quem nao tem verificador.
/// </summary>
public class StepVerdictReaderTests
{
  [Theory]
  [InlineData("parecer", "ajustar", EStepVerdict.Adjust)]
  [InlineData("parecer", "entregue", EStepVerdict.Delivered)]
  [InlineData("parecer", "cancelado", EStepVerdict.Blocked)]
  [InlineData("entrega_status", "bloqueado", EStepVerdict.Blocked)]
  [InlineData("gates_status", "vermelho", EStepVerdict.Adjust)]
  public void ExistingContractsMapToCanonicalVerdict(string field, string value, EStepVerdict expected)
    => Assert.Equal(expected, StepVerdictReader.Read(new Dictionary<string, IReadOnlyList<string>> { [field] = [value] }));

  [Fact]
  public void NegativeEvidenceCannotBeOverriddenByDelivered()
  {
    var fields = new Dictionary<string, IReadOnlyList<string>> { ["verdict"] = ["ENTREGUE"], ["parecer"] = ["ajustar"], ["entrega_status"] = ["bloqueado"] };
    Assert.Equal(EStepVerdict.Blocked, StepVerdictReader.Read(fields));
  }
  [Theory]
  [InlineData("ENTREGUE", EStepVerdict.Delivered)]
  [InlineData("entregue", EStepVerdict.Delivered)]
  [InlineData("Delivered", EStepVerdict.Delivered)]
  [InlineData("AJUSTAR", EStepVerdict.Adjust)]
  [InlineData(" ajustar ", EStepVerdict.Adjust)]
  [InlineData("Adjust", EStepVerdict.Adjust)]
  [InlineData("BLOQUEADO", EStepVerdict.Blocked)]
  [InlineData("Blocked", EStepVerdict.Blocked)]
  public void Parse_KnownVocabulary_MapsToVerdict(string raw, EStepVerdict expected)
    => Assert.Equal(expected, StepVerdictReader.Parse(raw));

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  [InlineData("talvez")]
  public void Parse_MissingOrUnknown_IsNone(string? raw)
    => Assert.Equal(EStepVerdict.None, StepVerdictReader.Parse(raw));

  [Fact]
  public void Read_FromFields_PicksVerdictFieldCaseInsensitive()
  {
    var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
      ["Verdict"] = new[] { "AJUSTAR" }
    };

    Assert.Equal(EStepVerdict.Adjust, StepVerdictReader.Read(fields));
  }

  [Fact]
  public void Read_WithoutVerdictField_IsNone()
  {
    var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
    {
      ["scope"] = new[] { "backend" }
    };

    Assert.Equal(EStepVerdict.None, StepVerdictReader.Read(fields));
  }

  [Fact]
  public void Read_NullFields_IsNone()
    => Assert.Equal(EStepVerdict.None, StepVerdictReader.Read(null));
}
