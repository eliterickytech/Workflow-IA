using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

public sealed record DatadogRumDefinition(string Query, DateTime From, DateTime To, string TenantId, string TenantName)
{
  public DatadogRumDefinition Until(DateTime requestedAt)
  {
    var end = To < requestedAt ? To : requestedAt;
    if (From >= end) throw new DomainException("O periodo Datadog ainda nao comecou. Informe um inicio anterior ao pedido da extracao.");
    return this with { To = end };
  }

  public static readonly string[] Columns = ["data_hora_brt", "usuario", "email", "tenant_id", "tela", "url_path", "tempo_na_tela_s", "sessao_id"];

  public static BsonDocument Template(DbScriptStep step)
  {
    if (DbScriptTemplate.Parse(step.Pipeline ?? "", step.Id) is not BsonDocument document
      || document.Names.Except(new[] { "query", "from", "to", "tenantId", "tenantName" }).Any()
      || !document.TryGetValue("query", out var query) || !query.IsString || !query.AsString.Contains("@type:view", StringComparison.Ordinal)
      || !document.Contains("from") || !document.Contains("to"))
      throw new ArgumentException("Consulta Datadog exige query de views (@type:view), from e to, sem outros campos.");
    if (!document.TryGetValue("tenantId", out var tenantId) || !tenantId.IsString
      || tenantId.AsString.Length is < 1 or > 128 || !tenantId.AsString.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
      || !document.TryGetValue("tenantName", out var tenantName) || !tenantName.IsString || string.IsNullOrWhiteSpace(tenantName.AsString))
      throw new ArgumentException("Consulta Datadog exige tenantId e tenantName fixos no cadastro do script.");
    return document;
  }

  public static DatadogRumDefinition Resolve(DbScriptStep step, IReadOnlyDictionary<string, BsonValue> values)
  {
    var document = DbScriptTemplate.Resolve(Template(step), values).AsBsonDocument;
    if (document["from"] is not BsonDateTime from || document["to"] is not BsonDateTime to
      || from.MillisecondsSinceEpoch >= to.MillisecondsSinceEpoch)
      throw new DomainException("Informe datas validas: o inicio deve ser anterior ao fim da extracao Datadog.");
    var tenantId = document["tenantId"].AsString;
    return new($"({document["query"].AsString}) @usr.tenantId:\"{tenantId}\"", from.ToUniversalTime(), to.ToUniversalTime(),
      tenantId, document["tenantName"].AsString.Trim());
  }
}
