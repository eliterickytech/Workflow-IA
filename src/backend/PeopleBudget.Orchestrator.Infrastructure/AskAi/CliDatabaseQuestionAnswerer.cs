using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.AskAi;

/// <summary>
/// Modo `Base de dados` do Pergunte para IA (RIC-229).
///
/// Fluxo: recupera o dicionario da base (busca lexica, sem chave de embedding),
/// monta o prompt de `prompt_templates`, pede a LLM a INTENCAO de consulta, e entao
/// o BACKEND executa e formata. O numero nunca passa pela LLM.
///
/// <para><b>A sessao e sempre restrita</b> (<c>restrictedScriptSession</c>), nas duas
/// rotas. O motivo de nao ligar so na rota de script e de ordem: o TIPO do pedido chega
/// na RESPOSTA do modelo, e a essa altura a sessao ja foi lancada. Restringir sempre
/// resolve isso e ainda melhora a rota de consulta, que passa a poder inspecionar o
/// banco antes de emitir a intencao. A allowlist libera leitura de arquivo e as tools
/// <c>product_db_*</c> — que e tudo de que as duas rotas precisam.</para>
/// </summary>
public sealed class CliDatabaseQuestionAnswerer : IDatabaseQuestionAnswerer
{
  private const string PromptTemplateName = "ask-ai/prompt/database";
  private const string DictionarySourceMarker = "peoplebudget";
  private const int ContextTopK = 8;

  private static readonly Regex Section = new(
    @"\[(?<tag>MENSAGEM|CERTEZA|RESPONDIDO|CONSULTA|TRADUCAO|TIPO|SCRIPT)\](?<body>.*?)\[/\k<tag>\]",
    RegexOptions.Singleline | RegexOptions.Compiled);

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly IRagTextSearch _search;
  private readonly IPromptTemplateRepository _templates;
  private readonly IPromptCompletion _completion;
  private readonly IProductDatabaseReadService _productRead;
  private readonly IScriptValidationService _validation;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;
  private readonly ILogger<CliDatabaseQuestionAnswerer> _logger;

  public CliDatabaseQuestionAnswerer(
    IRagTextSearch search,
    IPromptTemplateRepository templates,
    IPromptCompletion completion,
    IProductDatabaseReadService productRead,
    IScriptValidationService validation,
    ICurrentUserService currentUser,
    IUserRepository users,
    ILogger<CliDatabaseQuestionAnswerer> logger)
  {
    _search = search;
    _templates = templates;
    _completion = completion;
    _productRead = productRead;
    _validation = validation;
    _currentUser = currentUser;
    _users = users;
    _logger = logger;
  }

  public async Task<DatabaseAnswer> AnswerAsync(string question, CancellationToken ct = default)
  {
    var template = await _templates.GetByNameAsync(PromptTemplateName, ct);
    if (string.IsNullOrWhiteSpace(template?.Content))
    {
      _logger.LogError("Modo Base de dados: template '{Name}' ausente em prompt_templates.", PromptTemplateName);
      return new DatabaseAnswer(false, MsgTemplateMissing, [], 0);
    }

    var context = await BuildContextAsync(question, ct);
    var sourcePaths = await BuildSourcePathsAsync(ct);
    var prompt = template!.Content
      .Replace("{{QUESTION}}", question)
      .Replace("{{CONTEXT}}", context)
      .Replace("{{SOURCE_PATHS}}", sourcePaths)
      .Replace("{{OUTPUT_FORMAT}}", string.Empty);

    var userId = _currentUser.UserId?.ToString() ?? _currentUser.Email;

    var completion = await _completion.CompleteAsync(
      "knowledge-database", RepoRoot(), Sanitize(prompt), userId, ct,
      restrictedScriptSession: true);

    if (string.IsNullOrWhiteSpace(completion.Output))
      return new DatabaseAnswer(false, MsgNoOutput, [], 0);

    var cleaned = CliOutputSanitizer.Clean(completion.Output);
    var sections = Parse(cleaned);

    if (sections.Count == 0)
    {
      _logger.LogWarning(
        "Modo Base de dados: a saida da LLM nao trouxe nenhuma secao delimitada. "
        + "Saida crua (ate 2000 chars): {Output}",
        cleaned.Length > 2000 ? cleaned[..2000] : cleaned);
    }

    var message = sections.GetValueOrDefault("MENSAGEM", string.Empty).Trim();
    var certainty = ParseCertainty(sections.GetValueOrDefault("CERTEZA"));
    var intent = TryParseIntent(sections.GetValueOrDefault("CONSULTA"));
    var translations = TryParseTranslations(sections.GetValueOrDefault("TRADUCAO"));
    var kind = ParseKind(sections.GetValueOrDefault("TIPO"));

    if (kind is EDatabaseAnswerKind.Script or EDatabaseAnswerKind.Extraction)
      return await AnswerWithScriptAsync(
        kind, sections.GetValueOrDefault("SCRIPT"), intent, message, certainty, ct);

    if (intent is null)
      return new DatabaseAnswer(false, FallbackMessage(message), [], certainty);

    return await ExecuteAsync(intent, message, certainty, translations, ct);
  }

  /// <summary>
  /// Rota de script: o modelo entrega o texto, o backend confere antes de repassar.
  ///
  /// Sao duas conferencias, e nenhuma substitui a outra. A de FORMA garante que colar o
  /// script inteiro e rodar nao altera nada; a de CONTEUDO executa a query e diz quantos
  /// documentos ela alcanca. Um script bem formatado sobre o filtro errado passaria na
  /// primeira e reprovaria na segunda — e e o segundo caso que estraga dado.
  /// </summary>
  private async Task<DatabaseAnswer> AnswerWithScriptAsync(
    EDatabaseAnswerKind kind,
    string? rawScript,
    QueryIntent? intent,
    string message,
    int certainty,
    CancellationToken ct)
  {
    var script = (rawScript ?? string.Empty).Trim();

    if (script.Length == 0)
      return new DatabaseAnswer(false, FallbackMessage(message), [], certainty, kind);

    var shape = ScriptShapeGuard.Inspect(script);
    if (!shape.Approved)
    {
      _logger.LogWarning(
        "Modo Base de dados: script reprovado na forma — {Reason}", shape.RejectionReason);

      return new DatabaseAnswer(
        false,
        $"{MsgScriptRejected}\n\n{shape.RejectionReason}",
        [],
        certainty,
        kind);
    }

    if (intent is null)
      return new DatabaseAnswer(false, MsgScriptWithoutIntent, [], certainty, kind);

    var validation = await _validation.ValidateAsync(
      new QueryValidationRequest(
        intent.Collection, intent.Operation, intent.FilterJson, intent.ProjectionJson,
        intent.SortJson, intent.PipelineJson),
      ct);

    if (!validation.Passed)
      return new DatabaseAnswer(
        false,
        ComposeRejection(validation),
        [],
        certainty,
        kind,
        Validation: validation);

    var query = new ProductDatabaseQuery(
      _productRead.DefaultDatabase, intent.Operation, intent.Collection,
      intent.FilterJson, intent.ProjectionJson, intent.SortJson);

    return new DatabaseAnswer(
      true,
      ComposeScriptMessage(message, validation),
      [ToAnswerQuery(query, DescribeOutcome(validation))],
      certainty,
      kind,
      script,
      validation);
  }

  /// <summary>Tipo declarado pelo modelo. Valor ausente ou desconhecido vale
  /// <see cref="EDatabaseAnswerKind.Query"/>: prompt antigo e saida truncada continuam
  /// caindo no caminho conhecido em vez de num estado novo.</summary>
  private static EDatabaseAnswerKind ParseKind(string? raw)
    => (raw ?? string.Empty).Trim().ToUpperInvariant() switch
    {
      "SCRIPT" => EDatabaseAnswerKind.Script,
      "EXTRACAO" or "EXTRACTION" => EDatabaseAnswerKind.Extraction,
      _ => EDatabaseAnswerKind.Query
    };

  /// <summary>A recusa carrega a alternativa quando existe. Pedido de exclusao que
  /// recebe so o "nao" empurra o usuario a escrever o delete na mao.</summary>
  private static string ComposeRejection(QueryValidationResult validation)
    => string.IsNullOrWhiteSpace(validation.Alternative)
      ? validation.RejectionReason ?? MsgScriptRejected
      : $"{validation.RejectionReason}\n\n{validation.Alternative}";

  /// <summary>
  /// A mensagem diz o que a conferencia apurou. O numero de documentos alcancados e o
  /// dado que o usuario precisa ANTES de descomentar o passo de execucao — sem ele o
  /// script chega tao no escuro quanto o de uma LLM avulsa.
  /// </summary>
  private static string ComposeScriptMessage(string message, QueryValidationResult validation)
  {
    var header = string.IsNullOrWhiteSpace(message) ? string.Empty : $"{message}\n\n";

    if (validation.AffectedCount is not { } affected)
      return $"{header}_Script conferido: a operacao foi validada em {validation.ElapsedMs} ms._";

    var verb = QueryOperationGuard.IsWrite(validation.Operation)
      ? "seriam alterados por este script"
      : "seriam retornados por esta consulta";

    return $"{header}_Conferido: **{affected}** documento(s) {verb}. "
      + "Os passos de backup e execucao estao comentados de proposito._";
  }

  private static string DescribeOutcome(QueryValidationResult validation)
    => validation.AffectedCount is { } affected
      ? $"validacao: {affected} documento(s) alcancado(s)"
      : "validacao: operacao aceita";

  /// <summary>
  /// Caminhos LOCAIS dos repositorios do produto, do cadastro do usuario
  /// (<c>projects[].subProjectPaths</c>).
  ///
  /// Existe porque o modelo precisa disso para responder perguntas que so o
  /// CODIGO-FONTE resolve — o caso concreto: `Status` e gravado como numero e o nome
  /// vive num enum. Sem os caminhos, o agente conclui que "o codigo fica no Azure
  /// DevOps e o acesso local esta restrito" e devolve a pergunta ao usuario, quando
  /// o arquivo esta no disco dele.
  /// </summary>
  private async Task<string> BuildSourcePathsAsync(CancellationToken ct)
  {
    if (_currentUser.UserId is not { } userId)
      return "(nenhum caminho local cadastrado)";

    try
    {
      var user = await _users.GetByIdAsync(new Domain.ValueObjects.UserId(userId), ct);

      var paths = user?.Projects
        .SelectMany(membership => membership.SubProjectPaths)
        .Where(path => path.IsActive && !string.IsNullOrWhiteSpace(path.Path))
        .Select(path => path.Path)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList() ?? [];

      return paths.Count == 0
        ? "(nenhum caminho local cadastrado)"
        : string.Join("\n", paths.Select(path => $"- {path}"));
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Modo Base de dados: falha ao resolver os caminhos locais do usuario.");
      return "(nenhum caminho local cadastrado)";
    }
  }

  /// <summary>
  /// Troca aspa dupla por simples no prompt INTEIRO antes de mandar para a CLI.
  ///
  /// O prompt viaja como ARGUMENTO de linha de comando: a primeira aspa dupla trunca
  /// o resto e a LLM recebe um texto cortado no meio. Diagnosticado em 05/08/2026 —
  /// a propria CLI respondeu "o prompt veio truncado, corta em `empresa`", que era
  /// exatamente onde estava a primeira aspa.
  ///
  /// Nao basta cuidar do texto do template: o CONTEXTO vem do dicionario da base e
  /// esta cheio de filtros como <c>{"Active":true}</c>, e a pergunta do usuario pode
  /// trazer aspas tambem. Por isso a troca e no prompt montado, nao na fonte.
  ///
  /// A saida da LLM nao sofre disso — ela volta pelo PTY, nao por argumento — entao o
  /// prompt pede JSON com aspas duplas na resposta mesmo mostrando os exemplos com
  /// aspas simples.
  /// </summary>
  private static string Sanitize(string prompt) => prompt.Replace('"', '\'');

  /// <summary>Raiz do repo do orquestrador — CWD da CLI. Sem isso a CLI roda no
  /// diretorio do processo e nao alcanca `.ai/`, `data/` nem os repositorios irmaos.</summary>
  private static string RepoRoot()
  {
    var root = Shared.IO.RepositoryRootLocator.TryLocate();
    return string.IsNullOrWhiteSpace(root) ? Directory.GetCurrentDirectory() : root;
  }

  /// <summary>Executa a intencao. Falha de consulta NAO vira excecao para o usuario:
  /// vira mensagem com a consulta tentada, porque e ai que ele mais precisa ver a
  /// query — normalmente e colecao inexistente ou filtro malformado.</summary>
  private async Task<DatabaseAnswer> ExecuteAsync(
    QueryIntent intent,
    string message,
    int certainty,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> translations,
    CancellationToken ct)
  {
    try
    {
      if (string.Equals(intent.Operation, "find", StringComparison.OrdinalIgnoreCase))
      {
        var found = await _productRead.FindAsync(
          intent.Collection, null, intent.FilterJson, intent.ProjectionJson, intent.SortJson, intent.Limit, ct);

        return Answer(
          RenderRows(found, message, translations),
          found.Query,
          $"{found.Documents.Count} documento(s)",
          certainty,
          translations);
      }

      if (string.Equals(intent.Operation, "aggregate", StringComparison.OrdinalIgnoreCase))
      {
        var aggregated = await _productRead.AggregateAsync(
          intent.Collection, intent.PipelineJson ?? string.Empty, null, intent.Limit, ct);

        return Answer(
          RenderRows(
            new ProductDatabaseFindResult(
              aggregated.Collection, aggregated.Documents, aggregated.Query, aggregated.Rows),
            message,
            translations),
          aggregated.Query,
          $"{aggregated.Documents.Count} documento(s)",
          certainty,
          translations);
      }

      var counted = await _productRead.CountAsync(intent.Collection, null, intent.FilterJson, ct);

      var headline = string.IsNullOrWhiteSpace(message)
        ? $"**{counted.Count}**"
        : $"**{counted.Count}**\n\n{message}";

      return Answer(headline, counted.Query, counted.Count.ToString(CultureInfo.InvariantCulture), certainty);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Modo Base de dados: consulta falhou para a colecao '{Collection}'.", intent.Collection);

      var attempted = new ProductDatabaseQuery(
        _productRead.DefaultDatabase, intent.Operation, intent.Collection, intent.FilterJson);

      return new DatabaseAnswer(
        false,
        $"Nao consegui consultar: {ex.Message}",
        [ToAnswerQuery(attempted, "erro")],
        certainty);
    }
  }

  /// <summary>
  /// Monta a tabela markdown dos documentos encontrados.
  ///
  /// Quem pergunta "liste as ultimas 10 simulacoes com nome e status" quer VER as
  /// dez, nao a contagem delas. Antes a resposta era so "10 documento(s)", que e
  /// tecnicamente verdadeiro e inutil.
  ///
  /// O teto de linhas existe porque a resposta vai para um balao de chat: alem
  /// disso, o usuario deve estreitar o filtro em vez de rolar.
  /// </summary>
  private static string RenderRows(
    ProductDatabaseFindResult found,
    string message,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> translations)
  {
    var rows = found.Rows ?? [];
    if (rows.Count == 0)
      return string.IsNullOrWhiteSpace(message)
        ? $"Nenhum documento encontrado em `{found.Collection}`."
        : message;

    var columns = rows[0].Keys.ToList();
    var shown = rows.Take(MaximumRenderedRows).ToList();

    var table = new System.Text.StringBuilder();

    if (!string.IsNullOrWhiteSpace(message))
      table.AppendLine(message).AppendLine();

    table.Append("| ").Append(string.Join(" | ", columns)).AppendLine(" |");
    table.Append("| ").Append(string.Join(" | ", columns.Select(_ => "---"))).AppendLine(" |");

    foreach (var row in shown)
    {
      var cells = columns.Select(column =>
        Escape(Translate(translations, column, row.GetValueOrDefault(column, string.Empty))));
      table.Append("| ").Append(string.Join(" | ", cells)).AppendLine(" |");
    }

    if (rows.Count > shown.Count)
      table.AppendLine().Append($"_Mostrando {shown.Count} de {rows.Count} — estreite o filtro para ver o resto._");

    return table.ToString().TrimEnd();
  }

  /// <summary>Pipe no conteudo quebraria a tabela markdown; quebra de linha tambem.</summary>
  private static string Escape(string value)
    => value.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");

  /// <summary>Aplica a tabela numero-para-nome que o agente extraiu do codigo-fonte.
  /// Valor sem traducao passa intacto: melhor mostrar o numero cru do que inventar
  /// um rotulo que nao existe no enum.</summary>
  private static string Translate(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> translations,
    string column,
    string value)
    => translations.TryGetValue(column, out var byValue) && byValue.TryGetValue(value, out var label)
      ? label
      : value;

  /// <summary>
  /// Le o bloco TRADUCAO: <c>{"Status":{"0":"InDraft","1":"Ready"}}</c>.
  ///
  /// E o caminho para responder "me devolva o NOME do status" sem que o numero saia
  /// do banco pela mao do modelo: ele fornece o dicionario que leu do enum, e o
  /// backend aplica sobre o valor que veio do Mongo.
  /// </summary>
  private IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> TryParseTranslations(string? raw)
  {
    var empty = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    var body = (raw ?? string.Empty).Trim();

    if (string.IsNullOrWhiteSpace(body) || body.StartsWith("{{", StringComparison.Ordinal))
      return empty;

    var start = body.IndexOf('{');
    var end = body.LastIndexOf('}');
    if (start < 0 || end <= start)
      return empty;

    try
    {
      var parsed = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(
        body[start..(end + 1)], JsonOptions);

      if (parsed is null)
        return empty;

      foreach (var (column, map) in parsed)
        empty[column] = new Dictionary<string, string>(map, StringComparer.OrdinalIgnoreCase);

      return empty;
    }
    catch (JsonException ex)
    {
      _logger.LogWarning(ex, "Modo Base de dados: bloco TRADUCAO nao e JSON valido: {Body}", body);
      return empty;
    }
  }

  private const int MaximumRenderedRows = 25;

  private static DatabaseAnswer Answer(
    string message,
    ProductDatabaseQuery query,
    string outcome,
    int certainty,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? translations = null)
    => new(true, message, [ToAnswerQuery(query, outcome, translations)], certainty);

  private static DatabaseAnswerQuery ToAnswerQuery(
    ProductDatabaseQuery query,
    string outcome,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? translations = null)
    => new(
      query.Database,
      query.Collection ?? string.Empty,
      query.Operation,
      query.FilterJson,
      query.ToMongoShell(),
      outcome,
      query.ProjectionJson,
      query.SortJson,
      query.Limit,
      translations is { Count: > 0 } ? translations : null);

  /// <summary>Contexto do prompt: os trechos do dicionario da base do produto. A busca
  /// e LEXICA de proposito — embedding exige chave de API e os usuarios tem CLI
  /// autenticada, nao chave.</summary>
  private async Task<string> BuildContextAsync(string question, CancellationToken ct)
  {
    var hits = await _search.SearchAsync(question, null, ContextTopK, ct);

    var relevant = hits
      .Where(hit => hit.Source.Contains(DictionarySourceMarker, StringComparison.OrdinalIgnoreCase))
      .ToList();

    if (relevant.Count == 0)
    {
      _logger.LogWarning(
        "Modo Base de dados: nenhum trecho do dicionario recuperado para '{Question}'. "
        + "A fonte 'docs/peoplebudget/database' foi indexada?", question);
      return "(dicionario da base nao encontrado no conhecimento indexado)";
    }

    return string.Join("\n\n---\n\n", relevant.Select(hit => $"[{hit.Source}]\n{hit.Snippet}"));
  }

  /// <summary>Le as secoes delimitadas. A entrada JA vem limpa do cromo de terminal:
  /// sem isso, sequencias como <c>[?25l</c> e <c>]0;...node.exe</c> caem no meio da
  /// MENSAGEM e vazam direto para o texto que o usuario le.</summary>
  private static Dictionary<string, string> Parse(string output)
  {
    var sections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    foreach (Match match in Section.Matches(output))
      sections[match.Groups["tag"].Value] = match.Groups["body"].Value;

    return sections;
  }

  private static int ParseCertainty(string? raw)
    => int.TryParse((raw ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
      ? Math.Clamp(value, 0, 100)
      : 0;

  /// <summary>Le a intencao de consulta. Bloco ausente, vazio ou sem colecao significa
  /// que o agente esta PERGUNTANDO, nao respondendo — nao e erro.</summary>
  private QueryIntent? TryParseIntent(string? raw)
  {
    var body = (raw ?? string.Empty).Trim();
    if (string.IsNullOrWhiteSpace(body) || body.StartsWith("{{", StringComparison.Ordinal))
      return null;

    var start = body.IndexOf('{');
    var end = body.LastIndexOf('}');
    if (start < 0 || end <= start)
      return null;

    var json = body[start..(end + 1)];

    foreach (var candidate in JsonCandidates(json))
    {
      try
      {
        var intent = JsonSerializer.Deserialize<QueryIntent>(candidate, JsonOptions);
        if (!string.IsNullOrWhiteSpace(intent?.Collection))
          return intent;
      }
      catch (JsonException)
      {
        continue;
      }
    }

    _logger.LogWarning("Modo Base de dados: bloco CONSULTA nao e JSON valido: {Body}", body);
    return null;
  }

  /// <summary>
  /// O JSON como veio e, se falhar, a versao com aspas simples promovidas a duplas.
  ///
  /// O prompt exibe os exemplos com aspa simples (a aspa dupla trunca o argumento de
  /// linha de comando), entao parte dos modelos espelha esse formato na resposta.
  /// Aceitar as duas formas evita jogar fora uma consulta correta por causa de um
  /// detalhe de transporte.
  /// </summary>
  private static IEnumerable<string> JsonCandidates(string json)
  {
    yield return json;

    if (json.Contains('\'') && !json.Contains('"'))
      yield return json.Replace('\'', '"');
  }

  private static string FallbackMessage(string message)
    => string.IsNullOrWhiteSpace(message) ? MsgNoIntent : message;

  internal const string MsgTemplateMissing =
    "O prompt do modo Base de dados nao esta cadastrado. Rode as migrations do orquestrador e tente de novo.";

  internal const string MsgNoOutput =
    "A LLM nao retornou nenhuma resposta. Verifique a autenticacao do seu provider padrao e tente novamente.";

  internal const string MsgNoIntent =
    "Nao consegui identificar qual consulta responde a sua pergunta. Reformule dizendo qual informacao voce quer.";

  internal const string MsgScriptRejected =
    "O script gerado nao passou na conferencia e por isso nao foi entregue.";

  internal const string MsgScriptWithoutIntent =
    "O script foi gerado mas veio sem a consulta de conferencia, entao nao foi possivel "
    + "validar o que ele alcanca. Peca de novo, deixando claro qual colecao e qual filtro.";

  private sealed record QueryIntent(
    string Collection,
    string Operation = "count",
    string? FilterJson = null,
    string? ProjectionJson = null,
    string? SortJson = null,
    int? Limit = null,
    string? PipelineJson = null);
}
