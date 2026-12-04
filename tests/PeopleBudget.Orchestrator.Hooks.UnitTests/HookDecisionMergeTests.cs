using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Fusao das decisoes de um evento numa resposta so (RIC-261).
///
/// <para>Antes, cada hook era um processo e o proprio harness combinava os resultados. Trazer
/// a regra para o dominio a torna testavel — e ela tem sutilezas que, erradas, desligam
/// guardrail sem qualquer sinal: um bloqueio engolido por um allow vira tool call liberada.</para>
/// </summary>
public class HookDecisionMergeTests
{
  [Fact]
  public void SemDecisoes_Libera()
    => Assert.Equal(EHookAction.Allow, HookDecisionMerge.Merge([]).Action);

  [Fact]
  public void UmaDecisaoSo_PassaIntacta()
  {
    var original = HookDecision.Block("motivo unico");

    Assert.Equal(original, HookDecisionMerge.Merge([original]));
  }

  /// <summary>Um unico bloqueio no meio de varios allows recusa a acao.</summary>
  [Fact]
  public void UmBloqueioEntreAllows_Recusa()
  {
    var merged = HookDecisionMerge.Merge(
      [HookDecision.Allow(), HookDecision.Block("fora de escopo"), HookDecision.Allow()]);

    Assert.Equal(EHookAction.Block, merged.Action);
    Assert.Contains("fora de escopo", merged.Message);
  }

  /// <summary>
  /// TODAS as razoes aparecem, nao so a primeira. Quem escreveu fora de escopo E com
  /// comentario inline precisa saber das duas — senao corrige uma, tenta de novo e leva a
  /// outra na cara.
  /// </summary>
  [Fact]
  public void VariosBloqueios_MostramTodasAsRazoes()
  {
    var merged = HookDecisionMerge.Merge(
      [HookDecision.Block("fora de escopo"), HookDecision.Block("comentario inline")]);

    Assert.Equal(EHookAction.Block, merged.Action);
    Assert.Contains("fora de escopo", merged.Message);
    Assert.Contains("comentario inline", merged.Message);
  }

  /// <summary>Aviso sobre o mesmo conteudo recusado viaja junto do bloqueio.</summary>
  [Fact]
  public void BloqueioComAviso_LevaOsDois()
  {
    var merged = HookDecisionMerge.Merge(
      [HookDecision.Warn("segredo suspeito"), HookDecision.Block("fora de escopo")]);

    Assert.Equal(EHookAction.Block, merged.Action);
    Assert.Contains("segredo suspeito", merged.Message);
    Assert.Contains("fora de escopo", merged.Message);
  }

  /// <summary>
  /// Num bloqueio o contexto e descartado: a acao nao vai acontecer, entao injetar contexto
  /// sobre ela so gastaria janela do agente.
  /// </summary>
  [Fact]
  public void BloqueioDescartaContexto()
  {
    var merged = HookDecisionMerge.Merge(
      [HookDecision.Context("contexto da sessao"), HookDecision.Block("recusado")]);

    Assert.Equal(EHookAction.Block, merged.Action);
    Assert.DoesNotContain("contexto da sessao", merged.Message);
  }

  [Fact]
  public void VariosAvisos_SeAcumulam()
  {
    var merged = HookDecisionMerge.Merge(
      [HookDecision.Warn("primeiro"), HookDecision.Allow(), HookDecision.Warn("segundo")]);

    Assert.Equal(EHookAction.Warn, merged.Action);
    Assert.Contains("primeiro", merged.Message);
    Assert.Contains("segundo", merged.Message);
  }

  /// <summary>SessionStart tem cinco hooks de contexto: todos precisam chegar ao agente.</summary>
  [Fact]
  public void VariosContextos_ViramUmBlocoSo()
  {
    var merged = HookDecisionMerge.Merge(
      [HookDecision.Context("projeto X", "SessionStart"),
       HookDecision.Context("execucao ativa Y", "SessionStart")]);

    Assert.Equal(EHookAction.Context, merged.Action);
    Assert.Contains("projeto X", merged.Message);
    Assert.Contains("execucao ativa Y", merged.Message);
    Assert.Equal("SessionStart", merged.EventName);
  }

  /// <summary>Sem bloqueio, o aviso entra junto do contexto em vez de ser perdido.</summary>
  [Fact]
  public void ContextoComAviso_PreservaOsDois()
  {
    var merged = HookDecisionMerge.Merge(
      [HookDecision.Context("contexto", "Stop"), HookDecision.Warn("aviso")]);

    Assert.Equal(EHookAction.Context, merged.Action);
    Assert.Contains("contexto", merged.Message);
    Assert.Contains("aviso", merged.Message);
  }

  [Fact]
  public void TodosAllow_Libera()
    => Assert.Equal(
      EHookAction.Allow,
      HookDecisionMerge.Merge([HookDecision.Allow(), HookDecision.Allow()]).Action);
}
