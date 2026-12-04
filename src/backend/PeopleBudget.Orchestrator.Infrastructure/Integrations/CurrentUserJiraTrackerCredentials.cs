using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Shared.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Credencial de Jira do usuario AUTENTICADO, para os consumidores que so conhecem o contexto
/// da requisicao (RIC-196).
///
/// <para>Adaptador fino sobre o resolvedor unico: nao le o banco nem decifra segredo. Antes
/// tinha a propria busca — mais uma copia da mesma pergunta —, e cada copia podia divergir na
/// regra de qual vinculo vale.</para>
///
/// <para>Null quando nao ha usuario no contexto ou cadastro para ele. Nao existe fallback
/// compartilhado: acesso ao Jira e sempre com a identidade de quem pediu.</para>
/// </summary>
public sealed class CurrentUserJiraTrackerCredentials : ICallerJiraTrackerCredentials
{
  private readonly ICurrentUserService _currentUser;
  private readonly IIntegrationCredentialProvider _credentials;

  public CurrentUserJiraTrackerCredentials(
    ICurrentUserService currentUser,
    IIntegrationCredentialProvider credentials)
  {
    _currentUser = currentUser;
    _credentials = credentials;
  }

  public async Task<CallerJiraTrackerCredential?> GetForCurrentUserAsync(CancellationToken ct = default)
  {
    if (_currentUser.UserId is not Guid userId)
      return null;

    var credential = await _credentials.GetAsync(
      IntegrationEnvironment.Jira, userId, projectId: null, role: IntegrationRoles.Tracker, ct);

    return credential is null || string.IsNullOrWhiteSpace(credential.Url)
      ? null
      : new CallerJiraTrackerCredential(credential.Url, credential.Secret);
  }
}
