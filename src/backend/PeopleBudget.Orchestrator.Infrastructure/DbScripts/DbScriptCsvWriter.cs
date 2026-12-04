using System.Globalization;
using System.Text;
using MongoDB.Bson;
using MongoDB.Bson.IO;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// CSV da extracao, gravado em streaming (um documento por vez, sem carregar o resultado em
/// memoria). Separador <c>;</c> e UTF-8 com BOM, como os scripts antigos geravam para o Excel em
/// pt-BR.
///
/// <para>Colunas: as do passo (<c>columns</c>, aceita caminho com ponto) ou, sem elas, os campos
/// do primeiro documento, com subdocumento achatado em <c>Pai.Filho</c>. GUID sai como texto
/// (<c>C8B2D284-...</c>), igual ao Studio 3T; array e subdocumento fora das colunas saem em JSON.</para>
/// </summary>
public sealed class DbScriptCsvWriter : IAsyncDisposable
{
  public const char Separator = ';';

  private readonly StreamWriter _writer;
  private IReadOnlyList<string>? _columns;

  public long Rows { get; private set; }

  public DbScriptCsvWriter(string path, IReadOnlyList<string>? columns)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    _writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    _columns = columns is { Count: > 0 } ? columns : null;
    if (_columns is not null) WriteHeader();
  }

  public async Task WriteAsync(BsonDocument document)
  {
    if (_columns is null)
    {
      _columns = Flatten(document).Select(pair => pair.Key).ToList();
      WriteHeader();
    }

    var line = new StringBuilder();
    for (var i = 0; i < _columns.Count; i++)
    {
      if (i > 0) line.Append(Separator);
      line.Append(Escape(Format(Lookup(document, _columns[i]))));
    }
    await _writer.WriteLineAsync(line.ToString());
    Rows++;
  }

  public async ValueTask DisposeAsync()
  {
    if (_columns is null) WriteHeaderLine(["(sem resultado)"]);
    await _writer.FlushAsync();
    await _writer.DisposeAsync();
  }

  private void WriteHeader() => WriteHeaderLine(_columns!);

  private void WriteHeaderLine(IEnumerable<string> names)
    => _writer.WriteLine(string.Join(Separator, names.Select(Escape)));

  /// <summary>Campos do documento, com subdocumento achatado em caminho com ponto.</summary>
  internal static IEnumerable<KeyValuePair<string, BsonValue>> Flatten(BsonDocument document, string prefix = "")
  {
    foreach (var element in document)
    {
      var name = prefix + element.Name;
      if (element.Value is BsonDocument child && child.ElementCount > 0)
        foreach (var nested in Flatten(child, name + "."))
          yield return nested;
      else
        yield return new(name, element.Value);
    }
  }

  internal static BsonValue Lookup(BsonDocument document, string path)
  {
    BsonValue current = document;
    foreach (var part in path.Split('.'))
    {
      if (current is not BsonDocument doc || !doc.TryGetValue(part, out var next))
        return BsonNull.Value;
      current = next;
    }
    return current;
  }

  internal static string Format(BsonValue value) => value switch
  {
    null or BsonNull or BsonUndefined => string.Empty,
    BsonString s => s.Value,
    BsonBinaryData { SubType: BsonBinarySubType.UuidLegacy } b => b.ToGuid(GuidRepresentation.CSharpLegacy).ToString("D").ToUpperInvariant(),
    BsonBinaryData { SubType: BsonBinarySubType.UuidStandard } b => b.ToGuid(GuidRepresentation.Standard).ToString("D").ToUpperInvariant(),
    BsonDateTime d => d.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
    BsonBoolean b => b.Value ? "true" : "false",
    BsonInt32 i => i.Value.ToString(CultureInfo.InvariantCulture),
    BsonInt64 l => l.Value.ToString(CultureInfo.InvariantCulture),
    BsonDouble d => d.Value.ToString("R", CultureInfo.InvariantCulture),
    BsonDecimal128 m => m.Value.ToString(),
    BsonObjectId o => o.Value.ToString(),
    BsonArray a when a.All(item => item is BsonBinaryData { SubType: BsonBinarySubType.UuidLegacy or BsonBinarySubType.UuidStandard }) && a.Count > 0
      => string.Join(",", a.Select(Format)),
    _ => value.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson }),
  };

  internal static string Escape(string value)
    => value.IndexOfAny([Separator, '"', '\n', '\r']) >= 0
      ? "\"" + value.Replace("\"", "\"\"") + "\""
      : value;
}
