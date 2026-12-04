using PeopleBudget.Orchestrator.Application.Models.Data;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Data;

/// <summary>
/// Acesso ao banco do produto de um ambiente do projeto, com a credencial cadastrada pelo admin.
/// A credencial e decifrada so aqui dentro, no ponto de uso, e nunca sai.
/// </summary>
public interface IProductDatabaseEnvironments
{
  /// <summary>Abre a leitura do ambiente: o leitor so aceita databases de tenants mapeados.</summary>
  Task<ProductDatabaseSession> OpenAsync(Guid projectId, string environment, CancellationToken ct = default);

  /// <summary>Tenants do ambiente (cache de alguns minutos; <paramref name="refresh"/> rele).</summary>
  Task<IReadOnlyList<ProductDatabaseTenant>> ListTenantsAsync(
    Guid projectId, string environment, bool refresh = false, CancellationToken ct = default);

  /// <summary>Confere a conexao e a leitura do mapeamento de tenants.</summary>
  Task<ProductDatabaseConnectionTest> TestAsync(Guid projectId, string environment, CancellationToken ct = default);
}

/// <summary>Leitura aberta num ambiente.</summary>
/// <param name="ControlDatabase">Banco de controle do produto (<c>peoplebudget</c>): TenantInformation e as
/// mensagens de erro e retorno de integracao e dataload. Liberado so para LEITURA pelo <see cref="Reader"/>;
/// <see cref="ResolveTenant"/> nunca o devolve, entao scripts de banco (que podem gravar) seguem so nos tenants.</param>
public sealed record ProductDatabaseSession(
  string Environment,
  IProductDatabaseReadService Reader,
  IReadOnlyList<ProductDatabaseTenant> Tenants,
  string? ControlDatabase = null)
{
  /// <summary>O valor informado aponta para o banco de controle?</summary>
  public bool IsControlDatabase(string? value)
    => !string.IsNullOrWhiteSpace(value) && ControlDatabase is not null
       && string.Equals(value.Trim(), ControlDatabase, StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Resolve o tenant pelo database, pelo nome do cliente ou pelo nome curto (sem diferenca de
  /// maiusculas). Sem correspondencia exata, aceita um trecho do nome que aponte para um unico
  /// tenant. Ambiguo ou desconhecido vira erro com as opcoes, para o modelo nao chutar.
  /// </summary>
  public ProductDatabaseTenant ResolveTenant(string? tenant)
  {
    if (string.IsNullOrWhiteSpace(tenant))
      throw new ArgumentException(
        $"Informe o tenant (cliente ou database) do ambiente '{Environment}'. Use {ProductDatabaseTools.ListTenants} para ver as opcoes.");

    var value = tenant.Trim();
    var exact = Tenants.Where(t =>
        string.Equals(t.Database, value, StringComparison.OrdinalIgnoreCase)
        || string.Equals(t.ClientName, value, StringComparison.OrdinalIgnoreCase)
        || string.Equals(t.SmallName, value, StringComparison.OrdinalIgnoreCase))
      .ToList();
    if (exact.Count == 1)
      return exact[0];

    var partial = exact.Count > 1
      ? exact
      : Tenants.Where(t =>
          t.ClientName.Contains(value, StringComparison.OrdinalIgnoreCase)
          || (t.SmallName?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false))
        .ToList();
    if (partial.Count == 1)
      return partial[0];

    if (partial.Count == 0)
      throw new ArgumentException(
        $"Tenant '{value}' nao encontrado no ambiente '{Environment}'. Use {ProductDatabaseTools.ListTenants} para ver as opcoes.");

    throw new ArgumentException(
      $"'{value}' corresponde a mais de um tenant no ambiente '{Environment}': "
      + string.Join("; ", partial.Take(10).Select(t => $"{t.ClientName} ({t.Database})"))
      + ". Informe o database.");
  }
}

/// <summary>Resultado do teste de conexao de um ambiente.</summary>
public sealed record ProductDatabaseConnectionTest(bool Ok, string Message, int TenantCount);
