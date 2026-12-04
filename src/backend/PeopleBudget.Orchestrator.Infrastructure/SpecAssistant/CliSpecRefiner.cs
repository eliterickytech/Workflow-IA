using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.SpecAssistant;

/// <summary>
/// Entrevista iterativa de refinamento de ISSUE via CLI (estrategia CLI-only,
/// mesmo desenho do CliAnswerGenerator): monta o prompt a partir dos templates
/// EDITAVEIS em .ai/_shared/templates/spec-assistant/{prompt,result}/{modo}.md,
/// injeta {{CONVERSATION}}/{{CONTEXT}}/{{OUTPUT_FORMAT}} e parseia a resposta
/// nas secoes [MENSAGEM]/[ARTEFATO]/[CERTEZA]/[PRONTO].
/// Contexto RAG: busca por palavra-chave sobre a ultima mensagem da PO
/// (negocio = lanes de documentacao; tecnico = todas, incluindo codigo).
/// </summary>
public class CliSpecRefiner : ISpecRefiner
{
  private readonly IPromptCompletion _completion;
  private readonly IRagTextSearch _search;
  private readonly IJiraIssueReader _jira;
  private readonly IUserRepository _users;
  private readonly IConfiguration _config;
  private readonly ILogger<CliSpecRefiner> _logger;

  /// <summary>Gatilho "/ISSUE CHAVE-123" (inicio da mensagem; texto livre depois).</summary>
  private static readonly Regex IssueTrigger = new(
    @"^\s*/issue\s+([A-Za-z][A-Za-z0-9_]*-\d+)\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex AnsiCsi = new(@"\x1B\[[0-?]*[ -/]*[@-~]", RegexOptions.Compiled);
  private static readonly Regex AnsiOsc = new(@"\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)", RegexOptions.Compiled);
  private static readonly Regex CtrlChars = new(@"[\x00-\x08\x0B\x0C\x0E-\x1F]", RegexOptions.Compiled);
  /// <summary>Comentario HTML dos templates (nota para quem edita, nao para o modelo). O marcador
  /// de documento (<c>&lt;!-- arquivo: X --&gt;</c>) fica: sem ele o modelo nunca via o marcador que
  /// o template pede, e a publicacao no tracker precisa dele para achar o <c>tracker.md</c>.</summary>
  private static readonly Regex HtmlComment = new(
    @"<!--(?!\s*(?:arquivo|file)\s*:).*?-->", RegexOptions.Singleline | RegexOptions.Compiled);

  public CliSpecRefiner(
    IPromptCompletion completion,
    IRagTextSearch search,
    IJiraIssueReader jira,
    IUserRepository users,
    IConfiguration config,
    ILogger<CliSpecRefiner> logger)
  {
    _completion = completion;
    _search = search;
    _jira = jira;
    _users = users;
    _config = config;
    _logger = logger;
  }

  public async Task<SpecTurnResult> NextTurnAsync(
    string mode, IReadOnlyList<SpecTurnMessage> conversation, string userId,
    string? currentArtifact = null, SpecCliSession? cliSession = null, CancellationToken ct = default)
  {
    var style = mode == "tecnico" ? "tecnico" : "negocio";
    conversation = conversation.Select(m => m with { Content = EscapedSpecText.Unescape(m.Content) }).ToList();
    if (currentArtifact is not null)
      currentArtifact = EscapedSpecText.Unescape(currentArtifact);

    var issueCache = new Dictionary<string, JiraIssueContext?>(StringComparer.OrdinalIgnoreCase);
    var expanded = new List<SpecTurnMessage>(conversation.Count);
    SpecIssueRef? issueLoaded = null;
    string? issueError = null;

    for (var i = 0; i < conversation.Count; i++)
    {
      var msg = conversation[i];
      var trigger = msg.Role == "po" ? IssueTrigger.Match(msg.Content) : Match.Empty;
      if (!trigger.Success)
      {
        expanded.Add(msg);
        continue;
      }

      var key = trigger.Groups[1].Value.ToUpperInvariant();
      if (!issueCache.TryGetValue(key, out var issue))
      {
        issue = await _jira.GetIssueAsync(userId, key, ct);
        issueCache[key] = issue;
      }

      var isLast = i == conversation.Count - 1
        || conversation.Skip(i + 1).All(m => m.Role != "po");

      if (issue is null)
      {
        if (isLast)
          issueError = $"Nao consegui importar a {key} do Jira (verifique a chave e o tracker configurado em Configuracao pessoal).";
        expanded.Add(msg);
        continue;
      }

      if (isLast)
        issueLoaded = new SpecIssueRef(issue.Key, issue.Summary, issue.Comments.Count);

      var extraText = msg.Content[trigger.Length..].Trim();
      expanded.Add(msg with { Content = FormatIssue(issue, extraText) });
    }

    var lastLoaded = issueCache.Values.LastOrDefault(v => v is not null);
    var query = lastLoaded is not null
      ? $"{lastLoaded.Summary} {Truncate(lastLoaded.Description, 300)}"
      : expanded.LastOrDefault(m => m.Role == "po")?.Content ?? string.Empty;
    ERAGDocumentType? lane = style == "tecnico" ? null : ERAGDocumentType.Documentation;
    var hits = query.Length > 0
      ? await _search.SearchAsync(query, lane, topK: 6, ct)
      : Array.Empty<KeywordKnowledgeHit>();

    var promptTemplate = LoadTemplate("prompt", style)
      ?? throw new InvalidOperationException($"Template spec-assistant/prompt/{style}.md nao encontrado.");
    var outputFormat = LoadTemplate("result", style) ?? string.Empty;

    var user = await _users.GetByIdAsync(UserId.FromString(userId), ct);
    var userName = user is { PrimaryDisplayName.Length: > 0 } ? user.PrimaryDisplayName
      : user is { PrimaryEmail.Length: > 0 } ? user.PrimaryEmail
      : "PO";

    var opening = promptTemplate
      .Replace("{{CONVERSATION}}", FormatConversation(expanded))
      .Replace("{{ARTEFATO_ATUAL}}", FormatCurrentArtifact(currentArtifact))
      .Replace("{{CONTEXT}}", FormatContext(hits))
      .Replace("{{OUTPUT_FORMAT}}", outputFormat)
      .Replace("{{USER_NAME}}", userName)
      .Replace("{{TODAY}}", DateTime.Now.ToString("dd/MM/yyyy"))
      .Replace('"', '\'');

    var artifactHash = HashArtifact(currentArtifact);
    var sessionKnowsArtifact = cliSession is not null
      && string.Equals(cliSession.ArtifactHash, artifactHash, StringComparison.Ordinal);

    var continuation = BuildContinuation(
      style, expanded, outputFormat, hits, sessionKnowsArtifact ? null : currentArtifact);

    _logger.LogInformation(
      "CliSpecRefiner: turno via LLM default (mode={Mode}, turnos={Turns}, trechos={Hits}, issue={Issue}, " +
      "artefatoLen={ArtLen}, aberturaLen={Len}, continuacaoLen={ContLen}, sessao={Session}).",
      style, conversation.Count, hits.Count, issueLoaded?.Key ?? "-", currentArtifact?.Length ?? 0,
      opening.Length, continuation?.Length ?? 0, cliSession?.Id.ToString() ?? "-");

    var completion = await _completion.CompleteAsync(
      "spec-assistant", ResolveCwd(),
      new PromptTurn(opening, continuation, cliSession?.Id, cliSession?.Tool),
      userId, ct);

    var output = Clean(completion.Output ?? string.Empty);

    var nextSession = completion is { CliSessionId: { } sessionId, CliTool: { } sessionTool }
      ? new SpecCliSession(sessionId, sessionTool, artifactHash)
      : null;

    if (string.IsNullOrWhiteSpace(output))
    {
      return new SpecTurnResult(
        "Nao consegui processar este turno agora. Tente novamente em instantes.",
        string.Empty, 0, false, hits, issueLoaded, issueError, nextSession);
    }

    var parsed = Parse(output, hits);
    if (style == "tecnico" && string.IsNullOrWhiteSpace(parsed.Artifact))
      parsed = parsed with { Artifact = currentArtifact ?? string.Empty };

    if (nextSession is not null && !string.IsNullOrWhiteSpace(parsed.Artifact))
      nextSession = nextSession with { ArtifactHash = HashArtifact(parsed.Artifact) };

    return parsed with { IssueLoaded = issueLoaded, IssueError = issueError, CliSession = nextSession };
  }

  /// <summary>
  /// Prompt de CONTINUACAO: a CLI ja carrega a entrevista inteira na sessao, entao aqui vai
  /// so a fala nova da PO, os trechos de RAG deste turno e o lembrete do formato de saida.
  /// E o que derruba o prompt de dezenas de milhares de caracteres para alguns milhares a
  /// partir do segundo turno (RIC-173).
  ///
  /// O artefato so volta quando <paramref name="artifactToResend"/> vem preenchido — ou seja,
  /// quando a PO editou o SDD na tela e a sessao ficou desatualizada.
  ///
  /// Null quando nao ha fala nova da PO: nesse caso nao ha turno incremental a fazer e o
  /// chamador segue com o prompt de abertura.
  /// </summary>
  private string? BuildContinuation(
    string style,
    IReadOnlyList<SpecTurnMessage> expanded,
    string outputFormat,
    IReadOnlyList<KeywordKnowledgeHit> hits,
    string? artifactToResend)
  {
    var lastPo = expanded.LastOrDefault(m => m.Role == "po");
    if (lastPo is null || string.IsNullOrWhiteSpace(lastPo.Content))
      return null;

    var template = LoadTemplate("continuation", style) ?? DefaultContinuationTemplate;

    return template
      .Replace("{{TURNO}}", lastPo.Content.Trim())
      .Replace("{{CONTEXT}}", FormatContext(hits))
      .Replace("{{ARTEFATO_EXTERNO}}", string.IsNullOrWhiteSpace(artifactToResend)
        ? "(inalterado desde o seu ultimo turno — siga com a versao que voce ja tem)"
        : artifactToResend.Trim())
      .Replace("{{OUTPUT_FORMAT}}", outputFormat)
      .Replace("{{TODAY}}", DateTime.Now.ToString("dd/MM/yyyy"))
      .Replace('"', '\'');
  }

  /// <summary>Usado quando o template editavel de continuacao nao existe em disco — o
  /// turno incremental nao pode depender de um arquivo estar presente.</summary>
  private const string DefaultContinuationTemplate = """
    Continuacao da mesma entrevista de refinamento. Voce ja tem todo o historico e o
    artefato desta sessao: NAO recomece nem repita o que ja foi acordado, apenas evolua.

    NOVA MENSAGEM DA PO:
    {{TURNO}}

    ARTEFATO (enviado de novo apenas se foi editado fora desta conversa):
    {{ARTEFATO_EXTERNO}}

    TRECHOS DA BASE DE CONHECIMENTO RELEVANTES PARA ESTA MENSAGEM:
    {{CONTEXT}}

    Responda EXATAMENTE no mesmo formato de saida de sempre:
    {{OUTPUT_FORMAT}}
    """;

  /// <summary>Impressao digital do artefato, para detectar edicao manual na tela entre um
  /// turno e outro. Null quando nao ha artefato.</summary>
  internal static string? HashArtifact(string? artifact)
    => string.IsNullOrWhiteSpace(artifact)
      ? null
      : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(artifact.Trim()))).ToLowerInvariant();

  /// <summary>Conteudo do Jira formatado como fala da PO na CONVERSA.</summary>
  internal static string FormatIssue(JiraIssueContext issue, string extraText)
  {
    var sb = new StringBuilder();
    sb.AppendLine($"[ISSUE {issue.Key} importada do Jira]");
    sb.AppendLine($"Titulo: {issue.Summary}");
    if (issue.IssueType is not null || issue.Status is not null)
      sb.AppendLine($"Tipo: {issue.IssueType ?? "?"} | Status: {issue.Status ?? "?"}");
    sb.AppendLine("Descricao:");
    sb.AppendLine(Truncate(issue.Description, 4000) is { Length: > 0 } d ? d : "(sem descricao)");
    if (issue.Comments.Count > 0)
    {
      sb.AppendLine($"Comentarios ({issue.Comments.Count}, mais recentes):");
      foreach (var c in issue.Comments.TakeLast(10))
        sb.AppendLine($"- {c.Author}: {Truncate(c.Body, 700)}");
    }
    if (extraText.Length > 0)
    {
      sb.AppendLine();
      sb.AppendLine($"Observacao adicional da PO: {extraText}");
    }
    return sb.ToString().TrimEnd();
  }

  private static string Truncate(string? s, int max)
    => string.IsNullOrEmpty(s) ? string.Empty : (s.Length <= max ? s : s[..max] + "…");

  /// <summary>Extrai [MENSAGEM]/[ARTEFATO]/[CERTEZA]/[PRONTO]. Tolerante: sem
  /// delimitadores, todo o texto vira mensagem (artefato inalterado no front). Saida ainda
  /// escapada como JSON e decodificada antes (<see cref="EscapedSpecText"/>); a conversa e o
  /// artefato recebidos da tela passam pelo mesmo saneamento em <see cref="NextTurnAsync"/>,
  /// porque turnos gravados antes da correcao voltam escapados.</summary>
  internal static SpecTurnResult Parse(string output, IReadOnlyList<KeywordKnowledgeHit> hits)
  {
    output = EscapedSpecText.Unescape(output);
    var message = Section(output, "MENSAGEM");
    var artifact = Section(output, "ARTEFATO");
    var certaintyRaw = Section(output, "CERTEZA");
    var readyRaw = Section(output, "PRONTO");

    var certainty = int.TryParse(certaintyRaw, out var c) ? Math.Clamp(c, 0, 100) : 0;
    var ready = string.Equals(readyRaw, "true", StringComparison.OrdinalIgnoreCase);

    return new SpecTurnResult(
      message ?? FallbackMessage(output),
      artifact ?? string.Empty,
      certainty,
      ready,
      hits);
  }

  /// <summary>Secoes que o modelo emite; usadas como fronteira quando a tag de
  /// fechamento nao vem.</summary>
  private static readonly string[] KnownTags = ["MENSAGEM", "ARTEFATO", "CERTEZA", "PRONTO"];

  /// <summary>
  /// Le uma secao TOLERANDO a falta da tag de fechamento: o modelo frequentemente emite
  /// <c>[MENSAGEM]</c> e emenda direto em <c>[ARTEFATO]</c>. Exigir o fechamento fazia a
  /// secao vir nula e a saida INTEIRA — com os quatro documentos SDD — cair na mensagem,
  /// que o front anexava a conversa e reenviava para sempre (RIC-121).
  ///
  /// Sem fechamento, a secao termina na proxima tag conhecida (ou no fim do texto).
  /// </summary>
  private static string? Section(string s, string tag)
  {
    var closed = Regex.Match(s, $@"\[{tag}\](.*?)\[/{tag}\]", RegexOptions.Singleline);
    if (closed.Success) return closed.Groups[1].Value.Trim();

    var open = Regex.Match(s, $@"\[{tag}\]", RegexOptions.Singleline);
    if (!open.Success) return null;

    var start = open.Index + open.Length;
    var end = s.Length;

    foreach (var other in KnownTags)
    {
      foreach (var candidate in new[] { $"[{other}]", $"[/{other}]" })
      {
        if (other == tag && candidate == $"[{other}]") continue;

        var at = s.IndexOf(candidate, start, StringComparison.Ordinal);
        if (at >= 0 && at < end) end = at;
      }
    }

    return s[start..end].Trim();
  }

  /// <summary>
  /// Ultima linha de defesa quando nao ha <c>[MENSAGEM]</c>: o texto vira mensagem, mas o
  /// bloco de artefato e removido antes. Deixar o SDD entrar na mensagem e o que envenena
  /// a conversa — ela cresce a cada turno ate estourar o limite da linha de comando.
  /// </summary>
  private static string FallbackMessage(string output)
  {
    var withoutArtifact = Regex.Replace(
      output, @"\[ARTEFATO\].*?(\[/ARTEFATO\]|$)", string.Empty, RegexOptions.Singleline);

    var cleaned = Regex.Replace(
      withoutArtifact, @"\[/?(CERTEZA|PRONTO)\]|\d+(?=\s*\[/CERTEZA\])", string.Empty).Trim();

    return cleaned.Length > 0 ? cleaned : output.Trim();
  }

  /// <summary>
  /// O artefato entra como ESTADO, uma unica vez. Enviar a versao corrente e o que permite
  /// o modelo evoluir o SDD em vez de reescrever do zero — e mantem o prompt estavel,
  /// porque versoes antigas nao se acumulam no historico.
  /// </summary>
  private static string FormatCurrentArtifact(string? artifact)
    => string.IsNullOrWhiteSpace(artifact)
      ? "(ainda nao ha artefato — este e o primeiro turno que vai produzi-lo)"
      : artifact.Trim();

  private static string FormatConversation(IReadOnlyList<SpecTurnMessage> conversation)
  {
    if (conversation.Count == 0) return "(inicio da entrevista — a PO ainda nao falou)";
    var sb = new StringBuilder();
    foreach (var m in conversation)
      sb.AppendLine($"{(m.Role == "po" ? "PO" : "ASSISTENTE")}: {m.Content}").AppendLine();
    return sb.ToString().TrimEnd();
  }

  private static string FormatContext(IReadOnlyList<KeywordKnowledgeHit> hits)
  {
    if (hits.Count == 0) return "(sem trechos relevantes na base para este tema)";
    var sb = new StringBuilder();
    for (var i = 0; i < hits.Count; i++)
    {
      sb.AppendLine($"[{i + 1}] ({hits[i].Lane}) {hits[i].Title}");
      sb.AppendLine(hits[i].Snippet);
      sb.AppendLine();
    }
    return sb.ToString().TrimEnd();
  }

  private string? LoadTemplate(string kind, string style)
  {
    try
    {
      var path = Path.Combine(RepoRoot(), ".ai", "_shared", "templates", "spec-assistant", kind, $"{style}.md");
      if (!File.Exists(path)) return null;
      return HtmlComment.Replace(File.ReadAllText(path), string.Empty).Trim();
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "CliSpecRefiner: falha ao ler template {Kind}/{Style}.", kind, style);
      return null;
    }
  }

  private string RepoRoot()
  {
    var configured = _config["Cli:WorkingDirectory"];
    if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
      return configured;

    foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
    {
      var dir = new DirectoryInfo(start);
      while (dir is not null)
      {
        if (Directory.Exists(Path.Combine(dir.FullName, ".ai", "_shared", "templates"))) return dir.FullName;
        dir = dir.Parent;
      }
    }
    return Environment.CurrentDirectory;
  }

  private static string ResolveCwd()
  {
    try
    {
      var dir = Path.Combine(Path.GetTempPath(), "peoplebudget-spec-assistant");
      Directory.CreateDirectory(dir);
      return dir;
    }
    catch { return Path.GetTempPath(); }
  }

  private static string Clean(string raw)
  {
    var s = raw ?? string.Empty;
    s = AnsiOsc.Replace(s, string.Empty);
    s = AnsiCsi.Replace(s, string.Empty);
    s = CtrlChars.Replace(s, string.Empty);
    foreach (var marker in new[]
    {
      "\nSessionEnd hook", "\nSessionStart hook", "\nStop hook", "\nSubagentStop hook",
      "\nPreToolUse", "\nPostToolUse", "\nUserPromptSubmit hook", "\nNotification hook", "\nPreCompact hook",
    })
    {
      var i = s.IndexOf(marker, StringComparison.Ordinal);
      if (i >= 0) s = s[..i];
    }
    return s.Trim();
  }
}
