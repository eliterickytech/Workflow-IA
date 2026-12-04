using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Teto de gasto por step (RIC-233, T06).
///
/// <para>Teto de GASTO, nao de voltas: uma volta que le um arquivo pequeno e uma que varre o
/// repositorio custam diferente, e o que se quer limitar e a conta. Medido em 09/08/2026: 173
/// voltas custaram US$ 14,32 numa unica execucao.</para>
/// </summary>
public class CliMaxBudgetArgsTests
{
  private static string[] Build(decimal? budget, params string[] extra)
    => CliSessionManager.BuildDirectArgs("claude", "prompt", extra, jsonOutput: true, maxBudgetUsd: budget);

  [Fact]
  public void ComTeto_ShouldPassarOArgumento()
  {
    var args = Build(5m);

    Assert.Contains("--max-budget-usd", args);
    Assert.Equal("5", args[Array.IndexOf(args, "--max-budget-usd") + 1]);
  }

  /// <summary>Cultura invariante: em pt-BR, `2.5` viraria `2,5` e a CLI receberia um numero
  /// que ela nao le.</summary>
  [Fact]
  public void ComTetoFracionado_ShouldUsarPontoDecimal()
  {
    var args = Build(2.5m);

    Assert.Equal("2.5", args[Array.IndexOf(args, "--max-budget-usd") + 1]);
  }

  [Fact]
  public void SemTeto_ShouldNaoPassarArgumento()
    => Assert.DoesNotContain("--max-budget-usd", Build(null));

  /// <summary>RIC-271: o caminho stdin, dos prompts grandes demais para a linha de comando, nao
  /// levava o teto — e e justamente o de maior janela.</summary>
  [Fact]
  public void CaminhoStdin_ComTeto_ShouldPassarOArgumento()
  {
    var args = CliSessionManager.BuildStdinArgs("claude", null, [], jsonOutput: true, maxBudgetUsd: 3m);

    Assert.Equal("3", args[Array.IndexOf(args, "--max-budget-usd") + 1]);
  }

  [Fact]
  public void CaminhoStdin_SemTeto_ShouldNaoPassarArgumento()
    => Assert.DoesNotContain(
      "--max-budget-usd",
      CliSessionManager.BuildStdinArgs("claude", null, [], jsonOutput: true));

  /// <summary>Zero nao e "teto de zero dolar", que impediria qualquer trabalho: e a forma de
  /// desligar, igual a ausencia.</summary>
  [Fact]
  public void TetoZero_ShouldNaoPassarArgumento()
    => Assert.DoesNotContain("--max-budget-usd", Build(0m));

  /// <summary>Quem ja passou o argumento a mao decide sozinho — duplicar deixaria a CLI com
  /// dois valores para a mesma chave.</summary>
  [Fact]
  public void ComArgumentoJaInformado_ShouldNaoDuplicar()
  {
    var args = Build(5m, "--max-budget-usd", "9");

    Assert.Single(args.Where(a => a == "--max-budget-usd"));
    Assert.Contains("9", args);
  }

  /// <summary>
  /// As outras CLIs nao expoem esse argumento, entao para elas o reforco intra-step nao
  /// existe. Isso NAO as deixa sem teto: a protecao universal e a guarda do orquestrador
  /// (WorkflowExecution.HasExceededBudget), conferida entre steps e independente da
  /// ferramenta. Este teste registra que sao camadas complementares, nao alternativas.
  /// </summary>
  [Theory]
  [InlineData("codex")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  public void OutrasClis_ShouldIgnorarOTeto(string tool)
  {
    var args = CliSessionManager.BuildDirectArgs(tool, "p", [], maxBudgetUsd: 5m);

    Assert.DoesNotContain("--max-budget-usd", args);
  }

  // ---------- caminho de sessao retomada (RIC-257) ----------

  private static string[] BuildResume(decimal? budget, bool isNew = false, params string[] extra)
    => CliSessionManager.BuildResumeArgs(
      "claude", "prompt",
      new CliConversation(Guid.NewGuid(), isNew),
      extra, jsonOutput: true, maxBudgetUsd: budget);

  /// <summary>
  /// O teto tem de valer no caminho que a producao usa. Ele existia so no
  /// <c>BuildDirectArgs</c>, e os steps do workflow retomam sessao (RIC-66) — ou seja, a
  /// protecao intra-step estava montada, testada e fora do caminho real. Na DRHORCAMENTO-9532
  /// o step 5 gastou US$ 22,80 sozinho e levou a execucao de US$ 17,62 a US$ 40,42, com teto
  /// de US$ 25.
  /// </summary>
  [Fact]
  public void SessaoRetomada_ComTeto_ShouldPassarOArgumento()
  {
    var args = BuildResume(7.38m);

    Assert.Contains("--max-budget-usd", args);
    Assert.Equal("7.38", args[Array.IndexOf(args, "--max-budget-usd") + 1]);
  }

  /// <summary>Vale tambem no primeiro turno, que CRIA a sessao: e o turno que abre a conversa,
  /// nao um caminho diferente.</summary>
  [Fact]
  public void SessaoNova_ComTeto_ShouldPassarOArgumento()
  {
    var args = BuildResume(3m, isNew: true);

    Assert.Contains("--session-id", args);
    Assert.Contains("--max-budget-usd", args);
  }

  /// <summary>O argumento precisa vir antes do separador <c>--</c>; depois dele a CLI trata
  /// tudo como o texto do prompt.</summary>
  [Fact]
  public void SessaoRetomada_TetoVemAntesDoSeparador()
  {
    var args = BuildResume(5m);

    Assert.True(
      Array.IndexOf(args, "--max-budget-usd") < Array.IndexOf(args, "--"),
      "o teto ficou depois do separador e seria lido como parte do prompt");
  }

  [Fact]
  public void SessaoRetomada_SemTeto_ShouldNaoPassarArgumento()
    => Assert.DoesNotContain("--max-budget-usd", BuildResume(null));

  [Fact]
  public void SessaoRetomada_TetoZero_ShouldNaoPassarArgumento()
    => Assert.DoesNotContain("--max-budget-usd", BuildResume(0m));

  /// <summary>Retomada tambem nao duplica o que ja veio a mao.</summary>
  [Fact]
  public void SessaoRetomada_ComArgumentoJaInformado_ShouldNaoDuplicar()
  {
    var args = BuildResume(5m, false, "--max-budget-usd", "9");

    Assert.Single(args.Where(a => a == "--max-budget-usd"));
  }
}
