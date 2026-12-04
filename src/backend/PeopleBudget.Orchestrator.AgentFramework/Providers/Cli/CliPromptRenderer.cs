using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;

/// <summary>
/// Converte a conversa IChatClient (instructions + mensagens) no prompt
/// textual unico que as CLIs one-shot recebem. Mantem o formato do backend
/// CLI original (system + separador === + user) e a mesma sanitizacao:
/// YAML frontmatter inicial derruba o parser de opcoes do claude CLI.
/// </summary>
public static class CliPromptRenderer
{
  private static readonly Regex YamlFrontmatterRegex = new(
    @"^\s*---\s*\r?\n.*?\r?\n---\s*\r?\n",
    RegexOptions.Singleline | RegexOptions.Compiled);

  private static readonly Regex SectionHeaderRegex = new(
    @"^\s*===\s*(?<title>.+?)\s*===\s*$",
    RegexOptions.Multiline | RegexOptions.Compiled);

  /// <summary>
  /// Turno a entregar a CLI. <paramref name="Parts"/> sao as marcas de TODOS os blocos de
  /// usuario deste turno — os enviados e os omitidos por ja estarem na sessao. Quem registra a
  /// entrega precisa da lista inteira: omitir um bloco no turno seguinte so continua correto
  /// enquanto ele seguir marcado como conhecido.
  /// </summary>
  public sealed record CliPromptTurn(string Text, IReadOnlyCollection<string> Parts);

  /// <summary>
  /// Renderiza um turno DENTRO de uma conversa ja aberta (RIC-66): bloco de usuario cuja marca
  /// esta em <paramref name="deliveredParts"/> vira uma linha de referencia em vez do texto
  /// inteiro — a ferramenta ja o tem no historico da propria sessao.
  ///
  /// <para>A decisao e por CONTEUDO, nao por nome de secao. Uma lista fixa de blocos
  /// dispensaveis erraria nos dois sentidos: omitiria o <c>REPOSITORY INDEX</c> de um step que
  /// nunca o recebeu (o passo anterior era de negocio e roda sem indice) e reenviaria os
  /// artefatos da atividade, que mudam de um passo para o outro. A marca e o hash do texto:
  /// bloco identico ao ja entregue e omitido, bloco alterado vai por inteiro.</para>
  ///
  /// <para>As INSTRUCOES de sistema nunca sao omitidas: cada step e um agente diferente, com
  /// papel, formato de saida e contrato de campos proprios. O que se economiza aqui e o
  /// contexto compartilhado da execucao, que e onde esta o volume.</para>
  /// </summary>
  public static CliPromptTurn RenderTurn(
    IEnumerable<ChatMessage> messages,
    ChatOptions? options,
    string? preamble,
    IReadOnlyCollection<string> deliveredParts)
  {
    var materialized = messages as IList<ChatMessage> ?? messages.ToList();
    var fingerprints = FingerprintsOf(materialized);

    if (deliveredParts.Count == 0)
      return new CliPromptTurn(Render(materialized, options, preamble), fingerprints);

    var known = new HashSet<string>(deliveredParts, StringComparer.Ordinal);

    var condensed = materialized
      .Select(message => IsUserSection(message) && known.Contains(Fingerprint(message.Text))
        ? new ChatMessage(message.Role, AlreadyDeliveredMarker(message.Text))
        : message)
      .ToList();

    return new CliPromptTurn(Render(condensed, options, preamble), fingerprints);
  }

  /// <summary>
  /// Linha que substitui um bloco ja entregue. Referencia explicita, nao silencio: um bloco que
  /// simplesmente some faz o agente concluir que a informacao nao existe e sair procurando no
  /// disco o que ja esta na conversa dele.
  /// </summary>
  private static string AlreadyDeliveredMarker(string? text)
  {
    var title = SectionHeaderRegex.Match(text ?? string.Empty) is { Success: true } match
      ? match.Groups["title"].Value
      : "BLOCO ANTERIOR";

    return $"=== {title} === (inalterado - ja enviado nesta sessao; use o que voce ja tem)";
  }

  private static bool IsUserSection(ChatMessage message)
    => message.Role == ChatRole.User && !string.IsNullOrWhiteSpace(message.Text);

  private static IReadOnlyCollection<string> FingerprintsOf(IEnumerable<ChatMessage> messages)
    => messages
      .Where(IsUserSection)
      .Select(message => Fingerprint(message.Text))
      .Distinct(StringComparer.Ordinal)
      .ToArray();

  /// <summary>Marca de um bloco: hash do texto ja sanitizado, para que uma diferenca de
  /// frontmatter ou de espaco nas bordas nao faca o mesmo conteudo parecer novo.</summary>
  private static string Fingerprint(string? text)
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Sanitize(text))));

  public static string Render(
    IEnumerable<ChatMessage> messages,
    ChatOptions? options,
    string? preamble = null)
  {
    var systemParts = new List<string>();
    var turns = new List<(ChatRole Role, string Text)>();

    var instructions = Sanitize(options?.Instructions);
    if (instructions.Length > 0)
      systemParts.Add(instructions);

    foreach (var message in messages)
    {
      var text = Sanitize(message.Text);
      if (text.Length == 0)
        continue;

      if (message.Role == ChatRole.System)
        systemParts.Add(text);
      else
        turns.Add((message.Role, text));
    }

    var builder = new StringBuilder();

    if (!string.IsNullOrWhiteSpace(preamble))
    {
      builder.AppendLine(preamble.TrimEnd());
      builder.AppendLine();
    }

    var toolsSection = RenderTools(options?.Tools);
    if (toolsSection.Length > 0)
      systemParts.Add(toolsSection);

    if (systemParts.Count > 0)
    {
      builder.AppendLine(string.Join("\n\n", systemParts));
      builder.AppendLine();
      builder.AppendLine("===");
      builder.AppendLine();
    }

    if (turns.All(turn => turn.Role == ChatRole.User))
    {
      builder.Append(string.Join("\n\n", turns.Select(turn => turn.Text)));
    }
    else
    {
      foreach (var (role, text) in turns)
      {
        builder.AppendLine($"[{RoleLabel(role)}]");
        builder.AppendLine(text);
        builder.AppendLine();
      }
    }

    return builder.ToString().TrimEnd();
  }

  /// <summary>Textualizacao das tools de ChatOptions (RIC-61 I7): a CLI nao
  /// tem function-calling nativo do MAF, entao a lista vira texto de system e
  /// a invocacao segue o protocolo textual do tool-loop (bloco ```mcp-tool```
  /// interpretado pelo McpToolCallParser).</summary>
  private static string RenderTools(IList<AITool>? tools)
  {
    if (tools is null || tools.Count == 0)
      return string.Empty;

    var entries = tools
      .OfType<AIFunction>()
      .Select(function => $"- {function.Name}: {Sanitize(function.Description)}")
      .ToList();

    if (entries.Count == 0)
      return string.Empty;

    return $"""
      === AGENT TOOLS (MAF) ===
      {string.Join("\n", entries)}
      """;
  }

  private static string RoleLabel(ChatRole role)
  {
    if (role == ChatRole.Assistant) return "ASSISTANT";
    if (role == ChatRole.Tool) return "TOOL";
    return "USER";
  }

  private static string Sanitize(string? text)
  {
    if (string.IsNullOrWhiteSpace(text)) return string.Empty;
    return YamlFrontmatterRegex.Replace(text, string.Empty).Trim();
  }
}
