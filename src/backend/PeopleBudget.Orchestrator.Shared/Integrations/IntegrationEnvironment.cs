namespace PeopleBudget.Orchestrator.Shared.Integrations;

/// <summary>
/// Nomes das variaveis que carregam UMA credencial de integracao ate um processo filho.
/// </summary>
/// <param name="Url">Variavel do endereco do servico.</param>
/// <param name="Secret">Variavel do segredo (PAT / token).</param>
/// <param name="User">Variavel do usuario, quando a integracao exige um.</param>
/// <param name="Organization">Variavel da organizacao, quando a integracao exige uma.</param>
public sealed record IntegrationVariableNames(
  string Url,
  string Secret,
  string? User = null,
  string? Organization = null);

/// <summary>
/// Valores de uma credencial de integracao resolvida no banco.
/// </summary>
/// <param name="Kind">Chave canonica da integracao (ver <see cref="IntegrationEnvironment"/>).</param>
/// <param name="Url">Endereco do servico, sem barra final.</param>
/// <param name="Secret">PAT / token.</param>
/// <param name="User">Usuario dono da credencial, quando a integracao exige.</param>
/// <param name="Organization">Organizacao, quando a integracao exige.</param>
/// <param name="Role">Papel do cadastro que originou a credencial (ver
/// <see cref="IntegrationRoles"/>). A MESMA integracao pode estar cadastrada nos dois papeis —
/// Azure DevOps como tracker e como repositorio, com PATs diferentes —, e quem precisa
/// distinguir (o teste de conexao da tela) usa este campo.</param>
public sealed record IntegrationCredentialValues(
  string Kind,
  string Url,
  string Secret,
  string? User = null,
  string? Organization = null,
  string? Role = null);

/// <summary>Papel do cadastro de onde a credencial veio.</summary>
public static class IntegrationRoles
{
  /// <summary>Rastreador de issues (Jira, Linear, Azure Boards).</summary>
  public const string Tracker = "tracker";

  /// <summary>Repositorio de codigo (GitHub, Azure Repos, Bitbucket).</summary>
  public const string Repository = "repository";
}

/// <summary>
/// Chaves canonicas das integracoes e os nomes das variaveis de ambiente que, no passado,
/// levavam a credencial de cada uma ate os processos filhos.
///
/// <para>Credencial nao trafega mais por variavel de ambiente: a fonte e SEMPRE o banco, e quem
/// fala com o Jira, o Azure DevOps e os demais e o orquestrador, pelo gateway MCP e pelas tools
/// nativas. Os nomes continuam aqui por outro motivo: um valor antigo gravado no Windows de quem
/// roda o orquestrador seria herdado pela CLI do agente e passaria a valer no lugar do cadastro,
/// com a identidade de outra pessoa. Quem lanca processo filho usa
/// <see cref="CredentialVariables"/> para apagar esses nomes do ambiente herdado.</para>
/// </summary>
public static class IntegrationEnvironment
{
  /// <summary>Tracker de issues Jira.</summary>
  public const string Jira = "jira";

  /// <summary>Tracker de issues Linear.</summary>
  public const string Linear = "linear";

  /// <summary>Azure DevOps (tracker e/ou repositorio).</summary>
  public const string AzureDevOps = "azure-devops";

  /// <summary>Repositorio GitHub.</summary>
  public const string GitHub = "github";

  /// <summary>Repositorio Bitbucket.</summary>
  public const string Bitbucket = "bitbucket";

  /// <summary>Repositorio GitLab (gitlab.com ou instancia propria).</summary>
  public const string GitLab = "gitlab";

  private static readonly Dictionary<string, IntegrationVariableNames> Names =
    new(StringComparer.OrdinalIgnoreCase)
    {
      [Jira] = new("JIRA_HOST", "JIRA_API_TOKEN", User: "JIRA_USER"),
      [Linear] = new("LINEAR_HOST", "LINEAR_API_TOKEN"),
      [AzureDevOps] = new("AZURE_DEVOPS_HOST", "AZURE_DEVOPS_EXT_PAT", Organization: "AZURE_DEVOPS_ORG"),
      [GitHub] = new("GITHUB_HOST", "GITHUB_TOKEN"),
      [Bitbucket] = new("BITBUCKET_HOST", "BITBUCKET_TOKEN"),
      [GitLab] = new("GITLAB_HOST", "GITLAB_PERSONAL_ACCESS_TOKEN"),
    };

  /// <summary>Chaves conhecidas, na ordem em que foram declaradas.</summary>
  public static IReadOnlyCollection<string> Kinds => Names.Keys;

  /// <summary>Nomes das variaveis de uma integracao, ou null para chave desconhecida.</summary>
  /// <param name="kind">Chave canonica da integracao.</param>
  public static IntegrationVariableNames? For(string? kind)
    => string.IsNullOrWhiteSpace(kind) || !Names.TryGetValue(kind, out var names) ? null : names;

  /// <summary>
  /// Todas as variaveis que ja carregaram credencial de integracao, incluindo a forma
  /// <c>&lt;SERVIDOR&gt;_API_KEY</c> que o pool de MCP usava. Nenhuma delas pode chegar a um
  /// processo filho vinda do ambiente da maquina.
  /// </summary>
  public static IReadOnlySet<string> CredentialVariables { get; } = BuildCredentialVariables();

  private static HashSet<string> BuildCredentialVariables()
  {
    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "KIRO_API_KEY" };
    foreach (var (kind, variables) in Names)
    {
      names.Add(variables.Url);
      names.Add(variables.Secret);
      if (variables.User is not null) names.Add(variables.User);
      if (variables.Organization is not null) names.Add(variables.Organization);
      names.Add($"{kind.Replace('-', '_').ToUpperInvariant()}_API_KEY");
    }

    return names;
  }
}
