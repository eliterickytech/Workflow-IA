using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.ReferenceBaseExport;

/// <summary>
/// Conexao ao banco do produto a partir das variaveis de ambiente do operador:
/// <c>MONGO_{AMBIENTE}_CONNECTIONSTRING</c>, <c>MONGO_{AMBIENTE}_PWD</c> e <c>MONGO_{AMBIENTE}_TENANT</c>
/// (o tenant e o nome do banco). A string pode vir exportada do Studio 3T: os parametros
/// <c>3t.*</c>, que o driver recusa, sao descartados, e a senha e inserida quando a string so
/// traz o usuario. A leitura usa <c>SecondaryPreferred</c>, como os repositorios read-only do worker.
/// </summary>
public static class ProductMongoConnection
{
  /// <summary>Abre o banco do tenant. Lanca <see cref="InvalidOperationException"/> quando falta variavel.</summary>
  public static IMongoDatabase Open(string environment)
  {
    var prefix = $"MONGO_{environment.Trim().ToUpperInvariant()}_";
    var raw = Environment.GetEnvironmentVariable(prefix + "CONNECTIONSTRING");
    var tenant = Environment.GetEnvironmentVariable(prefix + "TENANT");
    if (string.IsNullOrWhiteSpace(raw) || string.IsNullOrWhiteSpace(tenant))
      throw new InvalidOperationException($"Defina {prefix}CONNECTIONSTRING e {prefix}TENANT para ler o banco do produto.");

    var connectionString = Normalize(raw, Environment.GetEnvironmentVariable(prefix + "PWD"));
    var settings = MongoClientSettings.FromConnectionString(connectionString);
    settings.ReadPreference = ReadPreference.SecondaryPreferred;
    return new MongoClient(settings).GetDatabase(tenant);
  }

  /// <summary>Remove os parametros <c>3t.*</c> e insere a senha quando a string nao traz uma.</summary>
  public static string Normalize(string connectionString, string? password)
  {
    var parts = connectionString.Split('?', 2);
    var baseUri = parts[0];
    var query = parts.Length > 1 ? parts[1] : string.Empty;

    var kept = query
      .Split('&', StringSplitOptions.RemoveEmptyEntries)
      .Where(p => !p.StartsWith("3t.", StringComparison.OrdinalIgnoreCase));

    var schemeEnd = baseUri.IndexOf("://", StringComparison.Ordinal);
    var at = baseUri.IndexOf('@');
    if (!string.IsNullOrEmpty(password) && schemeEnd >= 0 && at > schemeEnd)
    {
      var userInfo = baseUri[(schemeEnd + 3)..at];
      if (!userInfo.Contains(':'))
        baseUri = baseUri[..(schemeEnd + 3)] + userInfo + ":" + Uri.EscapeDataString(password) + baseUri[at..];
    }

    var cleanQuery = string.Join('&', kept);
    return cleanQuery.Length > 0 ? $"{baseUri}?{cleanQuery}" : baseUri;
  }
}
