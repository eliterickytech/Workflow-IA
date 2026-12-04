using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Executions;

/// <summary>
/// Criterios de aceite da descricao da ISSUE para o checklist da execucao: titulo com ou sem acento e
/// emoji, wiki do Jira ou Markdown, lista numerada ou de marcadores, fim na proxima secao h1/h2.
/// </summary>
public class AcceptanceCriteriaParserTests
{
  [Fact]
  public void WikiComEmojiEListaNumerada_ParaNaProximaSecao()
  {
    const string description = """
      h2. Contexto
      Tela de colaboradores da simulacao.

      h2. ✅ Critérios de Aceite
      # O filtro por *centro de custo* aparece na lista
      # A API devolve o campo {{costCenterId}}
      # Ver [documentacao|https://tdn.totvs.com/x] (/)

      h2. Fora de escopo
      # Nao alterar exportacao
      """;

    var criteria = AcceptanceCriteriaParser.Parse(description);

    Assert.Equal(
      ["O filtro por centro de custo aparece na lista", "A API devolve o campo costCenterId", "Ver documentacao"],
      criteria);
  }

  [Theory]
  [InlineData("h3. Criterios de aceite")]
  [InlineData("h2. CRITÉRIOS DE ACEITAÇÃO")]
  [InlineData("h1. Acceptance Criteria")]
  [InlineData("*Critérios de Aceite:*")]
  [InlineData("Critério de Aceite")]
  public void ReconheceTituloComESemAcento(string heading)
  {
    var criteria = AcceptanceCriteriaParser.Parse($"{heading}\n* Primeiro\n* Segundo");

    Assert.Equal(["Primeiro", "Segundo"], criteria);
  }

  [Fact]
  public void SubitensEntramNoCriterioDeCima()
  {
    const string description = """
      h2. Critérios de Aceite
      * Exibir o total
      ** em reais
      ** com duas casas
      * Exportar CSV
      """;

    Assert.Equal(["Exibir o total; em reais; com duas casas", "Exportar CSV"], AcceptanceCriteriaParser.Parse(description));
  }

  [Fact]
  public void SecaoNivel3NaoParaEmSubtituloNivel4()
  {
    const string description = """
      h3. Critérios de Aceite
      h4. Cenario 1
      # Dado o usuario logado
      h2. Notas
      # ignorado
      """;

    Assert.Equal(["Dado o usuario logado"], AcceptanceCriteriaParser.Parse(description));
  }

  [Fact]
  public void MarkdownComCheckboxENumeracao()
  {
    const string description = """
      ## Descricao
      Algo.

      ## Critérios de Aceite
      - [ ] Botao salvar habilitado
      - [x] Mensagem de sucesso
      1. Log gravado

      ## Notas tecnicas
      - nao entra
      """;

    Assert.Equal(["Botao salvar habilitado", "Mensagem de sucesso", "Log gravado"], AcceptanceCriteriaParser.Parse(description));
  }

  [Fact]
  public void SemListaCadaLinhaViraCriterio()
  {
    const string description = "h2. Acceptance Criteria\r\nDado X, quando Y, entao Z.\r\n\r\n|| Campo || Regra ||\r\n| valor | obrigatorio |\r\nh2. Fim";

    Assert.Equal(["Dado X, quando Y, entao Z.", "valor - obrigatorio"], AcceptanceCriteriaParser.Parse(description));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("h2. Descricao\n* item sem secao de criterios")]
  [InlineData("h2. Critérios de Aceite\n\nh2. Outra")]
  public void SemSecaoOuVazia_DevolveListaVazia(string? description)
    => Assert.Empty(AcceptanceCriteriaParser.Parse(description));

  [Fact]
  public void DescartaRepetidos()
    => Assert.Equal(["Um"], AcceptanceCriteriaParser.Parse("h2. Criterios de aceite\n# Um\n# um"));
}
