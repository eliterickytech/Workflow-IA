using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

public class ValidatorRulesTests
{
  // ── sdd_completeness ──────────────────────────────────────────────────────

  private const string GoodSpec =
    "# Spec - RIC-76: Titulo\n\n## 1. Resumo Executivo\ntexto suficiente para passar do minimo de duzentos "
    + "caracteres exigido pela regra de completude do documento de especificacao tecnica, com folga real.\n"
    + "## 2. Contexto\nx\n## 3. Problema\nx\n### Objetivo\nx\n## 4. Escopo\nx\n"
    + "## 5. Requisitos Funcionais\nx\n## 6. Requisitos Nao Funcionais\nx\n";

  [Fact]
  public void Sdd_good_spec_passes()
  {
    var f = SddCompletenessRule.CheckDoc("spec.md", GoodSpec, "RIC-76",
      SddCompletenessRule.ExpectedDocs[0].Sections);

    Assert.Equal("ok", f.Status);
    Assert.Equal(7, f.SectionsFound);
  }

  [Fact]
  public void Sdd_missing_file_fails()
  {
    var f = SddCompletenessRule.CheckDoc("plan.md", null, "RIC-76",
      SddCompletenessRule.ExpectedDocs[1].Sections);

    Assert.Equal("fail", f.Status);
    Assert.False(f.SectionsEvaluated);
  }

  [Fact]
  public void Sdd_critical_placeholder_fails()
  {
    var withPlaceholder = GoodSpec + "\nEditar em <ISSUE> depois.\n";
    var f = SddCompletenessRule.CheckDoc("spec.md", withPlaceholder, "RIC-76",
      SddCompletenessRule.ExpectedDocs[0].Sections);

    Assert.Equal("fail", f.Status);
    Assert.Contains(f.Messages, m => m.Contains("placeholders criticos"));
  }

  [Fact]
  public void Sdd_missing_section_fails()
  {
    var noEscopo = GoodSpec.Replace("## 4. Escopo\nx\n", "");
    var f = SddCompletenessRule.CheckDoc("spec.md", noEscopo, "RIC-76",
      SddCompletenessRule.ExpectedDocs[0].Sections);

    Assert.Equal("fail", f.Status);
    Assert.Contains(f.Messages, m => m.Contains("Escopo"));
  }

  // ── handoff_quality ───────────────────────────────────────────────────────

  private static string GoodHandoff()
  {
    var body = new string('x', 60);
    return "# Handoff step-1-to-step-2\n"
      + $"## Resumo executivo\n{body}\n"
      + $"## Decisoes tomadas\n- decisao um {body}\n"
      // 2 bullets: o quirk do .py (total = linhas_tabela - 1 + bullets) exige >= 2 sem tabela
      + $"## Artefatos produzidos\n- artefato um\n- artefato dois {body}\n"
      + $"## Restricoes e premissas\n{body}\n"
      + $"## Pontos em aberto\n{body}\n"
      + $"## O que o proximo agente DEVE entregar\n{body}\n";
  }

  [Fact]
  public void Handoff_complete_passes()
  {
    var r = HandoffQualityRule.Evaluate(GoodHandoff());
    Assert.False(r.Failed);
    Assert.Equal(0, r.Exit);
  }

  [Fact]
  public void Handoff_missing_block_fails()
  {
    var missing = GoodHandoff().Replace("## Pontos em aberto\n", "## Outro\n");
    var r = HandoffQualityRule.Evaluate(missing);
    Assert.True(r.Failed);
    Assert.Equal(1, r.Exit);
  }

  [Fact]
  public void Handoff_too_short_fails()
  {
    var r = HandoffQualityRule.Evaluate("# Handoff\ncurto");
    Assert.True(r.Failed);
  }
}
