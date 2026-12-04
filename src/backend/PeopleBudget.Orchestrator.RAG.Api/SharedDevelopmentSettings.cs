using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.RAG.Api;

/// <summary>
/// Em Development, o host de RAG le do <c>appsettings.json</c> da API principal as chaves que os
/// dois precisam ter iguais e que ele nao tem por conta propria (RIC-275).
///
/// <para>O RAG entrou no <c>start-workflow-ai</c> na RIC-275 e caiu na primeira subida: o
/// <c>AddInfrastructure</c> exige <c>MongoDb:ConnectionString</c>, e o <c>appsettings.json</c>
/// deste host traz o campo vazio - o valor era esperado de user-secrets, que nenhuma maquina
/// nova tem. Copiar a string de conexao para um terceiro arquivo versionado aumentaria o problema
/// que o item 0.1 do cronograma (Key Vault) existe para resolver. Ler da API mantem uma fonte so
/// ate la.</para>
///
/// <para>So preenche o que esta vazio: variavel de ambiente, user-secrets ou o proprio
/// appsettings continuam vencendo. Fora de Development nao faz nada.</para>
/// </summary>
public static class SharedDevelopmentSettings
{
  /// <summary>Chaves compartilhadas: o banco, e o JWT para validar o mesmo token que a API emite.</summary>
  public static readonly string[] Keys =
  [
    "MongoDb:ConnectionString",
    "MongoDb:DatabaseName",
    "Jwt:Secret",
    "Jwt:Issuer",
    "Jwt:Audience",
  ];

  /// <summary>Completa a configuracao do host com as chaves vazias, a partir do arquivo da API.</summary>
  /// <param name="builder">Builder do host de RAG.</param>
  public static void Apply(WebApplicationBuilder builder)
  {
    if (!builder.Environment.IsDevelopment())
      return;

    var apiSettingsPath = Path.GetFullPath(Path.Combine(
      builder.Environment.ContentRootPath, "..", "PeopleBudget.Orchestrator.API", "appsettings.json"));

    var missing = Resolve(builder.Configuration, apiSettingsPath);
    if (missing.Count > 0)
      builder.Configuration.AddInMemoryCollection(missing);
  }

  /// <summary>Valores do arquivo da API para as chaves que a configuracao ainda nao tem. Publico para teste.</summary>
  /// <param name="configuration">Configuracao atual do host.</param>
  /// <param name="apiSettingsPath">Caminho do appsettings.json da API.</param>
  public static IReadOnlyDictionary<string, string?> Resolve(IConfiguration configuration, string apiSettingsPath)
  {
    var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
    if (!File.Exists(apiSettingsPath))
      return result;

    JsonNode? api;
    try
    {
      api = JsonNode.Parse(File.ReadAllText(apiSettingsPath));
    }
    catch (System.Text.Json.JsonException)
    {
      return result;
    }

    foreach (var key in Keys)
    {
      if (!string.IsNullOrWhiteSpace(configuration[key]))
        continue;

      var node = key.Split(':').Aggregate(api, (current, part) => current?[part]);
      var value = node is JsonValue jsonValue && jsonValue.TryGetValue<string>(out var text) ? text : null;
      if (!string.IsNullOrWhiteSpace(value))
        result[key] = value;
    }

    return result;
  }
}
