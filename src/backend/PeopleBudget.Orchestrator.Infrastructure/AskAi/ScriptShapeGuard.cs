namespace PeopleBudget.Orchestrator.Infrastructure.AskAi;

/// <summary>
/// Ultima conferencia antes de o script sair: ele tem dry-run e a exclusao esta comentada?
/// (RIC-229)
///
/// <para>A propriedade que este guard defende: <b>colar o script inteiro no Studio 3T e mandar
/// rodar nao pode APAGAR nada.</b> Apagar deve exigir descomentar de proposito.</para>
///
/// <para>O escopo foi reduzido em 08/08 a pedido do produto: so <c>deleteOne</c> e
/// <c>deleteMany</c> reprovam. Update, insert, <c>$out</c>, <c>$merge</c>, <c>drop</c> e
/// <c>bulkWrite</c> passam descomentados — o script gerado e material de trabalho, e travar
/// escrita atrapalhava mais do que protegia.</para>
///
/// <para><b>Consequencia que precisa estar dita:</b> neste produto excluir e DESATIVAR — soft
/// delete pelo campo <c>Active</c>, que e um <c>update</c>. Entao o caminho de exclusao que o
/// produto realmente usa NAO e barrado por este guard. Ele protege contra o delete fisico, que
/// e irreversivel; a exclusao logica passa como qualquer outra escrita.</para>
///
/// <para>Existe como codigo — e nao apenas como instrucao no prompt — porque o modelo esquece.
/// Uma instrucao que so vale quando o modelo lembra nao e uma trava.</para>
///
/// <para>A deteccao de "linha comentada" cobre <c>//</c> no inicio da linha, que e o formato que
/// o prompt manda gerar. Comentario de bloco nao e reconhecido de proposito: o script que usa
/// <c>/* */</c> para desligar a exclusao e reprovado e volta para o agente reescrever no formato
/// esperado — falso negativo aqui custa uma reescrita, falso positivo custaria um delete solto.</para>
/// </summary>
public static class ScriptShapeGuard
{
  /// <summary>
  /// Chamadas que APAGAM dado fisicamente. Fora de comentario, reprovam o script.
  ///
  /// <para>Todas terminam em <c>(</c> de proposito: e a fronteira que impede casar com um nome
  /// mais longo. Foi assim que <c>$merge</c> reprovava <c>$mergeObjects</c> — operador de
  /// LEITURA, usado no <c>$replaceRoot</c> que achata um <c>$group</c> — e derrubava script
  /// correto. Token sem fronteira nesta lista volta a criar esse falso positivo.</para>
  /// </summary>
  private static readonly string[] DeleteCalls = ["deleteone(", "deletemany("];

  /// <summary>Chamadas de LEITURA. Ao menos uma fora de comentario e o dry-run.</summary>
  private static readonly string[] ReadCalls =
  [
    "find(", "countdocuments(", "count(", "aggregate(", "distinct(", "estimateddocumentcount("
  ];

  public static ScriptShapeVerdict Inspect(string? script)
  {
    if (string.IsNullOrWhiteSpace(script))
      return ScriptShapeVerdict.Reject("O script veio vazio.");

    var active = script
      .Split('\n')
      .Select(line => line.Trim())
      .Where(line => line.Length > 0 && !line.StartsWith("//", StringComparison.Ordinal))
      .ToList();

    var uncommentedDelete = active.FirstOrDefault(line =>
      DeleteCalls.Any(call => line.Contains(call, StringComparison.OrdinalIgnoreCase)));

    if (uncommentedDelete is not null)
      return ScriptShapeVerdict.Reject(
        "O script tem uma EXCLUSAO descomentada: "
        + $"'{Shorten(uncommentedDelete)}'. O passo que apaga deve sair comentado, para que "
        + "colar o script inteiro e rodar nao apague nada.");

    var hasDryRun = active.Any(line =>
      ReadCalls.Any(call => line.Contains(call, StringComparison.OrdinalIgnoreCase)));

    return hasDryRun
      ? ScriptShapeVerdict.Approve()
      : ScriptShapeVerdict.Reject(
        "O script nao tem passo de dry-run. O primeiro passo deve ser uma leitura que "
        + "mostre o que seria afetado, sem alterar nada.");
  }

  private static string Shorten(string line)
    => line.Length <= 80 ? line : string.Concat(line.AsSpan(0, 77), "...");
}

/// <summary>Resultado da conferencia de forma. Script reprovado nao chega ao usuario:
/// volta para o agente com o motivo.</summary>
public sealed record ScriptShapeVerdict(bool Approved, string? RejectionReason = null)
{
  public static ScriptShapeVerdict Approve() => new(true);

  public static ScriptShapeVerdict Reject(string reason) => new(false, reason);
}
