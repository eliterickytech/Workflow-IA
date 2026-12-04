using PeopleBudget.Orchestrator.Application.Models.Integrations;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>
/// Escrita no Jira com o tracker configurado do usuario (mesma credencial do
/// IJiraIssueReader). Publicacao do Spec Assistant: descricao SEMPRE via PUT
/// (nunca appenda); documentos do refinamento tecnico viram COMENTARIOS
/// (limite de 32.767 chars da descricao), atualizados in-place por id.
/// </summary>
public interface IJiraIssueWriter
{
  Task<JiraPublishResult> UpdateDescriptionAsync(
    string userId, string issueKey, string wikiDescription, CancellationToken ct = default);

  Task<JiraCommentResult> AddCommentAsync(
    string userId, string issueKey, string wikiBody, CancellationToken ct = default);

  /// <summary>Edita um comentario existente; Ok=false com CommentId=null se o
  /// comentario nao existe mais (chamador deve recriar via Add).</summary>
  Task<JiraCommentResult> UpdateCommentAsync(
    string userId, string issueKey, string commentId, string wikiBody, CancellationToken ct = default);
}
