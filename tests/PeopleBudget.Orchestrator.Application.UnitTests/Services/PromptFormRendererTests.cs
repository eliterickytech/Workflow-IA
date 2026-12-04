using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>RIC-213: a instrucao do agente passa a ser FORMA (secoes ordenadas)
/// + DADOS (o que o agente preenche). Cobre precedencia, ordem, omissao de slot
/// vazio e propagacao de mudanca da forma.</summary>
public class PromptFormRendererTests
{
  private static PromptForm NewForm() => PromptForm.Create(
    "agent-instruction",
    "1.0.0",
    new[]
    {
      new PromptFormSection("papel", 1, isSlot: true, "{quem e o agente}"),
      new PromptFormSection("objetivo", 2, isSlot: true, "{o que entrega}"),
      new PromptFormSection("ferramentas", 3, isSlot: false, "Use apenas as skills e tools injetadas."),
      new PromptFormSection("handoff", 4, isSlot: false, "Respeite o gate do passo."),
    });

  private static AgentAggregate NewAgent() => AgentAggregate.Create(
    "TestAgent", "Agente de teste", Guid.NewGuid());

  [Fact]
  public void RendersSectionsInOrderWithHeaders()
  {
    var agent = NewAgent();
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string> { ["papel"] = "Sou o agente.", ["objetivo"] = "Entregar valor." });

    var rendered = PromptFormRenderer.Render(agent, NewForm());

    var expected = string.Join("\n", new[]
    {
      "#papel", "Sou o agente.", "",
      "#objetivo", "Entregar valor.", "",
      "#ferramentas", "Use apenas as skills e tools injetadas.", "",
      "#handoff", "Respeite o gate do passo.",
    });
    Assert.Equal(expected, rendered);
  }

  /// <summary>Secao FIXA vem da forma, igual para todos — o agente nao a
  /// preenche. E o unico caso em que editar a forma muda o texto de todos os
  /// agentes de uma vez.</summary>
  [Fact]
  public void FixedSectionComesFromTheFormNotFromAgentData()
  {
    var agent = NewAgent();
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string>
      {
        ["papel"] = "Sou o agente.",
        ["handoff"] = "Dado que deve ser IGNORADO numa secao fixa.",
      });

    var rendered = PromptFormRenderer.Render(agent, NewForm());

    Assert.Contains("Respeite o gate do passo.", rendered);
    Assert.DoesNotContain("Dado que deve ser IGNORADO", rendered);
  }

  /// <summary>Secao sem cabecalho: o conteudo ja e um titulo markdown e nao
  /// pode ganhar um marcador `#chave` na frente.</summary>
  [Fact]
  public void HeaderlessSectionRendersWithoutTheMarker()
  {
    var form = PromptForm.Create("f", "1.0.0", new[]
    {
      new PromptFormSection("titulo", 0, isSlot: true, "{titulo}", emitHeader: false),
      new PromptFormSection("papel", 1, isSlot: true, "{papel}"),
    });

    var agent = NewAgent();
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string> { ["titulo"] = "# Meu Agente", ["papel"] = "Sou eu." });

    var rendered = PromptFormRenderer.Render(agent, form);

    Assert.StartsWith("# Meu Agente", rendered);
    Assert.DoesNotContain("#titulo", rendered);
    Assert.Contains("#papel", rendered);
  }

  [Fact]
  public void SlotWithoutDataIsOmitted()
  {
    var agent = NewAgent();
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string> { ["papel"] = "Sou o agente." });

    var rendered = PromptFormRenderer.Render(agent, NewForm());

    Assert.DoesNotContain("#objetivo", rendered);
    Assert.Contains("#papel", rendered);
  }

  [Fact]
  public void FormChangePropagatesWithoutTouchingAgentData()
  {
    var agent = NewAgent();
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string> { ["papel"] = "Sou o agente." });

    var evolved = PromptForm.Create("agent-instruction", "2.0.0", new[]
    {
      new PromptFormSection("papel", 1, isSlot: true, "{quem e o agente}"),
      new PromptFormSection("ferramentas", 2, isSlot: false, "Texto novo da forma."),
    });

    var rendered = PromptFormRenderer.Render(agent, evolved);

    Assert.Contains("Texto novo da forma.", rendered);
    Assert.Contains("Sou o agente.", rendered);
  }

  [Fact]
  public void SectionKeysAreCaseInsensitive()
  {
    var agent = NewAgent();
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string> { ["PAPEL"] = "Sou o agente." });

    Assert.Contains("Sou o agente.", PromptFormRenderer.Render(agent, NewForm()));
  }

  [Fact]
  public void DuplicatedSectionKeyIsRejected()
  {
    Assert.ThrowsAny<Exception>(() => PromptForm.Create("x", "1.0.0", new[]
    {
      new PromptFormSection("papel", 1, true, "a"),
      new PromptFormSection("Papel", 2, true, "b"),
    }));
  }
}
