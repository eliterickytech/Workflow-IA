using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;

/// <summary>
/// Envelope que flui pelas arestas do grafo MAF entre steps.
///
/// <see cref="Success"/> continua decidindo qual aresta roteia (condicao no
/// edge) e <see cref="Output"/> carrega o ULTIMO output de sucesso — em falha,
/// o ramo de failure recebe o output do step anterior bem-sucedido (paridade
/// com o executor legado).
///
/// Os demais campos sustentam condicoes, join e loop: <see cref="Verdict"/> e
/// <see cref="Fields"/> alimentam o roteamento por valor; <see cref="Feedback"/>
/// e o que faz uma reexecucao produzir saida diferente da anterior; e
/// <see cref="FromStepId"/> identifica a aresta percorrida, base da contagem
/// por aresta e da identificacao de ramo no join.
/// </summary>
public sealed record StepTransition(
  bool Success,
  string? Output,
  EStepVerdict Verdict = EStepVerdict.None,
  IReadOnlyDictionary<string, IReadOnlyList<string>>? Fields = null,
  string? Feedback = null,
  Guid? FromStepId = null,
  int? ConvergenceCount = null)
{
  /// <summary>Mensagem que entra no grafo pela raiz: nao veio de aresta
  /// nenhuma, entao <see cref="FromStepId"/> e null. O <paramref name="feedback"/>
  /// carrega o comentario HUMANO de um "Ajustar" (RIC-209) — ate aqui o campo so
  /// transportava feedback gerado por agente, e a retomada entrava sempre com null,
  /// entao o que o usuario escrevia nao chegava ao step.</summary>
  /// <summary>
  /// Envelope de ENTRADA do grafo. Carrega tambem os campos do ultimo passo concluido
  /// (RIC-227): ao retomar depois de um gate, o grafo reinicia e as rotas condicionais sao
  /// avaliadas contra ESTE envelope.
  ///
  /// <para>Sem os campos aqui, toda rota por valor que venha DEPOIS de um passo com gate cai
  /// no caminho padrao — a condicao nao tem o que avaliar. Foi o que aconteceu no teste de
  /// 04/08: o Product Owner declarou <c>aderencia_refinamento = 95</c>, acima do corte de 90,
  /// e mesmo assim o fluxo abriu a mesa redonda que o atalho existia para pular.</para>
  /// </summary>
  public static StepTransition Root(
    string? previousOutput,
    string? feedback = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? fields = null)
    => new(true, previousOutput, Feedback: feedback, Fields: fields);
}

/// <summary>
/// Sinal terminal emitido via YieldOutputAsync quando o grafo para sem
/// completar naturalmente: falha sem ramo de failure, pausa por aprovacao
/// ou estouro da guarda de iteracoes. O host traduz para a semantica do
/// WorkflowExecutorBase (throw -> Fail; aprovacao -> retorna pausado).
///
/// Permanece SEPARADO do envelope — sao semanticas distintas — mas carrega o
/// envelope que estava em transito, para diagnostico de quem parou e por que.
/// </summary>
public sealed record WorkflowHalt(
  bool Failed,
  string? Error,
  bool AwaitingApproval,
  StepTransition? Transition = null);
