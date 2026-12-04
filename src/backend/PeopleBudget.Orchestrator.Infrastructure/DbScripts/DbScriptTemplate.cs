using System.Globalization;
using System.Text.Json;
using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// Placeholders dos passos e conversao dos parametros.
///
/// <para><b>Marcadores</b> (objetos no JSON do passo):</para>
/// <list type="bullet">
/// <item><c>{"$param":"Nome"}</c>: troca o objeto inteiro pelo valor do parametro.</item>
/// <item><c>{"$optional":"Nome","value":X}</c>: com o parametro informado, vira X ja resolvido;
/// sem ele, a CHAVE que o contem some do documento (ou o item some do array). E o filtro que nos
/// scripts antigos ficava comentado.</item>
/// <item><c>{"$fromStep":"passo","field":"_id"}</c>: lista dos valores do campo nos documentos
/// que o passo de agregacao anterior devolveu. Liga a selecao a escrita.</item>
/// </list>
///
/// <para>O valor entra como BSON do tipo declarado, nunca como texto colado: GUID vira
/// <c>BinData(3)</c> CSharpLegacy (CSUUID), igual ao produto; um texto com aspas ou chaves num
/// parametro e so um texto, sem como virar operador.</para>
/// </summary>
public static class DbScriptTemplate
{
  public const string ParamMarker = "$param";
  public const string OptionalMarker = "$optional";
  public const string FromStepMarker = "$fromStep";

  /// <summary>Le o JSON do passo (aceita <c>CSUUID("...")</c>, <c>ISODate("...")</c>).</summary>
  public static BsonValue Parse(string json, string what)
  {
    try
    {
      return BsonDocument.Parse("{\"v\":" + json + "\n}")["v"];
    }
    catch (Exception ex)
    {
      throw new ArgumentException($"{what} nao e um JSON valido: {ex.Message}");
    }
  }

  /// <summary>Nomes de parametro citados em <c>$param</c> e <c>$optional</c>.</summary>
  public static IReadOnlySet<string> ParametersUsed(BsonValue node)
  {
    var names = new HashSet<string>(StringComparer.Ordinal);
    Visit(node, doc =>
    {
      if (IsMarker(doc, ParamMarker, 1)) names.Add(doc[ParamMarker].AsString);
      if (IsMarker(doc, OptionalMarker, 2) && doc.Contains("value")) names.Add(doc[OptionalMarker].AsString);
    });
    return names;
  }

  /// <summary>Passos citados em <c>$fromStep</c>.</summary>
  public static IReadOnlyList<(string Step, string Field)> StepReferences(BsonValue node)
  {
    var refs = new List<(string, string)>();
    Visit(node, doc =>
    {
      if (IsMarker(doc, FromStepMarker, 2) && doc.Contains("field"))
        refs.Add((doc[FromStepMarker].AsString, doc["field"].AsString));
    });
    return refs;
  }

  /// <summary>Resolve os marcadores. <paramref name="values"/> traz so os parametros
  /// informados; <paramref name="stepValues"/> devolve os valores de um passo anterior.</summary>
  public static BsonValue Resolve(
    BsonValue node,
    IReadOnlyDictionary<string, BsonValue> values,
    Func<string, string, BsonArray>? stepValues = null)
    => ResolveNode(node, values, stepValues) ?? BsonNull.Value;

  private static BsonValue? ResolveNode(BsonValue node, IReadOnlyDictionary<string, BsonValue> values, Func<string, string, BsonArray>? stepValues)
  {
    switch (node)
    {
      case BsonDocument doc when IsMarker(doc, ParamMarker, 1):
      {
        var name = doc[ParamMarker].AsString;
        return values.TryGetValue(name, out var value)
          ? value
          : throw new ArgumentException($"Parametro '{name}' nao informado.");
      }
      case BsonDocument doc when IsMarker(doc, OptionalMarker, 2) && doc.Contains("value"):
        return values.ContainsKey(doc[OptionalMarker].AsString) ? ResolveNode(doc["value"], values, stepValues) : null;
      case BsonDocument doc when IsMarker(doc, FromStepMarker, 2) && doc.Contains("field"):
        return stepValues is null
          ? throw new ArgumentException($"{FromStepMarker} so vale em passo de escrita, depois do passo citado.")
          : stepValues(doc[FromStepMarker].AsString, doc["field"].AsString);
      case BsonDocument doc:
      {
        var result = new BsonDocument();
        foreach (var element in doc)
          if (ResolveNode(element.Value, values, stepValues) is { } resolved)
            result.Add(element.Name, resolved);
        return result;
      }
      case BsonArray array:
      {
        var result = new BsonArray();
        foreach (var item in array)
          if (ResolveNode(item, values, stepValues) is { } resolved)
            result.Add(resolved);
        return result;
      }
      default:
        return node;
    }
  }

  /// <summary>
  /// Converte o valor cru do parametro para o BSON do tipo declarado e devolve tambem a forma
  /// canonica em JSON: e ela que fica gravada na execucao e que o apply compara com o dry-run.
  /// </summary>
  public static (BsonValue Value, string Canonical) Convert(DbScriptParameter parameter, JsonElement raw)
  {
    try
    {
      return parameter.Type switch
      {
        DbScriptParameterTypes.Guid => One(ToGuid(raw), g => new BsonBinaryData(g, GuidRepresentation.CSharpLegacy), g => g.ToString("D").ToUpperInvariant()),
        DbScriptParameterTypes.GuidList => Many(raw, ToGuid, g => new BsonBinaryData(g, GuidRepresentation.CSharpLegacy), g => g.ToString("D").ToUpperInvariant()),
        DbScriptParameterTypes.String => One(ToText(raw), s => new BsonString(s), s => s),
        DbScriptParameterTypes.StringList => Many(raw, ToText, s => new BsonString(s), s => s),
        DbScriptParameterTypes.Int => One(ToLong(raw), Number, n => n),
        DbScriptParameterTypes.IntList => Many(raw, ToLong, Number, n => n),
        DbScriptParameterTypes.Bool => One(ToBool(raw), b => (BsonValue)b, b => b),
        DbScriptParameterTypes.Date => One(ToDate(raw), d => new BsonDateTime(d), d => d.ToString("O", CultureInfo.InvariantCulture)),
        _ => throw new ArgumentException($"tipo '{parameter.Type}' desconhecido"),
      };
    }
    catch (Exception ex) when (ex is FormatException or InvalidOperationException or ArgumentException or OverflowException)
    {
      throw new ArgumentException($"Parametro '{parameter.Name}' ({parameter.Type}) invalido: {ex.Message}");
    }
  }

  /// <summary>Valor ausente: nao veio, veio nulo ou texto vazio.</summary>
  public static bool IsEmpty(JsonElement raw)
    => raw.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
       || (raw.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(raw.GetString()))
       || (raw.ValueKind == JsonValueKind.Array && raw.GetArrayLength() == 0);

  private static BsonValue Number(long n) => n is >= int.MinValue and <= int.MaxValue ? new BsonInt32((int)n) : new BsonInt64(n);

  private static (BsonValue, string) One<T>(T value, Func<T, BsonValue> bson, Func<T, object> canonical)
    => (bson(value), JsonSerializer.Serialize(canonical(value)));

  /// <summary>Lista: array JSON ou texto separado por virgula, ponto e virgula ou quebra de linha.</summary>
  private static (BsonValue, string) Many<T>(JsonElement raw, Func<JsonElement, T> item, Func<T, BsonValue> bson, Func<T, object> canonical)
  {
    var items = raw.ValueKind == JsonValueKind.Array
      ? raw.EnumerateArray().Select(item).ToList()
      : ToText(raw).Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(part => item(JsonSerializer.SerializeToElement(part))).ToList();
    if (items.Count == 0) throw new FormatException("lista vazia");
    return (new BsonArray(items.Select(bson)), JsonSerializer.Serialize(items.Select(canonical)));
  }

  private static Guid ToGuid(JsonElement raw)
  {
    var text = ToText(raw);
    if (text.StartsWith("CSUUID(", StringComparison.OrdinalIgnoreCase) || text.StartsWith("UUID(", StringComparison.OrdinalIgnoreCase))
      text = text[(text.IndexOf('(') + 1)..].TrimEnd(')').Trim('"', '\'', ' ');
    return Guid.Parse(text);
  }

  private static string ToText(JsonElement raw) => raw.ValueKind switch
  {
    JsonValueKind.String => raw.GetString()!.Trim(),
    JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => raw.GetRawText(),
    _ => throw new FormatException($"esperado texto, veio {raw.ValueKind}"),
  };

  private static long ToLong(JsonElement raw)
    => raw.ValueKind == JsonValueKind.Number ? raw.GetInt64() : long.Parse(ToText(raw), NumberStyles.Integer, CultureInfo.InvariantCulture);

  private static bool ToBool(JsonElement raw) => raw.ValueKind switch
  {
    JsonValueKind.True => true,
    JsonValueKind.False => false,
    _ => bool.Parse(ToText(raw)),
  };

  private static DateTime ToDate(JsonElement raw)
    => DateTime.Parse(ToText(raw), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

  private static bool IsMarker(BsonDocument doc, string marker, int elementCount)
    => doc.ElementCount == elementCount && doc.Contains(marker) && doc[marker].IsString;

  private static void Visit(BsonValue node, Action<BsonDocument> onDocument)
  {
    switch (node)
    {
      case BsonDocument doc:
        onDocument(doc);
        foreach (var element in doc) Visit(element.Value, onDocument);
        break;
      case BsonArray array:
        foreach (var item in array) Visit(item, onDocument);
        break;
    }
  }
}
