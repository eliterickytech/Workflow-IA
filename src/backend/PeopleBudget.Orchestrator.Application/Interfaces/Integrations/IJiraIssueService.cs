using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Models.Integrations;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>Integracao com o Jira Server/DC (REST v2). GetIssueAsync alimenta o
/// autopreenchimento de Nova Atividade no Portal; as demais operacoes sao expostas pelo MCP
/// proprio de Jira (RIC-190) e substituem o acesso REST que as skills faziam com
/// <c>JIRA_HOST</c>/<c>JIRA_API_TOKEN</c> do ambiente. A credencial e sempre a do usuario no
/// banco.</summary>
public interface IJiraIssueService
{
  Task<JiraIssueDto> GetIssueAsync(string key, CancellationToken ct = default);

  /// <summary>Busca issues por JQL, retornando ate <paramref name="maxResults"/>
  /// itens (limitado a 100) com key/summary/status/tipo/responsavel/atualizacao/link.</summary>
  Task<IReadOnlyList<JiraIssueSearchItemDto>> SearchIssuesAsync(
    string jql,
    int maxResults = 20,
    CancellationToken ct = default);

  /// <summary>Adiciona um comentario a uma issue e retorna id/created do
  /// comentario criado.</summary>
  Task<JiraCommentDto> AddCommentAsync(
    string key,
    string body,
    CancellationToken ct = default);

  /// <summary>Baixa o conteudo de um anexo da issue. O endereco e montado com o host da credencial
  /// do usuario, nunca com a URL que veio no JSON, e o download para em <paramref name="maxBytes"/>.</summary>
  Task<JiraAttachmentContent> DownloadAttachmentAsync(
    JiraAttachmentDto attachment, long maxBytes, CancellationToken ct = default);

  /// <summary>Usuario dono da credencial cadastrada.</summary>
  Task<JiraUserDto> GetMyselfAsync(CancellationToken ct = default);

  /// <summary>Apontamentos de horas da issue.</summary>
  Task<IReadOnlyList<JiraWorklogDto>> GetWorklogsAsync(string key, CancellationToken ct = default);

  /// <summary>Lanca horas na issue. <paramref name="started"/> nulo = agora.</summary>
  Task<JiraWorklogDto> AddWorklogAsync(
    string key,
    int timeSpentSeconds,
    DateTimeOffset? started,
    string? comment,
    CancellationToken ct = default);

  /// <summary>Transicoes de status disponiveis para a issue.</summary>
  Task<IReadOnlyList<JiraTransitionDto>> GetTransitionsAsync(string key, CancellationToken ct = default);

  /// <summary>Executa a transicao <paramref name="transitionId"/> na issue.</summary>
  Task TransitionAsync(string key, string transitionId, CancellationToken ct = default);

  /// <summary>Atualiza resumo e/ou descricao (Jira Wiki Markup) da issue; campo nulo fica como
  /// esta. E a mesma escrita que o Portal faz ao publicar o refinamento.</summary>
  Task UpdateIssueAsync(string key, string? summary, string? description, CancellationToken ct = default);

  /// <summary>Substitui o texto de um comentario existente da issue.</summary>
  Task UpdateCommentAsync(string key, string commentId, string body, CancellationToken ct = default);

  /// <summary>Cria uma issue no projeto <paramref name="projectKey"/>.</summary>
  Task<JiraCreatedIssueDto> CreateIssueAsync(
    string projectKey,
    string issueType,
    string summary,
    string? description,
    CancellationToken ct = default);

  /// <summary>Relatorio semanal do usuario: atividades com horas apontadas no periodo, tarefas em
  /// andamento e impedimentos, renderizados em <paramref name="template"/> (nulo = modelo
  /// embutido). Periodo nulo = segunda a sexta da semana corrente, em BRT.</summary>
  Task<JiraWeeklyReportDto> BuildWeeklyReportAsync(
    DateOnly? start,
    DateOnly? end,
    string? leader,
    string? template,
    CancellationToken ct = default);
}
