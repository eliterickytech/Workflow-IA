using System.Text.Json;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>
/// GATE DURO da RIC-213: prova que a instrucao montada da FORMA + DADOS e
/// equivalente ao texto renderizado que estava guardado no agente. Sem isso o
/// bloco antigo em `agents.instructions[]` nao pode ser removido.
///
/// O fixture `Goldens/prompt-form-golden.json` NAO e sintetico: e o dump real
/// do que a migration M181 gravou (a forma + o `sectionData` e o texto original
/// dos 12 agentes). Se a forma, o renderizador ou os dados divergirem, a
/// comparacao quebra aqui e nao em producao.
/// </summary>
public class PromptFormEquivalenceTests
{
  private static readonly GoldenFixture Fixture = LoadFixture();

  public static TheoryData<string> AgentNames()
  {
    var data = new TheoryData<string>();
    foreach (var agent in Fixture.Agents)
      data.Add(agent.Name);
    return data;
  }

  [Theory]
  [MemberData(nameof(AgentNames))]
  public void RenderedFormMatchesOriginalInstruction(string agentName)
  {
    var snapshot = Fixture.Agents.Single(agent => agent.Name == agentName);
    var agent = BuildAgent(snapshot);

    var rendered = PromptFormRenderer.Render(agent, BuildForm());

    Assert.Equal(Normalize(snapshot.Original), Normalize(rendered));
  }

  [Fact]
  public void EveryAgentInTheFixtureHasDataForEverySlotItUsed()
  {
    var slots = BuildForm().Sections.Where(section => section.IsSlot).Select(section => section.Key).ToList();

    foreach (var snapshot in Fixture.Agents)
    {
      var missing = slots
        .Where(slot => snapshot.Original.Contains($"#{slot}", StringComparison.OrdinalIgnoreCase))
        .Where(slot => !snapshot.SectionData.ContainsKey(slot))
        .ToList();

      Assert.True(
        missing.Count == 0,
        $"{snapshot.Name}: a instrucao original tem as secoes [{string.Join(", ", missing)}] " +
        "mas nao ha dado correspondente em sectionData — a extracao perdeu conteudo.");
    }
  }

  [Fact]
  public void FixtureCoversEveryMigratedAgent()
  {
    Assert.Equal(12, Fixture.Agents.Count);
    Assert.All(Fixture.Agents, agent => Assert.False(string.IsNullOrWhiteSpace(agent.Original)));
  }

  /// <summary>Sem forma, o caminho antigo continua valendo — e o que permite
  /// migrar um agente por vez.</summary>
  [Fact]
  public void AgentWithoutFormKeepsStoredText()
  {
    var agent = AgentAggregate.Create("Legacy", "Agente ainda nao migrado", Guid.NewGuid());
    agent.AddInstruction("instructions", "Texto antigo, renderizado.", 1);

    var section = PromptSections.BuildAgentInstructionsSection(agent, BuildForm());

    Assert.Contains("Texto antigo, renderizado.", section);
  }

  /// <summary>Blocos que a forma NAO governa (`guardrails`, `global-guardrails`)
  /// precisam atravessar intactos: a M181 so fatiou o bloco `instructions`.</summary>
  [Fact]
  public void OnlyTheRoleInstructionBlockComesFromTheForm()
  {
    var agent = AgentAggregate.Create("Piloto", "Agente migrado", Guid.NewGuid());
    agent.AddInstruction("instructions", "Texto antigo que deve sumir.", 1);
    agent.AddInstruction("guardrails", "Regra que precisa sobreviver.", 2);
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string> { ["papel"] = "Sou o piloto." });

    var section = PromptSections.BuildAgentInstructionsSection(agent, BuildForm());

    Assert.Contains("Sou o piloto.", section);
    Assert.DoesNotContain("Texto antigo que deve sumir.", section);
    Assert.Contains("Regra que precisa sobreviver.", section);
  }

  /// <summary>Depois que a M182 remove o texto renderizado, o agente nao tem
  /// mais bloco `instructions` — e a instrucao de papel PRECISA continuar
  /// entrando, vinda da forma.</summary>
  [Fact]
  public void FormStillRendersAfterTheStoredBlockIsRemoved()
  {
    var agent = AgentAggregate.Create("SemBloco", "Agente ja limpo", Guid.NewGuid());
    agent.AddInstruction("guardrails", "Regra que sobrevive.", 2);
    agent.AdoptPromptForm(
      PromptFormId.CreateNew(),
      new Dictionary<string, string> { ["papel"] = "Sou o agente limpo." });

    var section = PromptSections.BuildAgentInstructionsSection(agent, BuildForm());

    Assert.Contains("[instructions]", section);
    Assert.Contains("Sou o agente limpo.", section);
    Assert.Contains("Regra que sobrevive.", section);
  }

  /// <summary>A instrucao de papel abre a secao — antes dos guardrails — tanto
  /// com o bloco antigo presente quanto depois de removido.</summary>
  [Fact]
  public void RoleInstructionKeepsItsPositionWithAndWithoutTheStoredBlock()
  {
    var form = BuildForm();
    var data = new Dictionary<string, string> { ["papel"] = "MARCADOR-PAPEL" };

    var withBlock = AgentAggregate.Create("ComBloco", "d", Guid.NewGuid());
    withBlock.AddInstruction("instructions", "antigo", 1);
    withBlock.AddInstruction("guardrails", "MARCADOR-GUARDRAIL", 2);
    withBlock.AdoptPromptForm(PromptFormId.CreateNew(), data);

    var withoutBlock = AgentAggregate.Create("SemBloco", "d", Guid.NewGuid());
    withoutBlock.AddInstruction("guardrails", "MARCADOR-GUARDRAIL", 2);
    withoutBlock.AdoptPromptForm(PromptFormId.CreateNew(), data);

    foreach (var section in new[]
             {
               PromptSections.BuildAgentInstructionsSection(withBlock, form),
               PromptSections.BuildAgentInstructionsSection(withoutBlock, form),
             })
    {
      Assert.True(
        section.IndexOf("MARCADOR-PAPEL", StringComparison.Ordinal)
        < section.IndexOf("MARCADOR-GUARDRAIL", StringComparison.Ordinal),
        "A instrucao de papel precisa vir antes dos guardrails.");
    }
  }

  private static AgentAggregate BuildAgent(AgentSnapshot snapshot)
  {
    var agent = AgentAggregate.Create(snapshot.Name, "fixture", Guid.NewGuid());
    agent.AdoptPromptForm(PromptFormId.CreateNew(), snapshot.SectionData);
    return agent;
  }

  private static PromptForm BuildForm()
    => PromptForm.Create(
      Fixture.Form.Name,
      Fixture.Form.Version,
      Fixture.Form.Sections.Select(section =>
        new PromptFormSection(
          section.Key, section.Order, section.IsSlot, section.Template, section.EmitHeader)));

  /// <summary>Compara ignorando so diferenca de espaco em branco — o mesmo
  /// criterio que a M181 usou na autoverificacao por remontagem.</summary>
  private static string Normalize(string value)
    => Regex.Replace(value, @"\s+", " ").Trim();

  private static GoldenFixture LoadFixture()
  {
    var path = Path.Combine(AppContext.BaseDirectory, "Goldens", "prompt-form-golden.json");
    if (!File.Exists(path))
      throw new FileNotFoundException($"Fixture do golden da forma de prompt ausente: {path}");

    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    return JsonSerializer.Deserialize<GoldenFixture>(File.ReadAllText(path), options)
           ?? throw new InvalidOperationException("Fixture do golden vazio.");
  }

  public class GoldenFixture
  {
    public FormSnapshot Form { get; set; } = new();
    public List<AgentSnapshot> Agents { get; set; } = new();
  }

  public class FormSnapshot
  {
    public string Name { get; set; } = default!;
    public string Version { get; set; } = default!;
    public List<SectionSnapshot> Sections { get; set; } = new();
  }

  public class SectionSnapshot
  {
    public string Key { get; set; } = default!;
    public int Order { get; set; }
    public bool IsSlot { get; set; }
    public string Template { get; set; } = default!;
    public bool EmitHeader { get; set; } = true;
  }

  public class AgentSnapshot
  {
    public string Name { get; set; } = default!;
    public Dictionary<string, string> SectionData { get; set; } = new();
    public string Original { get; set; } = default!;
  }
}
