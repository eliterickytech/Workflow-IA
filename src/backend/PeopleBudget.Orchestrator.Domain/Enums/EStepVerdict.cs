namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Veredito qualitativo de um step do workflow, distinto do sucesso tecnico.
/// Um step pode terminar sem excecao (sucesso tecnico) e ainda assim receber
/// <see cref="Adjust"/> de um verificador, o que faz o grafo voltar a um step
/// anterior levando o feedback.
///
/// Os nomes de fronteira usados pelos agentes e por <c>execution_gates</c>
/// (ENTREGUE / AJUSTAR / BLOQUEADO) sao traduzidos para estes membros na borda
/// que produz o veredito; o dominio nao carrega o vocabulario textual.
/// </summary>
public enum EStepVerdict
{
  /// <summary>Nenhum verificador se pronunciou. Equivale ao par sucesso/falha
  /// puro que existia antes do envelope de transicao.</summary>
  None = 0,

  /// <summary>Entrega aceita; o grafo segue pelo caminho de sucesso.</summary>
  Delivered = 1,

  /// <summary>Entrega incompleta ou com falhas; o grafo volta ao step alvo
  /// levando o feedback para a reexecucao.</summary>
  Adjust = 2,

  /// <summary>Impedimento que a reexecucao nao resolve; escala sem consumir
  /// iteracoes do loop.</summary>
  Blocked = 3
}
