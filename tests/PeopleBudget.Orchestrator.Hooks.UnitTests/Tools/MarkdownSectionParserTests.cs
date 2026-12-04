using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

public class MarkdownSectionParserTests
{
  [Fact]
  public void Normalize_strips_accents_and_lowercases()
  {
    Assert.Equal("visao geral", MarkdownSectionParser.Normalize("Visão Geral"));
    Assert.Equal("decisoes tecnicas", MarkdownSectionParser.Normalize("Decisões Técnicas"));
  }

  [Theory]
  [InlineData("## 1. Visao Geral (Resumo)", "Visao Geral", true)]
  [InlineData("### Arquitetura Proposta", "Arquitetura", true)]
  [InlineData("## Decisões Técnicas", "Decisoes", true)]      // acento no doc, secao sem acento
  [InlineData("## 3.5 Estado Atual", "Estado", true)]
  [InlineData("Some paragraph about Estado", "Estado", false)] // texto solto nao e header
  [InlineData("## Contexto", "Requisitos", false)]
  public void HasSection_matches_headers_tolerant_to_accents_and_numbering(string text, string section, bool expected)
  {
    Assert.Equal(expected, MarkdownSectionParser.HasSection(text, section));
  }

  [Fact]
  public void SectionBody_returns_content_until_next_same_level_header()
  {
    var text = string.Join("\n",
      "# Doc",
      "## O Que Funcionou",
      "- item um",
      "- item dois",
      "## O Que Falhou",
      "- outro");

    var body = MarkdownSectionParser.SectionBody(text, "O Que Funcionou");

    Assert.NotNull(body);
    Assert.Contains("item um", body);
    Assert.Contains("item dois", body);
    Assert.DoesNotContain("outro", body);
  }

  [Fact]
  public void SectionBody_null_when_missing()
  {
    Assert.Null(MarkdownSectionParser.SectionBody("## A\ntext", "Inexistente"));
  }

  [Fact]
  public void CountBullets_counts_dash_and_star()
  {
    Assert.Equal(3, MarkdownSectionParser.CountBullets("- a\n  - b\n* c\ntext"));
  }
}
