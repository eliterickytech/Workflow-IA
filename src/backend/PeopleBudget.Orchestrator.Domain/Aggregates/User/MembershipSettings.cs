using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.User;

/// <summary>
/// Configuracao PESSOAL do usuario dentro de um projeto (vinculo): credenciais
/// do tracker (rastreador de issues) + credenciais do repositorio git.
///
/// Embutida em <see cref="UserProjectMembership"/> (users.projects[].settings).
/// Os caminhos de subprojetos NAO ficam mais aqui — viraram
/// <c>projects[].subProjectPaths[]</c> (nivel do vinculo). Os PATs sao guardados
/// JA CRIPTOGRAFADOS (a cifra acontece na camada de aplicacao, antes de montar os
/// value objects); o dominio nunca ve o token em claro.
/// </summary>
public class MembershipSettings
{
  public TrackerCredentials? Tracker { get; private set; }
  public RepositoryCredentials? Repository { get; private set; }

  private MembershipSettings() { }

  public static MembershipSettings Create(
    TrackerCredentials? tracker,
    RepositoryCredentials? repository)
    => new()
    {
      Tracker = tracker,
      Repository = repository
    };

  /// <summary>Configuracao "completa" para fins de onboarding: exige tracker E
  /// repositorio configurados (ambos obrigatorios pelo SDD). Caminhos de
  /// subprojetos sao opcionais e vivem fora daqui.</summary>
  public bool IsComplete => Tracker is not null && Repository is not null;
}

/// <summary>Credenciais do tracker (rastreador de issues). PAT sempre
/// criptografado em repouso; nunca retornado em claro.</summary>
public class TrackerCredentials
{
  public ETrackerProvider Provider { get; private set; }
  public string User { get; private set; } = default!;
  public string? Host { get; private set; }
  public string? Organization { get; private set; }
  public string? Project { get; private set; }

  /// <summary>PAT ja criptografado (DataProtection). Write-only na superficie de
  /// API: nunca sai no GET.</summary>
  public string PatEncrypted { get; private set; } = default!;

  /// <summary>Ultimos 4 digitos do PAT, para exibicao mascarada.</summary>
  public string? PatLast4 { get; private set; }

  private TrackerCredentials() { }

  public static TrackerCredentials Create(
    ETrackerProvider provider,
    string user,
    string? host,
    string? organization,
    string? project,
    string patEncrypted,
    string? patLast4)
    => new()
    {
      Provider = provider,
      User = user.Trim(),
      Host = Trimmed(host),
      Organization = Trimmed(organization),
      Project = Trimmed(project),
      PatEncrypted = patEncrypted,
      PatLast4 = patLast4
    };

  private static string? Trimmed(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}

/// <summary>Credenciais do repositorio git (SCM). PAT sempre criptografado em
/// repouso; nunca retornado em claro.</summary>
public class RepositoryCredentials
{
  public ERepositoryProvider Provider { get; private set; }
  public string User { get; private set; } = default!;
  public string? Host { get; private set; }
  public string? Organization { get; private set; }

  public string PatEncrypted { get; private set; } = default!;
  public string? PatLast4 { get; private set; }

  private RepositoryCredentials() { }

  public static RepositoryCredentials Create(
    ERepositoryProvider provider,
    string user,
    string? host,
    string? organization,
    string patEncrypted,
    string? patLast4)
    => new()
    {
      Provider = provider,
      User = user.Trim(),
      Host = Trimmed(host),
      Organization = Trimmed(organization),
      PatEncrypted = patEncrypted,
      PatLast4 = patLast4
    };

  private static string? Trimmed(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
