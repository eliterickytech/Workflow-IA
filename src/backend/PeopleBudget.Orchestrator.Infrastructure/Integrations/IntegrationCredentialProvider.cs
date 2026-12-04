using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Shared.Integrations;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Adaptador unico de <see cref="IIntegrationCredentialProvider"/>: le o cadastro pessoal do
/// usuario no projeto (<c>users.projects[].settings</c>) e decifra o PAT em memoria.
///
/// <para>E o UNICO tipo do sistema que sabe onde a credencial mora. Mudar o lugar, o formato ou
/// a regra de escolha passa a ser mudanca aqui e em nenhum outro lugar — que era o objetivo:
/// antes a mesma pergunta tinha seis implementacoes e duas respostas possiveis.</para>
///
/// <para>Nao ha fonte compartilhada. Credencial de integracao identifica UMA pessoa perante o
/// servico externo: usar a de outra pessoa falsifica autoria no Jira e no repositorio, e some
/// com a trilha de quem realmente agiu. Sem cadastro do usuario, a resposta e null.</para>
/// </summary>
public sealed class IntegrationCredentialProvider : IIntegrationCredentialProvider
{
  private readonly IUserRepository _users;
  private readonly ISecretProtector _secretProtector;
  private readonly ILogger<IntegrationCredentialProvider> _logger;

  public IntegrationCredentialProvider(
    IUserRepository users,
    ISecretProtector secretProtector,
    ILogger<IntegrationCredentialProvider> logger)
  {
    _users = users;
    _secretProtector = secretProtector;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<IntegrationCredentialValues?> GetAsync(
    string kind,
    Guid userId,
    Guid? projectId = null,
    string? role = null,
    CancellationToken ct = default)
  {
    var all = await GetAllAsync(userId, projectId, ct);

    return all.FirstOrDefault(credential =>
      credential.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase)
      && (role is null || string.Equals(credential.Role, role, StringComparison.OrdinalIgnoreCase)));
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<IntegrationCredentialValues>> GetAllAsync(
    Guid userId,
    Guid? projectId = null,
    CancellationToken ct = default)
  {
    try
    {
      var user = await _users.GetByIdAsync(new UserId(userId), ct);
      var settings = ResolveSettings(user, projectId);

      if (settings is null)
        return [];

      var credentials = new List<IntegrationCredentialValues>();
      AddTracker(credentials, settings.Tracker);
      AddRepository(credentials, settings.Repository);

      return credentials;
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      _logger.LogWarning(
        exception,
        "Falha ao resolver credenciais de integracao do usuario {UserId}; nenhuma sera usada.",
        userId);
      return [];
    }
  }

  /// <summary>Cadastro do vinculo do projeto pedido; sem projeto, o vinculo representativo.</summary>
  private static MembershipSettings? ResolveSettings(User? user, Guid? projectId)
    => projectId is { } project
      ? user?.Projects.FirstOrDefault(membership => membership.ProjectId.Value == project)?.Settings
      : user?.MembershipForProjectOrFirst(null)?.Settings;

  private void AddTracker(ICollection<IntegrationCredentialValues> credentials, TrackerCredentials? tracker)
  {
    if (tracker is null)
      return;

    var kind = tracker.Provider switch
    {
      ETrackerProvider.Jira => IntegrationEnvironment.Jira,
      ETrackerProvider.Linear => IntegrationEnvironment.Linear,
      ETrackerProvider.AzureDevOps => IntegrationEnvironment.AzureDevOps,
      _ => null
    };

    Add(credentials, kind, IntegrationRoles.Tracker,
      tracker.Host, tracker.PatEncrypted, tracker.User, tracker.Organization);
  }

  private void AddRepository(ICollection<IntegrationCredentialValues> credentials, RepositoryCredentials? repository)
  {
    if (repository is null)
      return;

    var kind = repository.Provider switch
    {
      ERepositoryProvider.GitHub => IntegrationEnvironment.GitHub,
      ERepositoryProvider.AzureDevOps => IntegrationEnvironment.AzureDevOps,
      ERepositoryProvider.Bitbucket => IntegrationEnvironment.Bitbucket,
      ERepositoryProvider.GitLab => IntegrationEnvironment.GitLab,
      _ => null
    };

    Add(credentials, kind, IntegrationRoles.Repository,
      repository.Host, repository.PatEncrypted, repository.User, repository.Organization);
  }

  /// <summary>
  /// Acrescenta a credencial quando ela esta utilizavel. Segredo que nao decifra e tratado como
  /// ausente: seguir com um valor ilegivel troca um "nao cadastrado" claro por um 401 opaco no
  /// servico externo.
  /// </summary>
  private void Add(
    ICollection<IntegrationCredentialValues> credentials,
    string? kind,
    string role,
    string? host,
    string? patEncrypted,
    string? user,
    string? organization)
  {
    if (kind is null || string.IsNullOrWhiteSpace(patEncrypted))
      return;

    var secret = Unprotect(patEncrypted);
    if (secret is null)
      return;

    credentials.Add(new IntegrationCredentialValues(
      kind,
      (host ?? string.Empty).TrimEnd('/'),
      secret,
      string.IsNullOrWhiteSpace(user) ? null : user,
      string.IsNullOrWhiteSpace(organization) ? null : organization,
      role));
  }

  private string? Unprotect(string encrypted)
  {
    try
    {
      var value = _secretProtector.UnprotectOrRaw(encrypted);
      return string.IsNullOrWhiteSpace(value) ? null : value;
    }
    catch (Exception exception)
    {
      _logger.LogWarning(exception, "Falha ao decifrar credencial de integracao; sera ignorada.");
      return null;
    }
  }
}
