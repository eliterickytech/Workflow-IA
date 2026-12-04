using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Providers.Cli;

public class CliPromptRendererTests
{
  [Fact]
  public void Render_InstructionsEUser_ShouldSepararComDivisor()
  {
    var prompt = CliPromptRenderer.Render(
      [new ChatMessage(ChatRole.User, "pedido do usuario")],
      new ChatOptions { Instructions = "instrucoes de sistema" });

    Assert.StartsWith("instrucoes de sistema", prompt);
    Assert.Contains("===", prompt);
    Assert.EndsWith("pedido do usuario", prompt);
  }

  [Fact]
  public void Render_SomenteUser_ShouldRetornarTextoCru()
  {
    var prompt = CliPromptRenderer.Render(
      [new ChatMessage(ChatRole.User, "pedido do usuario")],
      options: null);

    Assert.Equal("pedido do usuario", prompt);
  }

  [Fact]
  public void Render_MensagemSystem_ShouldEntrarNoBlocoDeSistema()
  {
    var prompt = CliPromptRenderer.Render(
      [
        new ChatMessage(ChatRole.System, "regra de sistema"),
        new ChatMessage(ChatRole.User, "pedido")
      ],
      options: null);

    Assert.StartsWith("regra de sistema", prompt);
    Assert.Contains("===", prompt);
  }

  [Fact]
  public void Render_FrontmatterYaml_ShouldSerRemovido()
  {
    var instructions = "---\nname: agente\ndescription: teste\n---\nconteudo real";

    var prompt = CliPromptRenderer.Render(
      [new ChatMessage(ChatRole.User, "pedido")],
      new ChatOptions { Instructions = instructions });

    Assert.DoesNotContain("name: agente", prompt);
    Assert.StartsWith("conteudo real", prompt);
  }

  [Fact]
  public void Render_ComPreamble_ShouldVirAntesDeTudo()
  {
    var prompt = CliPromptRenderer.Render(
      [new ChatMessage(ChatRole.User, "pedido")],
      new ChatOptions { Instructions = "instrucoes" },
      preamble: "[ORQUESTRADOR]contexto[/ORQUESTRADOR]");

    Assert.StartsWith("[ORQUESTRADOR]", prompt);
    Assert.Contains("instrucoes", prompt);
  }

  [Fact]
  public void Render_MultiTurno_ShouldRotularOsPapeis()
  {
    var prompt = CliPromptRenderer.Render(
      [
        new ChatMessage(ChatRole.User, "primeira pergunta"),
        new ChatMessage(ChatRole.Assistant, "primeira resposta"),
        new ChatMessage(ChatRole.User, "segunda pergunta")
      ],
      options: null);

    Assert.Contains("[USER]", prompt);
    Assert.Contains("[ASSISTANT]", prompt);
    Assert.Contains("primeira resposta", prompt);
  }

  [Fact]
  public void Render_TurnoUnico_ShouldNaoTerRotulos()
  {
    var prompt = CliPromptRenderer.Render(
      [new ChatMessage(ChatRole.User, "pedido")],
      options: null);

    Assert.DoesNotContain("[USER]", prompt);
  }

  [Fact]
  public void Render_MensagensVazias_ShouldSerIgnoradas()
  {
    var prompt = CliPromptRenderer.Render(
      [
        new ChatMessage(ChatRole.User, ""),
        new ChatMessage(ChatRole.User, "pedido valido")
      ],
      options: null);

    Assert.Equal("pedido valido", prompt);
  }

  private static readonly ChatMessage Knowledge =
    new(ChatRole.User, "=== RELEVANT KNOWLEDGE ===\ncontexto caro da execucao");

  private static readonly ChatMessage Task =
    new(ChatRole.User, "=== TASK ===\nfazer a coisa");

  /// <summary>Sem nada entregue, o turno e o prompt completo — byte a byte igual ao
  /// <c>Render</c>, que e o texto protegido pelos goldens.</summary>
  [Fact]
  public void RenderTurn_SemEntregaAnterior_ShouldSerIdenticoAoRenderCompleto()
  {
    var options = new ChatOptions { Instructions = "instrucoes do agente" };

    var turn = CliPromptRenderer.RenderTurn([Knowledge, Task], options, "[PREFACE]", []);

    Assert.Equal(CliPromptRenderer.Render([Knowledge, Task], options, "[PREFACE]"), turn.Text);
    Assert.Equal(2, turn.Parts.Count);
  }

  [Fact]
  public void RenderTurn_BlocoJaEntregue_ShouldVirarLinhaDeReferencia()
  {
    var first = CliPromptRenderer.RenderTurn([Knowledge, Task], options: null, preamble: null, []);

    var second = CliPromptRenderer.RenderTurn(
      [Knowledge, Task], options: null, preamble: null, first.Parts);

    Assert.DoesNotContain("contexto caro da execucao", second.Text);
    Assert.Contains("=== RELEVANT KNOWLEDGE === (inalterado", second.Text);
    Assert.DoesNotContain("fazer a coisa", second.Text);
  }

  /// <summary>Bloco alterado nao e reconhecido como entregue e volta por inteiro.</summary>
  [Fact]
  public void RenderTurn_BlocoAlterado_ShouldIrPorInteiro()
  {
    var first = CliPromptRenderer.RenderTurn([Knowledge], options: null, preamble: null, []);

    var changed = new ChatMessage(ChatRole.User, "=== RELEVANT KNOWLEDGE ===\noutro contexto");
    var second = CliPromptRenderer.RenderTurn(
      [changed], options: null, preamble: null, first.Parts);

    Assert.Contains("outro contexto", second.Text);
    Assert.DoesNotContain("inalterado", second.Text);
  }

  /// <summary>
  /// Instrucoes de sistema e preamble NUNCA sao omitidos: cada step e um agente diferente, com
  /// papel e contrato de campos proprios.
  /// </summary>
  [Fact]
  public void RenderTurn_InstrucoesEPreamble_ShouldSeguirEmTodoTurno()
  {
    var options = new ChatOptions { Instructions = "voce e o ExpertDeveloper" };
    var first = CliPromptRenderer.RenderTurn([Knowledge], options, "[PREFACE]", []);

    var second = CliPromptRenderer.RenderTurn([Knowledge], options, "[PREFACE]", first.Parts);

    Assert.Contains("voce e o ExpertDeveloper", second.Text);
    Assert.Contains("[PREFACE]", second.Text);
  }

  /// <summary>Bloco sem cabecalho reconhecivel ainda vira referencia explicita: silencio faria
  /// o agente concluir que a informacao nao existe.</summary>
  [Fact]
  public void RenderTurn_BlocoSemCabecalho_ShouldVirarReferenciaGenerica()
  {
    var solto = new ChatMessage(ChatRole.User, "texto sem cabecalho de secao");
    var first = CliPromptRenderer.RenderTurn([solto], options: null, preamble: null, []);

    var second = CliPromptRenderer.RenderTurn([solto], options: null, preamble: null, first.Parts);

    Assert.DoesNotContain("texto sem cabecalho de secao", second.Text);
    Assert.Contains("BLOCO ANTERIOR", second.Text);
  }

  /// <summary>As marcas cobrem TODOS os blocos do turno, inclusive os omitidos — senao o
  /// terceiro turno reenviaria o que o segundo ja tinha dispensado.</summary>
  [Fact]
  public void RenderTurn_Marcas_ShouldCobrirTambemOsBlocosOmitidos()
  {
    var first = CliPromptRenderer.RenderTurn([Knowledge], options: null, preamble: null, []);

    var second = CliPromptRenderer.RenderTurn(
      [Knowledge, Task], options: null, preamble: null, first.Parts);

    Assert.Equal(2, second.Parts.Count);
    Assert.All(first.Parts, part => Assert.Contains(part, second.Parts));
  }
}
