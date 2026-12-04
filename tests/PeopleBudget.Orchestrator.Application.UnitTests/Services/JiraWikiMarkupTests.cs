using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>
/// A publicacao no Jira vai na linguagem do tracker (wiki markup), nao em markdown: o que o
/// wiki trata como sintaxe (colchete = link, chave = macro, barra = celula) nao pode vazar do
/// tecnico.md e distorcer o comentario.
/// </summary>
public class JiraWikiMarkupTests
{
  [Fact]
  public void Convert_TemplateTecnico_GeraWikiDoJira()
  {
    const string markdown = """
      # Tecnico - DRHOPERACAO-1011: Recalculo
      ## Onde alterar
      - **hr-peoplebudget-management** - `Commands/StartReferenceBaseCalculationCommandHandler.cs`
        - Ajustar `StartDate`/`EndDate` do ciclo
      ## Tarefas
      - **T01** - ajustar handler. Aceite: RN04 verde.
      ## Testes
      | Cenario | Acao e dados | Resultado esperado |
      |---|---|---|
      | RN02 | Incluir mes `2026-01` |  |
      ## Pendencias
      - [PENDENTE: confirmar filtro {periodo}]
      """;

    var wiki = JiraWikiMarkup.Convert(markdown);

    Assert.Contains("h1. Tecnico - DRHOPERACAO-1011: Recalculo", wiki);
    Assert.Contains("* *hr-peoplebudget-management* - {{Commands/StartReferenceBaseCalculationCommandHandler.cs}}", wiki);
    Assert.Contains("** Ajustar {{StartDate}}/{{EndDate}} do ciclo", wiki);
    Assert.Contains("* *T01* - ajustar handler. Aceite: RN04 verde.", wiki);
    Assert.Contains("||Cenario||Acao e dados||Resultado esperado||", wiki);
    Assert.Contains("|RN02|Incluir mes {{2026-01}}| |", wiki);
    Assert.Contains(@"* \[PENDENTE: confirmar filtro \{periodo\}\]", wiki);
  }

  [Fact]
  public void Inline_LinkMarkdown_ViraLinkDoJira()
    => Assert.Equal("ver [doc|https://x.y/a]", JiraWikiMarkup.Inline("ver [doc](https://x.y/a)"));

  [Fact]
  public void Inline_CodigoComBarraVertical_NaoPartaACelula()
    => Assert.Equal(@"{{a\|b}}", JiraWikiMarkup.Inline("`a|b`"));
}
