using System.Text.Json;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp.Parsing;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Mcp;

// EXEMPLAR da Fase 3: teste de logica pura do AgentFramework (parser estatico).
public class McpToolArgumentsParserTests
{
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Parse_EmptyInput_ReturnsEmptyDictionary(string? json)
  {
    var result = McpToolArgumentsParser.Parse(json);

    Assert.Empty(result);
  }

  [Fact]
  public void Parse_IsCaseInsensitiveOnKeys()
  {
    var result = McpToolArgumentsParser.Parse("""{ "Path": "x" }""");

    Assert.Equal("x", result["path"]);
    Assert.Equal("x", result["PATH"]);
  }

  [Fact]
  public void Parse_ConvertsScalarTypes()
  {
    var result = McpToolArgumentsParser.Parse(
      """{ "s": "txt", "i": 42, "d": 3.5, "t": true, "f": false, "n": null }""");

    Assert.Equal("txt", result["s"]);
    // O ternario "TryGetInt64 ? long : GetDouble()" promove todo numero a double.
    Assert.Equal(42d, result["i"]);
    Assert.Equal(3.5d, result["d"]);
    Assert.Equal(true, result["t"]);
    Assert.Equal(false, result["f"]);
    Assert.Equal(string.Empty, result["n"]);
  }

  [Fact]
  public void Parse_ConvertsArraysAndNestedObjects()
  {
    var result = McpToolArgumentsParser.Parse(
      """{ "arr": [1, "two"], "obj": { "k": "v" } }""");

    var arr = Assert.IsType<List<object>>(result["arr"]);
    Assert.Equal(2, arr.Count);
    Assert.Equal(1d, arr[0]);
    Assert.Equal("two", arr[1]);

    var nested = Assert.IsType<Dictionary<string, object>>(result["obj"]);
    Assert.Equal("v", nested["k"]);
  }

  [Fact]
  public void Parse_NonObjectRoot_Throws()
  {
    Assert.Throws<InvalidOperationException>(() => McpToolArgumentsParser.Parse("[1, 2, 3]"));
  }

  [Fact]
  public void Parse_InvalidJson_ThrowsJsonException()
  {
    // JsonReaderException deriva de JsonException; ThrowsAny aceita a subclasse.
    Assert.ThrowsAny<JsonException>(() => McpToolArgumentsParser.Parse("{ not json"));
  }
}
