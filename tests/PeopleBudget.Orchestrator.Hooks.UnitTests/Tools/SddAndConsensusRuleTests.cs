using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// As secoes exigidas pelo <c>sdd_completeness</c> tem de existir nos templates oficiais
/// (RIC-254) — cobrar secao que nenhum template define reprova um SDD correto.
/// </summary>
public class SddCompletenessSectionsTests
{
  [Theory]
  [InlineData(true, "ok")]
  [InlineData(false, "fail")]
  public void TecnicoUnico_ExigeTestesSemExigirQuarteto(bool withTests, string expected)
  {
    var content = "# Tecnico - RIC-282\n## Objetivo e escopo\n" + new string('x', 210)
      + "\n## Onde alterar\nsrc/example.cs\n## Tarefas\n- T01: corrigir. Aceite: resultado conferido."
      + (withTests ? "\n## Testes\nValidar o resultado esperado." : "");
    var finding = SddCompletenessRule.CheckDoc("tecnico.md", content, "RIC-282", SddCompletenessRule.TechnicalDocs[0].Sections);
    Assert.Equal(expected, finding.Status);
  }
  private static string[] SectionsOf(string doc)
    => SddCompletenessRule.ExpectedDocs.Single(d => d.Doc == doc).Sections;

  [Fact]
  public void Plan_ExigeResumoTecnico_NaoVisaoGeral()
  {
    var sections = SectionsOf("plan.md");

    Assert.Contains("Resumo Tecnico", sections);
    Assert.DoesNotContain("Visao Geral", sections);
  }

  [Fact]
  public void Tasks_ExigeTarefas_NaoChecklistDeExecucao()
  {
    var sections = SectionsOf("tasks.md");

    Assert.Contains("Tarefas", sections);
    Assert.DoesNotContain("Checklist de Execucao", sections);
  }

  [Fact]
  public void Tasks_NaoExigeGates_PorqueNenhumTemplateDefine()
    => Assert.DoesNotContain("Gates", SectionsOf("tasks.md"));

  [Fact]
  public void Progress_ExigeStatusDasTarefas_NaoEstado()
  {
    var sections = SectionsOf("progress.md");

    Assert.Contains("Status das Tarefas", sections);
    Assert.DoesNotContain("Estado", sections);
  }

  [Fact]
  public void DocumentoNoPadraoDoTemplate_Aprova()
  {
    var content = string.Join("\n",
      "# Plan - RIC-254: Titulo",
      "## 1. Resumo Tecnico",
      new string('x', 220),
      "## 2. Arquitetura Proposta",
      "conteudo",
      "## 11. Decisoes Tecnicas",
      "conteudo");

    var finding = SddCompletenessRule.CheckDoc("plan.md", content, "RIC-254", SectionsOf("plan.md"));

    Assert.Equal("ok", finding.Status);
  }
}

/// <summary>
/// Time-budget da Mesa Redonda medido em tempo EFETIVO, com a parede rebaixada a WARN
/// (RIC-254).
/// </summary>
public class MeetingConsensusTimeBudgetTests
{
  private static readonly string[] Participants = ["product_owner"];

  /// <summary>Ata com parede enorme (948 min) e voto unanime — o cenario real que reprovou.</summary>
  private static string AtaComParedeLonga()
    => string.Join("\n",
      "# Ata",
      "**Inicio:** 2026-08-20T10:00:00",
      "**Fim:** 2026-08-21T01:48:00",
      "### Round 1",
      "## Votacao Final",
      "- product_owner: APROVO");

  [Fact]
  public void ParedeEstourada_ComTempoEfetivoDentro_Aprova()
  {
    var result = MeetingConsensusRule.Evaluate(
      AtaComParedeLonga(), Participants, timeBudgetMin: 15, effectiveMinutes: 12);

    Assert.False(result.Failed);
  }

  [Fact]
  public void ParedeEstourada_ApareceComoWarn_NaoComoFail()
  {
    var result = MeetingConsensusRule.Evaluate(
      AtaComParedeLonga(), Participants, timeBudgetMin: 15, effectiveMinutes: 12);

    Assert.Contains(result.Lines, l => l.Contains("[WARN]") && l.Contains("Parede"));
    Assert.DoesNotContain(result.Lines, l => l.Contains("[FAIL]"));
  }

  [Fact]
  public void TempoEfetivoEstourado_Reprova()
  {
    var result = MeetingConsensusRule.Evaluate(
      AtaComParedeLonga(), Participants, timeBudgetMin: 15, effectiveMinutes: 80);

    Assert.True(result.Failed);
    Assert.Contains(result.FooterLines, l => l.Contains("tempo efetivo"));
  }

  [Fact]
  public void TempoEfetivoIndisponivel_NaoReprovaPorTempo()
  {
    var result = MeetingConsensusRule.Evaluate(
      AtaComParedeLonga(), Participants, timeBudgetMin: 15, effectiveMinutes: null);

    Assert.False(result.Failed);
    Assert.Contains(result.Lines, l => l.Contains("Tempo efetivo indisponivel"));
  }

  [Fact]
  public void VotoAusente_ReprovaIndependenteDoTempo()
  {
    var result = MeetingConsensusRule.Evaluate(
      AtaComParedeLonga(), ["product_owner", "systems_architect"], timeBudgetMin: 15, effectiveMinutes: 5);

    Assert.True(result.Failed);
  }

  [Fact]
  public void SomaDeDuracoes_ViraMinutos()
    => Assert.Equal(2.5, MeetingConsensusRule.SumEffectiveMinutes([60d, 90d]));

  [Fact]
  public void DuracoesNulas_SaoIgnoradas()
    => Assert.Equal(1d, MeetingConsensusRule.SumEffectiveMinutes([60d, null]));

  [Fact]
  public void SemNenhumaDuracao_ERetornaNull()
    => Assert.Null(MeetingConsensusRule.SumEffectiveMinutes([null, null]));

  [Fact]
  public void ListaAusente_RetornaNull()
    => Assert.Null(MeetingConsensusRule.SumEffectiveMinutes(null));
}
