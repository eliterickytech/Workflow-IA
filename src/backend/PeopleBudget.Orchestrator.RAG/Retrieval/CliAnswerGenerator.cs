using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

/// <summary>
/// Gera a resposta do Q&amp;A na LLM DEFAULT do usuario, roteada pelo canal
/// (<see cref="IPromptCompletion"/>): chave de API ou a CLI do proprio provider default
/// (nao mais "claude" fixo). Monta o prompt a partir dos TEMPLATES editaveis em
/// .ai/_shared/templates/ask-ai/{prompt,result}/{style}.md (style = direct|details|guide),
/// injetando {{QUESTION}}, {{CONTEXT}} e {{OUTPUT_FORMAT}}. Limpa a saida (ANSI/OSC
/// + chrome de hooks). Se o template do estilo nao existir, cai num prompt embutido.
/// </summary>
public class CliAnswerGenerator : IRagAnswerGenerator
{
  private readonly IPromptCompletion _completion;
  private readonly ICurrentUserService _currentUser;
  private readonly IRagSourceProvider _folders;
  private readonly IPromptTemplateRepository _templates;
  private readonly IConfiguration _config;
  private readonly ILogger<CliAnswerGenerator> _logger;

  private static readonly Regex AnsiCsi = new(@"\x1B\[[0-?]*[ -/]*[@-~]", RegexOptions.Compiled);
  private static readonly Regex AnsiOsc = new(@"\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)", RegexOptions.Compiled);
  private static readonly Regex CtrlChars = new(@"[\x00-\x08\x0B\x0C\x0E-\x1F]", RegexOptions.Compiled);
  private static readonly Regex HtmlComment = new(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled);

  private static readonly string[] HookMarkers =
  {
    "\nSessionEnd hook", "\nSessionStart hook", "\nStop hook", "\nSubagentStop hook",
    "\nPreToolUse", "\nPostToolUse", "\nUserPromptSubmit hook", "\nNotification hook", "\nPreCompact hook",
  };

  public CliAnswerGenerator(
    IPromptCompletion completion,
    ICurrentUserService currentUser,
    IRagSourceProvider folders,
    IPromptTemplateRepository templates,
    IConfiguration config,
    ILogger<CliAnswerGenerator> logger)
  {
    _completion = completion;
    _currentUser = currentUser;
    _folders = folders;
    _templates = templates;
    _config = config;
    _logger = logger;
  }

  /// <summary>Teto de tempo da geracao one-shot. Sem isso, uma CLI que trava esperando
  /// input (ex.: sessao nao autenticada) prende a requisicao ate o cancelamento do
  /// chamador. Ao estourar, devolvemos <see cref="MsgTimeout"/> em vez de pendurar.</summary>
  internal static readonly TimeSpan GenerationTimeout = TimeSpan.FromMinutes(3);

  /// <summary>Canal None: a LLM default nao tem como executar (sem chave de API e sem CLI
  /// autenticada). Mensagem acionavel — o usuario resolve em Configuracao pessoal.</summary>
  internal const string MsgNotReady =
    "Sua LLM padrao nao esta pronta para responder. Autentique a CLI do provider padrao "
    + "(ou cadastre uma chave de API) em Configuracao pessoal e tente novamente.";

  /// <summary>Canal utilizavel, mas a LLM devolveu vazio (erro/auth expirada do provider).</summary>
  internal const string MsgEmpty =
    "A LLM nao retornou nenhuma resposta. Verifique a autenticacao do seu provider padrao e tente novamente.";

  /// <summary>A geracao estourou <see cref="GenerationTimeout"/> sem resposta.</summary>
  internal const string MsgTimeout =
    "A LLM demorou demais e a geracao foi interrompida. Confirme que a CLI do seu provider padrao "
    + "esta autenticada e tente novamente.";

  public async Task<string> GenerateAsync(
    string question, IReadOnlyList<KeywordKnowledgeHit> context, string style, CancellationToken ct = default)
  {
    var folders = await ResolveFoldersAsync(ct);
    var cwd = RepoRoot();
    var prompt = ("CONTEXTO DA CONSULTA DO PORTAL\n" + PortalKnowledgeConsultation.Instructions + "\n\n"
      + await BuildPromptAsync(question, context, folders, style, ct)).Replace('"', '\'');
    var userId = _currentUser.UserId?.ToString() ?? _currentUser.Email;

    _logger.LogInformation(
      "CliAnswerGenerator: gerando via LLM default (style={Style}, cwd={Cwd}, trechos={N}, pastas={F}, promptLen={Len}).",
      style, cwd, context.Count, folders.Count, prompt.Length);

    PromptCompletionResult completion;
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(GenerationTimeout);
    try
    {
      completion = await _completion.CompleteAsync("knowledge-qa", cwd, prompt, userId, timeout.Token);
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      _logger.LogWarning("CliAnswerGenerator: geracao excedeu {Timeout} sem resposta da CLI.", GenerationTimeout);
      return MsgTimeout;
    }

    var output = Clean(completion.Output ?? string.Empty);
    if (!string.IsNullOrWhiteSpace(output))
      return output;

    _logger.LogWarning(
      "CliAnswerGenerator: canal={Channel} sem saida — resposta vazia/erro.", completion.Channel);
    return completion.Channel == ELlmChannel.None ? MsgNotReady : MsgEmpty;
  }

  /// <summary>Resolve as PASTAS DE CONHECIMENTO do projeto ativo (registry no Mongo). Falha
  /// aqui nao pode derrubar a geracao: sem pastas, o agente ainda tem o CONTEXTO e a raiz do
  /// repo como CWD.</summary>
  private async Task<IReadOnlyList<string>> ResolveFoldersAsync(CancellationToken ct)
  {
    try
    {
      return await _folders.GetActiveProjectFoldersAsync(ct) ?? Array.Empty<string>();
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "CliAnswerGenerator: falha ao resolver pastas de conhecimento do projeto ativo.");
      return Array.Empty<string>();
    }
  }

  private async Task<string> BuildPromptAsync(
    string question,
    IReadOnlyList<KeywordKnowledgeHit> context,
    IReadOnlyList<string> folders,
    string style,
    CancellationToken ct)
  {
    var contextStr = FormatContext(context);
    var foldersStr = FormatFolders(folders);
    var promptTemplate = await LoadTemplateAsync("prompt", style, ct);

    if (string.IsNullOrWhiteSpace(promptTemplate))
    {
      _logger.LogWarning(
        "CliAnswerGenerator: template prompt/{Style} NAO encontrado nem no banco nem em {Root} — usando prompt embutido (fallback).",
        style, RepoRoot());
      return BuildFallbackPrompt(question, contextStr, foldersStr);
    }

    var outputFormat = await LoadTemplateAsync("result", style, ct) ?? string.Empty;
    return promptTemplate
      .Replace("{{QUESTION}}", question)
      .Replace("{{CONTEXT}}", contextStr)
      .Replace("{{KNOWLEDGE_FOLDERS}}", foldersStr)
      .Replace("{{OUTPUT_FORMAT}}", outputFormat);
  }

  /// <summary>Lista as pastas de conhecimento (uma por linha) para o prompt agentico, como
  /// caminhos RELATIVOS a raiz do repo (que e o CWD da CLI). Relativo de proposito: a CLI do
  /// Copilot bloqueia grep/leitura em caminhos ABSOLUTOS (trata como fora do workspace e nega
  /// headless), mas aceita os relativos ao CWD. Retorna uma dica generica quando a registry nao
  /// devolveu nada para o projeto ativo.</summary>
  private static string FormatFolders(IReadOnlyList<string> folders)
    => folders.Count == 0
      ? "(nenhuma pasta especifica registrada — pesquise as pastas .ai/ e data/ do projeto no repo)"
      : string.Join("\n", folders.Select(folder => $"- {folder}"));

  /// <summary>Le .ai/_shared/templates/ask-ai/{kind}/{style}.html (saida HTML) ou, na
  /// ausencia, {style}.md, sem os comentarios HTML. Retorna null se nenhum existir.</summary>
  /// <summary>
  /// Carrega o template pelo nome canonico <c>ask-ai/{kind}/{style}</c>.
  ///
  /// A fonte de verdade e a colecao <c>prompt_templates</c>, editavel no Portal — a
  /// familia de sync `templates` e DbToFile, entao o arquivo em `.ai/` e projecao.
  /// Ler do arquivo faria a edicao feita na tela nao valer ate o proximo sync.
  ///
  /// O arquivo continua como fallback para o caso do registro nao existir no banco
  /// (base nova, seed nao rodado); e o proximo fallback e o prompt embutido.
  /// </summary>
  private async Task<string?> LoadTemplateAsync(string kind, string style, CancellationToken ct)
  {
    var name = $"ask-ai/{kind}/{style}";

    try
    {
      var template = await _templates.GetByNameAsync(name, ct);
      if (!string.IsNullOrWhiteSpace(template?.Content))
        return StripHeaderComment(template!.Content);

      _logger.LogWarning(
        "CliAnswerGenerator: template '{Name}' ausente em prompt_templates — caindo para o arquivo.", name);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "CliAnswerGenerator: falha ao ler '{Name}' de prompt_templates.", name);
    }

    return LoadTemplateFromFile(kind, style);
  }

  private string? LoadTemplateFromFile(string kind, string style)
  {
    try
    {
      var dir = Path.Combine(RepoRoot(), ".ai", "_shared", "templates", "ask-ai", kind);
      var path = new[] { $"{style}.html", $"{style}.md" }
        .Select(f => Path.Combine(dir, f))
        .FirstOrDefault(File.Exists);
      if (path is null) return null;
      var text = File.ReadAllText(path);
      return StripHeaderComment(text);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "CliAnswerGenerator: falha ao ler template {Kind}/{Style}.", kind, style);
      return null;
    }
  }

  /// <summary>Remove o comentario HTML de cabecalho do template — ele documenta os
  /// placeholders para quem edita, e nao deve ir para a LLM.</summary>
  private static string StripHeaderComment(string text) => HtmlComment.Replace(text, string.Empty).Trim();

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
        if (Directory.Exists(Path.Combine(dir.FullName, ".ai", "_shared", "templates")))
          return dir.FullName;
        dir = dir.Parent;
      }
    }
    return Environment.CurrentDirectory;
  }

  private static string FormatContext(IReadOnlyList<KeywordKnowledgeHit> context)
  {
    var sb = new StringBuilder();
    for (var i = 0; i < context.Count; i++)
    {
      var h = context[i];
      sb.AppendLine($"[{i + 1}] ({h.Lane}) {h.Title}");
      sb.AppendLine(h.Snippet);
      sb.AppendLine();
    }
    return sb.ToString().TrimEnd();
  }

  private static string BuildFallbackPrompt(string question, string contextStr, string foldersStr)
  {
    var sb = new StringBuilder();
    sb.AppendLine("Responda a PERGUNTA sobre o projeto 'Multi Agentes Orchestrator' em portugues do Brasil. Voce TEM acesso de LEITURA ao repositorio (o CWD e a raiz do repo). Comece pelo CONTEXTO; se ele nao bastar, LEIA (grep/leitura) os arquivos das PASTAS DE CONHECIMENTO para achar a resposta. Baseie-se APENAS no que existir no repositorio (CONTEXTO + arquivos lidos) e cite as fontes [n]. Se nem o CONTEXTO nem os arquivos tiverem a resposta, diga que nao encontrou na base — NAO invente.");
    sb.AppendLine();
    sb.AppendLine("PERGUNTA:");
    sb.AppendLine(question);
    sb.AppendLine();
    sb.AppendLine("PASTAS DE CONHECIMENTO (leia estes diretorios quando o CONTEXTO nao bastar):");
    sb.AppendLine(foldersStr);
    sb.AppendLine();
    sb.AppendLine("CONTEXTO (ponto de partida):");
    sb.AppendLine(contextStr);
    return sb.ToString();
  }

  /// <summary>Delegado ao <see cref="CliOutputSanitizer"/> (RIC-229): ele tambem
  /// remove as sequencias que chegam SEM o byte ESC, que as regexes locais nao
  /// pegavam e por isso vazavam para a resposta do usuario.</summary>
  private static string Clean(string raw)
  {
    var s = CliOutputSanitizer.Clean(raw);
    foreach (var m in HookMarkers)
    {
      var i = s.IndexOf(m, StringComparison.Ordinal);
      if (i >= 0) s = s.Substring(0, i);
    }
    return ExtractHtmlAnswer(s).Trim();
  }

  /// <summary>Quando a saida traz o HTML esperado do Q&amp;A, recorta exatamente do primeiro
  /// <c>&lt;section</c> ate o ultimo <c>&lt;/section&gt;</c>, descartando qualquer cromo do
  /// terminal antes (narracao de tool-use, banner) ou depois (rodape de creditos/tokens/resume
  /// que a CLI imprime no PTY). Se nao houver <c>&lt;section&gt;</c> (ex.: prompt de fallback
  /// sem HTML), devolve o texto intacto.</summary>
  private static string ExtractHtmlAnswer(string s)
  {
    var start = s.IndexOf("<section", StringComparison.OrdinalIgnoreCase);
    if (start < 0)
      return s;

    const string closeTag = "</section>";
    var close = s.LastIndexOf(closeTag, StringComparison.OrdinalIgnoreCase);
    return close > start ? s.Substring(start, close - start + closeTag.Length) : s;
  }
}
