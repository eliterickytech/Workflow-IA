using System.Reflection;
using MongoDB.Bson;

namespace PeopleBudget.Orchestrator.Migrations.Core;

/// <summary>
/// Le os arquivos de dado embutidos em <c>Seed/</c> como recurso do assembly.
///
/// O conteudo esta em Extended JSON canonico (o mesmo formato que o mongosh
/// exporta com <c>EJSON.stringify(..., { relaxed: false })</c>), entao BinData
/// subtipo 3 (CSUUID), datas e inteiros de 32/64 bits voltam com o tipo BSON
/// exato que tinham no banco de origem. Nao ha conversao manual de tipo em
/// lugar nenhum: o que saiu do banco e o que entra.
/// </summary>
public static class SeedResources
{
  private const string ResourcePrefix = "PeopleBudget.Orchestrator.Migrations.Seed.";

  /// <summary>Le um recurso de <c>Seed/</c> como array de documentos BSON.</summary>
  public static BsonArray ReadArray(string fileName)
  {
    var raw = ReadText(fileName);
    var wrapper = BsonDocument.Parse($"{{ \"items\": {raw} }}");
    return wrapper["items"].AsBsonArray;
  }

  /// <summary>Le um recurso de <c>Seed/</c> como texto cru (ex.: o modelo do AGENTS.md, que e
  /// Markdown e nao JSON). Sem BOM: o conteudo vai para o banco e de la para o disco por hash
  /// canonico, e um BOM aqui viraria divergencia permanente.</summary>
  public static string ReadText(string fileName)
    => ReadResourceText(ResourcePrefix + fileName);

  /// <summary>Le um recurso embutido pelo NOME LOGICO completo (recursos declarados com
  /// <c>LogicalName</c> no csproj, fora do prefixo <c>Seed.</c>).</summary>
  public static string ReadResourceText(string resourceName)
  {
    var assembly = Assembly.GetExecutingAssembly();
    using var stream = assembly.GetManifestResourceStream(resourceName)
      ?? throw new InvalidOperationException(
        $"Recurso embutido '{resourceName}' nao encontrado. Confira o LogicalName no csproj. "
        + $"Disponiveis: {string.Join(", ", assembly.GetManifestResourceNames())}");

    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
