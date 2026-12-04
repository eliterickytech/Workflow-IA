using MongoDB.Bson;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

/// <summary>CSV da extracao: separador ;, GUID legivel e colunas estaveis.</summary>
public class DbScriptCsvWriterTests
{
  private static readonly Guid Id = Guid.Parse("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898");

  [Fact]
  public void Format_Csuuid_ShouldSairComoGuidEmMaiusculas()
    => Assert.Equal("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898",
      DbScriptCsvWriter.Format(new BsonBinaryData(Id, GuidRepresentation.CSharpLegacy)));

  [Theory]
  [InlineData("simples", "simples")]
  [InlineData("com;separador", "\"com;separador\"")]
  [InlineData("com \"aspas\"", "\"com \"\"aspas\"\"\"")]
  public void Escape_ShouldProtegerSeparadorEAspas(string value, string expected)
    => Assert.Equal(expected, DbScriptCsvWriter.Escape(value));

  [Fact]
  public async Task Write_SemColunas_ShouldUsarOsCamposDoPrimeiroDocumentoAchatados()
  {
    var path = Path.Combine(Path.GetTempPath(), $"db-script-{Guid.NewGuid():N}.csv");
    try
    {
      await using (var writer = new DbScriptCsvWriter(path, null))
      {
        await writer.WriteAsync(new BsonDocument
        {
          { "_id", new BsonBinaryData(Id, GuidRepresentation.CSharpLegacy) },
          { "BudgetCycle", new BsonDocument("Name", "Ciclo 2026") },
          { "Status", 3 },
        });
        await writer.WriteAsync(new BsonDocument { { "_id", BsonNull.Value }, { "Status", 4 } });
        Assert.Equal(2, writer.Rows);
      }

      var lines = await File.ReadAllLinesAsync(path);
      Assert.Equal("_id;BudgetCycle.Name;Status", lines[0]);
      Assert.Equal("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898;Ciclo 2026;3", lines[1]);
      Assert.Equal(";;4", lines[2]);
    }
    finally
    {
      File.Delete(path);
    }
  }
}
