using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>
/// Marca do repositorio CENTRALIZADOR de IA (RIC-235).
///
/// <para>Motivo: em 10/08/2026 o ProductOwner leu no `AGENTS.md` do `hr-peoplebudget-management`
/// que `.ai/` e `data/` seriam juncoes para o hub, nao encontrou nenhuma das duas — o modelo de
/// juncoes foi substituido pela materializacao sob demanda na RIC-148 —, saiu procurando um
/// repositorio que as tivesse e parou no `hr-peoplebudget-instructions`, onde escreveu artefatos
/// e REMOVEU arquivos, fora de qualquer escopo da execucao.</para>
///
/// <para>Com a marca, o hub deixa de ser deduzido pela presenca acidental de pastas.</para>
/// </summary>
public class DefaultAiSubProjectTests
{
  private static UserProjectMembership Membership()
    => UserProjectMembership.Create(
      new ProjectId(Guid.NewGuid()), "user@test.local", null, null, "Teste");

  private static SubProjectPath Path(string path, bool isDefault = false)
    => SubProjectPath.Create(new SubProjectId(Guid.NewGuid()), path, isActive: true, isDefaultForAI: isDefault);

  [Fact]
  public void UmMarcado_ShouldSerODefault()
  {
    var membership = Membership();

    membership.SetSubProjectPaths([Path(@"C:\repo\management"), Path(@"C:\Projetos\hr-workflow-ai", true)]);

    Assert.Equal(@"C:\Projetos\hr-workflow-ai", membership.DefaultAIPath);
  }

  /// <summary>
  /// A regra que o usuario pediu: ligar um desliga os outros. Dois centralizadores marcados
  /// devolveriam o agente a situacao de escolher — que e o que a marca existe para eliminar.
  /// </summary>
  [Fact]
  public void DoisMarcados_ShouldManterApenasUm()
  {
    var membership = Membership();

    membership.SetSubProjectPaths([Path(@"C:\a", true), Path(@"C:\b", true), Path(@"C:\c")]);

    Assert.Single(membership.SubProjectPaths.Where(p => p.IsDefaultForAI));
  }

  /// <summary>
  /// Vence o ULTIMO marcado. Quando o operador liga o toggle de um subprojeto na tela, a
  /// intencao e que aquele passe a valer: manter o antigo faria o clique nao surtir efeito.
  /// </summary>
  [Fact]
  public void DoisMarcados_ShouldVencerOUltimo()
  {
    var membership = Membership();

    membership.SetSubProjectPaths([Path(@"C:\antigo", true), Path(@"C:\novo", true)]);

    Assert.Equal(@"C:\novo", membership.DefaultAIPath);
  }

  /// <summary>Nenhum marcado devolve null — e o chamador precisa TRATAR isso, nao sair
  /// procurando pastas pelo disco, que foi exatamente o que causou o incidente.</summary>
  [Fact]
  public void NenhumMarcado_ShouldDevolverNulo()
  {
    var membership = Membership();

    membership.SetSubProjectPaths([Path(@"C:\a"), Path(@"C:\b")]);

    Assert.Null(membership.DefaultAIPath);
  }

  /// <summary>Marcado porem INATIVO nao vale: caminho desativado nao existe na maquina, e
  /// devolve-lo seria mandar o agente para um lugar que nao esta la.</summary>
  [Fact]
  public void MarcadoMasInativo_ShouldNaoValer()
  {
    var membership = Membership();
    var inativo = SubProjectPath.Create(
      new SubProjectId(Guid.NewGuid()), @"C:\hub", isActive: false, isDefaultForAI: true);

    membership.SetSubProjectPaths([inativo]);

    Assert.Null(membership.DefaultAIPath);
  }

  [Fact]
  public void ListaVazia_ShouldNaoQuebrar()
  {
    var membership = Membership();

    membership.SetSubProjectPaths([]);

    Assert.Null(membership.DefaultAIPath);
    Assert.Empty(membership.SubProjectPaths);
  }
}
