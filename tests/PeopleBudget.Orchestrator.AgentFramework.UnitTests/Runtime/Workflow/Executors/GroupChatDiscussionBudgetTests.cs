using System.Reflection;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;

/// <summary>
/// Orcamento do historico da mesa redonda (RIC-227, Frente 14).
///
/// A transcricao inteira ia a cada turno, e ela so cresce: numa mesa de quatro, medida em
/// 03/08, o prompt foi de 30.200 para 41.720 caracteres — o ultimo participante lia quase o
/// dobro do primeiro, e boa parte era fala que ele ja tinha lido no proprio turno anterior.
/// </summary>
public class GroupChatDiscussionBudgetTests
{
  private const int Budget = 12000;

  private static string BuildContext(params string[] discussionLog)
  {
    var method = typeof(GroupChatStepExecutor).GetMethod(
      "BuildDiscussionContext", BindingFlags.NonPublic | BindingFlags.Static)!;

    return (string)method.Invoke(null, new object?[] { "contexto da atividade", discussionLog, null })!;
  }

  private static string Turn(string speaker, int size)
    => $"[{speaker}]:\n" + new string('x', size);

  /// <summary>Discussao curta atravessa inteira — o orcamento nao pode custar nada ao caso
  /// comum.</summary>
  [Fact]
  public void Build_ShortDiscussion_KeepsEveryTurnWhole()
  {
    var context = BuildContext(Turn("ProductOwner", 500), Turn("Requisitos", 400));

    Assert.DoesNotContain("truncada", context);
    Assert.Contains("ProductOwner", context);
    Assert.Contains("Requisitos", context);
  }

  [Fact]
  public void Build_LongDiscussion_StaysWithinBudget()
  {
    var context = BuildContext(
      Turn("ProductOwner", 9000),
      Turn("Requisitos", 9000),
      Turn("Arquiteto", 9000),
      Turn("Frontend", 9000));

    var discussionPart = context[context.IndexOf("=== ROUNDTABLE", StringComparison.Ordinal)..];

    Assert.True(
      discussionPart.Length < 36000,
      $"historico com {discussionPart.Length} caracteres: o orcamento de {Budget} nao foi aplicado.");
  }

  /// <summary>
  /// A fala MAIS RECENTE sobrevive inteira: e sobre ela que o participante responde. Cortar a
  /// ultima seria pior que nao cortar nada.
  /// </summary>
  [Fact]
  public void Build_LongDiscussion_KeepsTheMostRecentTurnWhole()
  {
    var context = BuildContext(
      Turn("Antigo", 20000),
      "[Recente]:\n" + new string('r', 800));

    Assert.Contains(new string('r', 800), context);
  }

  /// <summary>
  /// O corte e ANUNCIADO. Truncar em silencio faria o agente concluir que o colega nao disse
  /// mais nada — e responder a uma discussao que nao aconteceu.
  /// </summary>
  [Fact]
  public void Build_WhenTrimming_SaysSoExplicitly()
  {
    var context = BuildContext(
      Turn("Antigo", 20000),
      Turn("Recente", 500));

    Assert.Contains("truncada", context);
    Assert.Contains("artefato desta etapa", context);
  }

  /// <summary>Mesmo truncada, a fala antiga preserva QUEM falou: perder o autor tornaria o
  /// trecho inutil.</summary>
  [Fact]
  public void Build_TrimmedTurn_KeepsTheSpeaker()
  {
    var context = BuildContext(
      Turn("ArquitetoAntigo", 20000),
      Turn("Recente", 500));

    Assert.Contains("ArquitetoAntigo", context);
  }
}
