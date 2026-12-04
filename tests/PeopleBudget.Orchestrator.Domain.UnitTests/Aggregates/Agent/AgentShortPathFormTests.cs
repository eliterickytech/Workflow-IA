using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>
/// Selecao da forma de prompt quando o refinamento ja existe (RIC-233).
///
/// <para>O que precisa ficar travado: o caminho completo e o padrao. Encurtar exige as duas
/// condicoes — refinamento aderente E forma curta cadastrada — porque um agente sem forma
/// curta que recebesse prompt reduzido ficaria sem instrucao nenhuma.</para>
/// </summary>
public class AgentShortPathFormTests
{
  private static Agent Sut()
    => Agent.Create("SystemsArchitect", "arquiteto", Guid.NewGuid());

  private static readonly PromptFormId Full = new(Guid.NewGuid());
  private static readonly PromptFormId Short = new(Guid.NewGuid());

  [Fact]
  public void ComFormaCurtaERefinamentoAderente_ShouldUsarAForma()
  {
    var agent = Sut();
    agent.AdoptPromptForm(Full, new Dictionary<string, string>());
    agent.AdoptShortPathForm(Short);

    Assert.Equal(Short, agent.ResolvePromptForm(refinementAllowsShortPath: true));
  }

  [Fact]
  public void ComFormaCurtaMasSemRefinamento_ShouldUsarACompleta()
  {
    var agent = Sut();
    agent.AdoptPromptForm(Full, new Dictionary<string, string>());
    agent.AdoptShortPathForm(Short);

    Assert.Equal(Full, agent.ResolvePromptForm(refinementAllowsShortPath: false));
  }

  /// <summary>Agente que ainda nao migrou continua com a forma de sempre, mesmo havendo
  /// refinamento — e o que permite migrar um papel por vez.</summary>
  [Fact]
  public void SemFormaCurtaCadastrada_ShouldUsarACompletaAindaQueHajaRefinamento()
  {
    var agent = Sut();
    agent.AdoptPromptForm(Full, new Dictionary<string, string>());

    Assert.Equal(Full, agent.ResolvePromptForm(refinementAllowsShortPath: true));
  }

  [Fact]
  public void FormaCurtaPodeSerRemovida()
  {
    var agent = Sut();
    agent.AdoptPromptForm(Full, new Dictionary<string, string>());
    agent.AdoptShortPathForm(Short);

    agent.AdoptShortPathForm(null);

    Assert.Null(agent.PromptFormIdWhenRefined);
    Assert.Equal(Full, agent.ResolvePromptForm(refinementAllowsShortPath: true));
  }
}
