using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Mcp;

// McpToolCallParser e `internal static` e o assembly AgentFramework NAO expoe
// InternalsVisibleTo para este projeto de teste. Como nao podemos alterar o
// csproj/props, chamamos os metodos publicos por reflection (o coverlet conta
// cobertura pelo IL executado, independente de como o metodo foi invocado).
public class McpToolCallParserTests
{
  private static readonly Type ParserType =
    typeof(PeopleBudget.Orchestrator.AgentFramework.Mcp.ProvidedAgentTools).Assembly
      .GetType("PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp.McpToolCallParser", throwOnError: true)!;

  private static readonly MethodInfo ParseMethod =
    ParserType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static)!;

  private static IReadOnlyList<MCPToolCallRequest> Parse(string? output)
  {
    try
    {
      return (IReadOnlyList<MCPToolCallRequest>)ParseMethod.Invoke(null, new object?[] { output })!;
    }
    catch (TargetInvocationException ex) when (ex.InnerException is not null)
    {
      // Reflection embrulha a excecao real; re-lanca preservando o tipo/stack
      // para que os asserts de Assert.Throws funcionem como no exemplar.
      ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
      throw; // inalcancavel
    }
  }

  private static string Fence(string json) => "```mcp-tool\n" + json + "\n```";

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Parse_EmptyInput_ReturnsEmptyList(string? output)
  {
    var result = Parse(output);

    Assert.Empty(result);
  }

  [Fact]
  public void Parse_NoFence_ReturnsEmptyList()
  {
    var result = Parse("apenas um texto qualquer sem bloco de ferramenta");

    Assert.Empty(result);
  }

  [Fact]
  public void Parse_FenceWithWhitespaceContent_IsSkipped()
  {
    var result = Parse("```mcp-tool```");

    Assert.Empty(result);
  }

  [Fact]
  public void Parse_SingleObject_WithToolAndArguments()
  {
    var result = Parse(Fence("""{ "tool": "get_issue", "arguments": { "path": "x" } }"""));

    var request = Assert.Single(result);
    Assert.Equal("get_issue", request.ToolName);
    Assert.Equal("x", request.Parameters["path"]);
  }

  [Fact]
  public void Parse_UsesToolNameAlias()
  {
    var result = Parse(Fence("""{ "toolName": "run_query" }"""));

    var request = Assert.Single(result);
    Assert.Equal("run_query", request.ToolName);
    Assert.Empty(request.Parameters);
  }

  [Fact]
  public void Parse_UsesParametersAlias()
  {
    var result = Parse(Fence("""{ "tool": "run_query", "parameters": { "limit": 5 } }"""));

    var request = Assert.Single(result);
    // Numero JSON e promovido a double pelo ternario (long -> double).
    Assert.Equal(5d, request.Parameters["limit"]);
  }

  [Fact]
  public void Parse_MissingTool_IsSkipped()
  {
    var result = Parse(Fence("""{ "arguments": { "path": "x" } }"""));

    Assert.Empty(result);
  }

  [Fact]
  public void Parse_EmptyToolName_IsSkipped()
  {
    var result = Parse(Fence("""{ "tool": "   " }"""));

    Assert.Empty(result);
  }

  [Fact]
  public void Parse_ArrayRoot_EnumeratesEachItem_AndSkipsInvalid()
  {
    var json = """[ { "tool": "a" }, { "noTool": true }, { "tool": "b" } ]""";

    var result = Parse(Fence(json));

    Assert.Equal(2, result.Count);
    Assert.Equal("a", result[0].ToolName);
    Assert.Equal("b", result[1].ToolName);
  }

  [Fact]
  public void Parse_MultipleFences_AreCombined()
  {
    var output = Fence("""{ "tool": "a" }""") + "\ntexto no meio\n" + Fence("""{ "tool": "b" }""");

    var result = Parse(output);

    Assert.Equal(2, result.Count);
    Assert.Equal("a", result[0].ToolName);
    Assert.Equal("b", result[1].ToolName);
  }

  [Fact]
  public void Parse_FenceMarkerIsCaseInsensitive()
  {
    var result = Parse("```MCP-TOOL\n{ \"tool\": \"a\" }\n```");

    var request = Assert.Single(result);
    Assert.Equal("a", request.ToolName);
  }

  [Fact]
  public void Parse_ParameterKeys_AreCaseInsensitive()
  {
    var result = Parse(Fence("""{ "tool": "t", "arguments": { "Path": "x" } }"""));

    var request = Assert.Single(result);
    Assert.Equal("x", request.Parameters["path"]);
    Assert.Equal("x", request.Parameters["PATH"]);
  }

  [Fact]
  public void Parse_ConvertsAllValueKinds()
  {
    var json = """
      { "tool": "t", "arguments": { "s": "txt", "i": 42, "d": 3.5, "t": true, "f": false, "n": null, "arr": [1, "two"], "obj": { "k": "v" } } }
      """;

    var result = Parse(Fence(json));

    var request = Assert.Single(result);
    Assert.Equal("txt", request.Parameters["s"]);
    Assert.Equal(42d, request.Parameters["i"]);
    Assert.Equal(3.5d, request.Parameters["d"]);
    Assert.Equal(true, request.Parameters["t"]);
    Assert.Equal(false, request.Parameters["f"]);
    // McpToolCallParser NAO tem case explicito para Null: cai no default
    // (`element.ToString()`), que retorna string vazia para valores nulos.
    Assert.Equal(string.Empty, request.Parameters["n"]);

    var arr = Assert.IsType<List<object>>(request.Parameters["arr"]);
    Assert.Equal(2, arr.Count);
    Assert.Equal(1d, arr[0]);
    Assert.Equal("two", arr[1]);

    var nested = Assert.IsType<Dictionary<string, object>>(request.Parameters["obj"]);
    Assert.Equal("v", nested["k"]);
  }

  [Fact]
  public void Parse_ObjectWithoutArguments_HasEmptyParameters()
  {
    var result = Parse(Fence("""{ "tool": "t" }"""));

    var request = Assert.Single(result);
    Assert.Empty(request.Parameters);
  }

  [Fact]
  public void Parse_InvalidJsonInsideFence_ThrowsJsonException()
  {
    Assert.ThrowsAny<JsonException>(() => Parse(Fence("{ not json")));
  }
}
