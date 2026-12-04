using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Parsing;

/// <summary>
/// RIC-227: a tela mostrava a saida tecnica do agente para quem precisa decidir
/// "aprovo ou nao" no gate. O resumo em linguagem comum vem num bloco cercado; o
/// texto tecnico continua inteiro no resultado do step.
/// </summary>
public class UserSummaryParserTests
{
  [Fact]
  public void Parse_WithSummaryBlock_ReturnsOnlyTheSummary()
  {
    var output = """
      Analisei DEFAULT_ACCESS_PROFILES.cs:108 e a migration 1.56.0 aplicou o literal
      com grafia divergente em 3 bases.

      ```resumo-usuario
      **O QUE FOI FEITO:** conferi onde o nome do perfil e criado no sistema.
      **O QUE MUDOU:** nada ainda — nenhum arquivo foi alterado nesta etapa.
      **O QUE FALTA:** aplicar a correcao do texto e publicar.
      **RISCO:** baixo, a mudanca e so no nome exibido.
      ```
      """;

    var summary = UserSummaryParser.Parse(output);

    Assert.NotNull(summary);
    Assert.StartsWith("**O QUE FOI FEITO:**", summary);
    Assert.Contains("**RISCO:** baixo", summary);
    Assert.DoesNotContain("DEFAULT_ACCESS_PROFILES", summary);
  }

  /// <summary>Agente que ignora a instrucao nao pode quebrar a execucao: quem chama
  /// cai na saida crua.</summary>
  [Fact]
  public void Parse_WithoutBlock_ReturnsNull()
  {
    Assert.Null(UserSummaryParser.Parse("resposta tecnica sem bloco de resumo"));
    Assert.Null(UserSummaryParser.Parse(""));
    Assert.Null(UserSummaryParser.Parse(null));
  }

  /// <summary>Bloco vazio equivale a nao ter emitido: melhor a saida crua do que um
  /// card em branco na tela.</summary>
  [Fact]
  public void Parse_WithEmptyBlock_ReturnsNull()
  {
    Assert.Null(UserSummaryParser.Parse("```resumo-usuario\n   \n```"));
  }

  /// <summary>Se o agente se corrigir ao longo da resposta, vale a ultima emissao —
  /// mesmo criterio do parser de campos estruturados.</summary>
  [Fact]
  public void Parse_WithTwoBlocks_KeepsTheLastOne()
  {
    var output = """
      ```resumo-usuario
      O QUE FOI FEITO: rascunho.
      ```
      Reconsiderando:
      ```resumo-usuario
      O QUE FOI FEITO: versao final.
      ```
      """;

    Assert.Contains("versao final", UserSummaryParser.Parse(output));
  }

  [Fact]
  public void Parse_WithVeryLongSummary_TruncatesInsteadOfFloodingTheScreen()
  {
    var longText = new string('a', 5000);

    var summary = UserSummaryParser.Parse($"```resumo-usuario\n{longText}\n```");

    Assert.NotNull(summary);
    Assert.True(summary!.Length < 1300);
    Assert.EndsWith("…", summary);
  }
}
