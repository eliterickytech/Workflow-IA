using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.Tools;

/// <summary>
/// Classifica a operacao que o modelo propos e decide se ela pode seguir (RIC-229).
///
/// <para><b>Allowlist, nao blocklist.</b> Operacao desconhecida e recusada por padrao.
/// Bloquear pelo nome "delete" pegaria o caso obvio e deixaria passar `drop`,
/// `renameCollection`, `$out` e `$merge` — que gravam ou destroem exatamente igual, e
/// sao os que passam despercebidos numa lista de proibicoes.</para>
///
/// <para><b>Vale para a GERACAO, nao so para a execucao.</b> O modulo entrega script
/// para o usuario colar no Studio 3T. Recusar so na execucao seria decorativo: o
/// `deleteMany` chegaria pronto na mao dele, com a nossa assinatura.</para>
///
/// <para><b>A recusa carrega o caminho certo quando existe.</b> Exclusao neste produto
/// e soft delete — `Active` para false, o que e um `update` permitido. Recusar sem
/// dizer isso deixaria o usuario sem saida para uma necessidade legitima, e o proximo
/// passo dele seria abrir o Studio 3T e escrever o `deleteMany` na mao.</para>
/// </summary>
public static class QueryOperationGuard
{
  private const string SoftDeleteAlternative =
    "Neste produto a exclusao e soft delete: use update de 'Active' para false. "
    + "Exemplo: db.<colecao>.updateMany(<filtro>, { $set: { Active: false } }).";

  private static readonly IReadOnlyDictionary<string, EQueryOperation> Allowed =
    new Dictionary<string, EQueryOperation>(StringComparer.OrdinalIgnoreCase)
    {
      ["find"] = EQueryOperation.Find,
      ["count"] = EQueryOperation.Count,
      ["countdocuments"] = EQueryOperation.Count,
      ["aggregate"] = EQueryOperation.Aggregate,
      ["insert"] = EQueryOperation.Insert,
      ["insertone"] = EQueryOperation.Insert,
      ["insertmany"] = EQueryOperation.Insert,
      ["update"] = EQueryOperation.Update,
      ["updateone"] = EQueryOperation.Update,
      ["updatemany"] = EQueryOperation.Update
    };

  /// <summary>
  /// Operacoes proibidas com motivo proprio. Estao aqui — em vez de cairem no "nao
  /// reconhecida" — porque a mensagem generica nao ajudaria: quem pediu uma exclusao
  /// precisa saber que existe caminho, e quem propos `$out` precisa saber que aquilo
  /// grava, o que nao e obvio para um estagio de agregacao.
  /// </summary>
  private static readonly IReadOnlyDictionary<string, string> Forbidden =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["delete"] = "Exclusao de documento nao e gerada por este modulo.",
      ["deleteone"] = "Exclusao de documento nao e gerada por este modulo.",
      ["deletemany"] = "Exclusao de documento nao e gerada por este modulo.",
      ["remove"] = "Exclusao de documento nao e gerada por este modulo.",
      ["findandmodify"] = "findAndModify pode excluir documento e nao e gerado por este modulo.",
      ["bulkwrite"] = "bulkWrite pode conter exclusao e nao e gerado por este modulo.",
      ["drop"] = "Descartar colecao e irreversivel e nao e gerado por este modulo.",
      ["dropcollection"] = "Descartar colecao e irreversivel e nao e gerado por este modulo.",
      ["dropdatabase"] = "Descartar base e irreversivel e nao e gerado por este modulo.",
      ["renamecollection"] = "Renomear colecao altera a estrutura da base e nao e gerado por este modulo.",
      ["$out"] = "O estagio $out SOBRESCREVE uma colecao inteira. Use um pipeline de leitura.",
      ["out"] = "O estagio $out SOBRESCREVE uma colecao inteira. Use um pipeline de leitura.",
      ["$merge"] = "O estagio $merge grava o resultado numa colecao. Use um pipeline de leitura.",
      ["merge"] = "O estagio $merge grava o resultado numa colecao. Use um pipeline de leitura."
    };

  /// <summary>
  /// Classifica a operacao. Nada aqui abre conexao: a recusa acontece antes de o
  /// pedido chegar perto do banco.
  /// </summary>
  public static QueryOperationVerdict Classify(string? operation)
  {
    var key = (operation ?? string.Empty).Trim();

    if (key.Length == 0)
      return QueryOperationVerdict.Reject("Nenhuma operacao foi informada.");

    if (Allowed.TryGetValue(key, out var known))
      return QueryOperationVerdict.Accept(known);

    if (Forbidden.TryGetValue(key, out var reason))
      return QueryOperationVerdict.Reject(reason, AlternativeFor(key));

    return QueryOperationVerdict.Reject(
      $"Operacao '{key}' nao esta na lista de operacoes permitidas "
      + $"({string.Join(", ", AllowedNames())}).");
  }

  /// <summary>True quando a operacao grava — o que decide COMO validar: leitura roda a
  /// query real com teto; escrita roda apenas o seletor.</summary>
  public static bool IsWrite(EQueryOperation operation)
    => operation is EQueryOperation.Insert or EQueryOperation.Update;

  /// <summary>Nomes canonicos aceitos, para mensagens de erro e para o prompt.</summary>
  public static IReadOnlyList<string> AllowedNames()
    => ["find", "count", "aggregate", "insert", "update"];

  private static string? AlternativeFor(string key)
    => key.StartsWith("delete", StringComparison.OrdinalIgnoreCase)
       || key.Equals("remove", StringComparison.OrdinalIgnoreCase)
      ? SoftDeleteAlternative
      : null;
}

/// <summary>
/// Veredito da guarda. <see cref="Operation"/> nulo significa recusada — nao existe
/// estado "permitida sem operacao".
/// </summary>
public sealed record QueryOperationVerdict(
  EQueryOperation? Operation,
  string? RejectionReason = null,
  string? Alternative = null)
{
  public bool Allowed => Operation is not null;

  public static QueryOperationVerdict Accept(EQueryOperation operation) => new(operation);

  public static QueryOperationVerdict Reject(string reason, string? alternative = null)
    => new(null, reason, alternative);
}
