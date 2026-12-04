using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;

/// <summary>
/// Banco do produto de um ambiente (dev, hml, prod) do projeto, cadastrado pelo admin do projeto.
///
/// <para>Cada ambiente vira um servidor MCP proprio (<see cref="McpServerName"/>), e a credencial
/// fica so aqui, cifrada: uma credencial de banco por ambiente, a mesma para todo o projeto. Ela
/// nunca volta para a tela nem para a skill; quem a usa e o proprio orquestrador, na hora da
/// consulta.</para>
/// </summary>
public class ProductDatabaseEnvironment
{
  private static readonly Regex KeyPattern = new("^[a-z][a-z0-9-]{1,19}$", RegexOptions.Compiled);

  /// <summary>Banco de controle padrao do PeopleBudget, onde fica <c>TenantInformation</c>.</summary>
  public const string DefaultControlDatabase = "peoplebudget";

  /// <summary>Chave do ambiente, em minusculas (<c>dev</c>, <c>hml</c>, <c>prod</c>).</summary>
  public string Environment { get; set; } = default!;

  /// <summary>Nome de exibicao (ex.: "Producao").</summary>
  public string? DisplayName { get; set; }

  /// <summary>Connection string cifrada pelo protetor de segredos. Nunca sai em claro.</summary>
  public string? ConnectionStringEncrypted { get; set; }

  /// <summary>Endereco do cluster sem usuario e senha, so para a tela mostrar o que esta
  /// cadastrado.</summary>
  public string? ConnectionHost { get; set; }

  /// <summary>Database com o mapeamento de tenants (<c>TenantInformation</c>).</summary>
  public string ControlDatabase { get; set; } = DefaultControlDatabase;

  /// <summary>Tenant/database base para a revisao de consultas em DEV; distinto do banco de controle.</summary>
  public string? ReviewTenant { get; set; }

  public bool IsActive { get; set; } = true;

  public DateTime UpdatedAt { get; set; }

  public Guid? UpdatedBy { get; set; }

  /// <summary>Nome do servidor MCP deste ambiente no catalogo do projeto.</summary>
  public string McpServerName => ServerNameFor(Environment);

  public static string ServerNameFor(string environment) => $"mongodb-{environment}";

  /// <summary>Valida e normaliza a chave: letras minusculas, numeros e hifen, comecando por
  /// letra. Ela compoe o nome do servidor MCP e o nome das tools no harness.</summary>
  public static string NormalizeKey(string? environment)
  {
    var key = (environment ?? string.Empty).Trim().ToLowerInvariant();
    if (!KeyPattern.IsMatch(key))
      throw new DomainException(
        $"Ambiente '{environment}' invalido. Use letras minusculas, numeros ou hifen (ex.: dev, hml, prod).");
    return key;
  }

  /// <summary>Host do cluster tirado da connection string, sem credencial nem parametros:
  /// <c>mongodb+srv://usuario:senha@cluster.x.mongodb.net/?retryWrites</c> vira
  /// <c>cluster.x.mongodb.net</c>.</summary>
  public static string? HostOf(string? connectionString)
  {
    if (string.IsNullOrWhiteSpace(connectionString))
      return null;

    var rest = connectionString.Trim();
    var scheme = rest.IndexOf("://", StringComparison.Ordinal);
    if (scheme >= 0)
      rest = rest[(scheme + 3)..];

    var at = rest.LastIndexOf('@');
    if (at >= 0)
      rest = rest[(at + 1)..];

    var end = rest.IndexOfAny(['/', '?']);
    return end >= 0 ? rest[..end] : rest;
  }
}
