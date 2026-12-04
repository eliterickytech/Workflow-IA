using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Memoria das conversas de CLI de uma EXECUCAO (RIC-66). Guarda, por tag de sessao e
/// ferramenta, o id da conversa aberta e quais blocos do prompt aquela conversa ja recebeu.
///
/// <para>Sem isto cada step e um spawn one-shot: o prompt inteiro — conhecimento recuperado,
/// indice do repositorio, texto da issue — e re-renderizado e recobrado a cada passo, embora
/// nada disso mude dentro de uma mesma execucao. Com a conversa viva, o step seguinte manda
/// so o que e novo e a ferramenta recupera o resto do proprio historico.</para>
///
/// <para>O estado nativo pertence ao executor. Kiro recupera o vinculo pelo contrato
/// IDurableCliConversations e nao reinicia automaticamente uma tarefa quando a retomada falha.
/// Os provedores anteriores mantem a politica existente de Forget.</para>
/// </summary>
public interface ICliConversationStore
{
  /// <summary>
  /// Conversa a usar no proximo turno de <paramref name="sessionTag"/> na ferramenta
  /// <paramref name="cliTool"/>. A primeira chamada devolve uma conversa nova
  /// (<see cref="CliConversation.IsNew"/> = true); as seguintes devolvem a MESMA conversa
  /// marcada para retomada.
  /// </summary>
  CliConversation NextTurn(string sessionTag, string cliTool);

  /// <summary>Marcas dos blocos que a conversa ja recebeu. Vazio para conversa nova.</summary>
  IReadOnlyCollection<string> DeliveredParts(Guid conversationId);

  /// <summary>
  /// Registra os blocos entregues num turno que TERMINOU BEM. Turno que falhou nao registra
  /// nada: o que a ferramenta nao chegou a processar nao pode ser omitido do turno seguinte.
  /// </summary>
  void RecordDelivered(Guid conversationId, IReadOnlyCollection<string> parts);

  /// <summary>
  /// Descarta a conversa: o proximo turno abre sessao nova com o prompt inteiro. Chamado
  /// quando a retomada nao produz saida — a sessao pode ter expirado do lado da ferramenta.
  /// </summary>
  void Forget(string sessionTag, string cliTool);
}

/// <summary>Recuperacao duravel opt-in; outros provedores mantem o contrato atual.</summary>
public interface IDurableCliConversations
{
  Task<(CliConversation Conversation, IReadOnlyCollection<string> Parts)> RestoreAsync(string tag, string repository, CancellationToken ct);
  Task SaveDeliveredAsync(string tag, string repository, IReadOnlyCollection<string> parts, CancellationToken ct);
}
