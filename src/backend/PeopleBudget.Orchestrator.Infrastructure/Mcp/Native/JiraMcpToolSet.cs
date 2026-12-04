using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Tools de Jira do orquestrador (RIC-190), agora como um conjunto entre outros
/// (RIC-228). Reusa a mesma <see cref="JiraTools"/> anunciada pelo executavel
/// <c>orchestrator</c> — muda so a origem da credencial: aqui vale o PAT do usuario
/// autenticado, enquanto no stdio vale a env que o pool injeta. Os schemas sao
/// declarados aqui porque, sem handshake, nao ha de onde descobri-los; eles
/// espelham os parametros dos metodos de <see cref="JiraTools"/>.
/// </summary>
public sealed class JiraMcpToolSet : INativeMcpToolSet
{
  internal const string GetIssue = "jira_get_issue";
  internal const string SearchIssues = "jira_search_issues";
  internal const string CreateComment = "jira_create_comment";
  internal const string GetMyself = "jira_get_myself";
  internal const string GetWorklogs = "jira_get_worklogs";
  internal const string AddWorklog = "jira_create_worklog";
  internal const string GetTransitions = "jira_get_transitions";
  internal const string TransitionIssue = "jira_update_status";
  internal const string CreateIssue = "jira_create_issue";
  internal const string UpdateIssue = "jira_update_issue";
  internal const string UpdateComment = "jira_update_comment";
  internal const string WeeklyReport = "jira_weekly_report";
  internal const string DownloadAttachments = "jira_download_attachments";

  /// <summary>As tools de Jira so servem a projeto cujo tracker e o Jira.</summary>
  private static readonly IReadOnlyList<string> JiraOnly = ["tracker:jira"];


  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new NativeMcpTool(
      GetIssue,
      "Busca uma issue do Jira pela chave (ex.: DRHCALCORC-3901). Retorna JSON com key, summary, description, sprint, status, storyPoints, url (link da issue), issueType, assignee, priority, labels, comments e attachments (id, fileName, mimeType, size).",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"}},"required":["issueKey"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      SearchIssues,
      "Busca issues do Jira por JQL. Retorna JSON com uma lista de itens { key, summary, status, issueType, assignee, updated, url }.",
      """
      {"type":"object","properties":{"jql":{"type":"string","description":"Consulta JQL"},"maxResults":{"type":"integer","description":"Quantidade maxima de resultados (1-100; padrao 20)"}},"required":["jql"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      CreateComment,
      "Adiciona um comentario a uma issue do Jira. Retorna JSON com { id, created } do comentario criado.",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"},"body":{"type":"string","description":"Texto do comentario em Jira Wiki Markup"}},"required":["issueKey","body"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      DownloadAttachments,
      "Baixa os anexos da issue (imagens, PDFs, planilhas, logs) para a pasta da atividade, data/<projeto>/out/<ISSUE>/anexos/, e devolve o caminho de cada arquivo para leitura e analise. Sem attachmentIds baixa todos; imagesOnly baixa so imagens. Limite de 25 MB por anexo e 100 MB por chamada.",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"},"attachmentIds":{"type":"string","description":"Ids dos anexos separados por virgula (veja attachments em jira_get_issue); vazio = todos"},"imagesOnly":{"type":"boolean","description":"Baixa so imagens (padrao false)"}},"required":["issueKey"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      GetMyself,
      "Usuario do Jira dono da credencial cadastrada. Retorna JSON com { name, displayName, email }.",
      """
      {"type":"object","properties":{}}
      """,
      JiraOnly),
    new NativeMcpTool(
      GetWorklogs,
      "Lista os apontamentos de horas de uma issue. Retorna JSON com itens { id, author, authorDisplayName, started, timeSpentSeconds, comment }.",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"}},"required":["issueKey"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      AddWorklog,
      "Lanca horas em uma issue. Retorna JSON com o apontamento criado.",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"},"timeSpentSeconds":{"type":"integer","description":"Tempo gasto em segundos (3h = 10800)"},"started":{"type":"string","description":"Inicio do trabalho em ISO 8601 com fuso (ex.: 2026-05-21T08:00:00-03:00); vazio = agora"},"comment":{"type":"string","description":"Descricao do que foi feito"}},"required":["issueKey","timeSpentSeconds"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      GetTransitions,
      "Lista as transicoes de status disponiveis para a issue. Retorna JSON com itens { id, name, to }.",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"}},"required":["issueKey"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      TransitionIssue,
      "Muda o status da issue executando a transicao informada (id vindo de jira_get_transitions).",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"},"transitionId":{"type":"string","description":"Id da transicao"}},"required":["issueKey","transitionId"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      CreateIssue,
      "Cria uma issue no Jira. Retorna JSON com { key, url }.",
      """
      {"type":"object","properties":{"projectKey":{"type":"string","description":"Chave do projeto no Jira (ex.: DRHOPERACAO)"},"issueType":{"type":"string","description":"Nome do tipo da issue (ex.: Story, Task, Bug)"},"summary":{"type":"string","description":"Resumo (titulo) da issue"},"description":{"type":"string","description":"Descricao em Jira Wiki Markup"}},"required":["projectKey","issueType","summary"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      UpdateIssue,
      "Atualiza o resumo e/ou a descricao de uma issue existente (Jira Wiki Markup). A descricao informada SUBSTITUI a atual: leia com jira_get_issue antes e preserve o que deve ficar. Retorna JSON com { issueKey, updated }.",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"},"summary":{"type":"string","description":"Novo resumo (titulo); vazio = nao altera"},"description":{"type":"string","description":"Nova descricao completa em Jira Wiki Markup; vazio = nao altera"}},"required":["issueKey"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      UpdateComment,
      "Substitui o texto de um comentario existente da issue (id em comments de jira_get_issue). Retorna JSON com { issueKey, commentId, done }.",
      """
      {"type":"object","properties":{"issueKey":{"type":"string","description":"Chave da issue no formato PROJETO-123"},"commentId":{"type":"string","description":"Id do comentario"},"body":{"type":"string","description":"Novo texto do comentario em Jira Wiki Markup"}},"required":["issueKey","commentId","body"]}
      """,
      JiraOnly),
    new NativeMcpTool(
      WeeklyReport,
      "Relatorio semanal do usuario: atividades com horas apontadas no periodo, tarefas em andamento e impedimentos, renderizados no template informado. Retorna JSON com { markdown, fileName, user, displayName, periodStart, periodEnd, activities, totalTime, inProgress, impediments }.",
      """
      {"type":"object","properties":{"start":{"type":"string","description":"Inicio do periodo (yyyy-MM-dd); vazio = segunda da semana corrente"},"end":{"type":"string","description":"Fim do periodo (yyyy-MM-dd); vazio = sexta da semana corrente"},"leader":{"type":"string","description":"Nome da lider no cabecalho"},"template":{"type":"string","description":"Conteudo do template.md da skill; vazio = modelo embutido"}}}
      """,
      JiraOnly),
  ];

  private readonly JiraTools _jira;

  public JiraMcpToolSet(JiraTools jira) => _jira = jira;

  public IReadOnlyList<NativeMcpTool> Tools => Catalog;

  public bool Handles(string toolName)
    => Catalog.Any(tool => string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase));

  public Task<string> InvokeAsync(
    string toolName,
    IReadOnlyDictionary<string, object> arguments,
    CancellationToken ct = default)
  {
    string Required(string name) => NativeMcpArguments.Required(arguments, name);
    string? Optional(string name) => NativeMcpArguments.Optional(arguments, name);

    return toolName switch
    {
      GetIssue => _jira.GetIssueAsync(Required("issueKey"), ct),
      SearchIssues => _jira.SearchIssuesAsync(
        Required("jql"), NativeMcpArguments.OptionalInt(arguments, "maxResults", 20), ct),
      CreateComment => _jira.CreateCommentAsync(Required("issueKey"), Required("body"), ct),
      GetMyself => _jira.GetMyselfAsync(ct),
      DownloadAttachments => _jira.DownloadAttachmentsAsync(
        Required("issueKey"),
        Optional("attachmentIds"),
        NativeMcpArguments.OptionalBool(arguments, "imagesOnly", false),
        ct),
      GetWorklogs => _jira.GetWorklogsAsync(Required("issueKey"), ct),
      AddWorklog => _jira.AddWorklogAsync(
        Required("issueKey"),
        NativeMcpArguments.OptionalInt(arguments, "timeSpentSeconds", 0),
        Optional("started"),
        Optional("comment"),
        ct),
      GetTransitions => _jira.GetTransitionsAsync(Required("issueKey"), ct),
      TransitionIssue => _jira.TransitionIssueAsync(Required("issueKey"), Required("transitionId"), ct),
      CreateIssue => _jira.CreateIssueAsync(
        Required("projectKey"), Required("issueType"), Required("summary"), Optional("description"), ct),
      UpdateIssue => _jira.UpdateIssueAsync(Required("issueKey"), Optional("summary"), Optional("description"), ct),
      UpdateComment => _jira.UpdateCommentAsync(Required("issueKey"), Required("commentId"), Required("body"), ct),
      WeeklyReport => _jira.WeeklyReportAsync(
        Optional("start"), Optional("end"), Optional("leader"), Optional("template"), ct),
      _ => throw new ArgumentException($"Tool '{toolName}' nao pertence ao conjunto de Jira."),
    };
  }
}
