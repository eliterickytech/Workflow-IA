using System.Collections.Concurrent;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Conversas de CLI. Kiro usa journal duravel; os demais provedores mantem memoria em processo.
///
/// <para>O vinculo Kiro inclui canal, host, conta, usuario, projeto e repositorio. Persistir
/// o ID nao transfere o estado nativo a outro executor: a verificacao do journal impede isso.</para>
///
/// <para>Singleton, como o <see cref="CliSessionManager"/>: dois steps da mesma execucao
/// precisam enxergar a mesma conversa, e steps de execucoes diferentes nao podem se cruzar —
/// e o que a tag por execucao garante.</para>
/// </summary>
public sealed class CliConversationStore(KiroSessionJournal? journal = null) : ICliConversationStore, IDurableCliConversations
{
  private readonly ConcurrentDictionary<string, Guid> _conversations = new(StringComparer.OrdinalIgnoreCase);
  private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> _delivered = new();

  public async Task<(CliConversation Conversation, IReadOnlyCollection<string> Parts)> RestoreAsync(string tag, string repository, CancellationToken ct)
  {
    if (journal is null)
    {
      var local = NextTurn(tag, "kiro");
      return (local, DeliveredParts(local.Id));
    }
    var state = await journal.OpenAsync(tag, repository, ct);
    return (new(state.ConversationId, state.Status == "Idle"), state.DeliveredParts);
  }

  public async Task SaveDeliveredAsync(string tag, string repository, IReadOnlyCollection<string> parts, CancellationToken ct)
  {
    if (journal is null) { RecordDelivered(NextTurn(tag, "kiro").Id, parts); return; }
    var state = await journal.OpenAsync(tag, repository, ct);
    await journal.SaveAsync(state with { DeliveredParts = state.DeliveredParts.Concat(parts).Distinct(StringComparer.Ordinal).ToArray() }, ct);
  }

  /// <summary>
  /// Abre ou retoma a conversa da execucao.
  ///
  /// <para>Usa <c>TryAdd</c> em vez de <c>GetOrAdd</c> com factory: o
  /// <see cref="ConcurrentDictionary{TKey,TValue}"/> NAO garante que a factory rode uma
  /// unica vez. Sob steps paralelos varias threads a executavam, o dicionario aceitava
  /// so um valor — o id saia correto — mas TODAS marcavam <c>isNew</c>, e mais de um
  /// step se achava dono da conversa recem-aberta. <c>TryAdd</c> devolve verdadeiro
  /// para exatamente uma thread, que e a semantica pedida.</para>
  ///
  /// <para>O laco cobre a janela entre um <c>TryAdd</c> que perde e a leitura seguinte:
  /// se um <see cref="Forget"/> remover a chave nesse intervalo, a proxima volta abre a
  /// conversa de novo em vez de devolver um id inexistente.</para>
  /// </summary>
  public CliConversation NextTurn(string sessionTag, string cliTool)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(sessionTag);
    ArgumentException.ThrowIfNullOrWhiteSpace(cliTool);

    var key = KeyOf(sessionTag, cliTool);

    while (true)
    {
      if (_conversations.TryGetValue(key, out var existing))
        return new CliConversation(existing, IsNew: false);

      var candidate = Guid.NewGuid();
      if (_conversations.TryAdd(key, candidate))
        return new CliConversation(candidate, IsNew: true);
    }
  }

  /// <inheritdoc />
  public IReadOnlyCollection<string> DeliveredParts(Guid conversationId)
    => _delivered.TryGetValue(conversationId, out var parts)
      ? parts.Keys.ToArray()
      : Array.Empty<string>();

  /// <inheritdoc />
  public void RecordDelivered(Guid conversationId, IReadOnlyCollection<string> parts)
  {
    if (parts.Count == 0)
      return;

    var known = _delivered.GetOrAdd(conversationId, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));

    foreach (var part in parts)
      known.TryAdd(part, 0);
  }

  /// <inheritdoc />
  public void Forget(string sessionTag, string cliTool)
  {
    if (_conversations.TryRemove(KeyOf(sessionTag, cliTool), out var id))
      _delivered.TryRemove(id, out _);
  }

  /// <summary>
  /// A ferramenta entra na chave junto com a tag: trocar de CLI no meio de uma execucao
  /// (fallback de provider, retry manual) nao pode tentar retomar no claude uma sessao que
  /// existe no copilot.
  /// </summary>
  private static string KeyOf(string sessionTag, string cliTool) => $"{sessionTag}|{cliTool}";
}
