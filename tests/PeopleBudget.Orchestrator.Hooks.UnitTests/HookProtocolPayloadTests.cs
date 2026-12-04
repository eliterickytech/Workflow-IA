using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Equalizacao multi-CLI: o Codex escreve arquivo por <c>apply_patch</c> (patch
/// unificado em <c>input</c>/<c>patch</c>, caminho em <c>path</c>), nao pelo par
/// <c>file_path</c>/<c>new_string</c> do Claude. Sem esses fallbacks os scanners
/// de conteudo ficam registrados e mudos naquele CLI.
/// </summary>
public class HookProtocolPayloadTests
{
  private static PeopleBudget.Orchestrator.Hooks.Application.HookPayload Read(string json)
  {
    var original = Console.In;
    try
    {
      Console.SetIn(new StringReader(json));
      return HookProtocol.ReadPayload();
    }
    finally
    {
      Console.SetIn(original);
    }
  }

  [Theory]
  [InlineData("""{"sessionId":"s1","source":"new"}""", true)]
  [InlineData("""{"toolName":"bash","toolArgs":{"command":"ls"},"sessionId":"s1"}""", true)]
  [InlineData("""{"session_id":"s1","hook_event_name":"SessionStart"}""", false)]
  [InlineData("""{"tool_name":"Bash","tool_input":{"command":"ls"},"session_id":"s1"}""", false)]
  public void ReadPayload_ReconheceOFormatoCamelCaseDoCopilot(string json, bool expected)
  {
    var payload = Read(json);

    Assert.Equal(expected, payload.IsCamelCase);
    Assert.Equal("s1", payload.SessionId);
  }

  [Fact]
  public void ReadPayload_LeNewStringDoEdit()
  {
    var payload = Read("""
      {"tool_name":"Edit","tool_input":{"file_path":"a.cs","new_string":"var x = 1;"}}
      """);

    Assert.Equal("a.cs", payload.FilePath);
    Assert.Equal("var x = 1;", payload.EditedText);
  }

  [Fact]
  public void ReadPayload_CaiParaPatchQuandoNaoHaNewString()
  {
    var payload = Read("""
      {"tool_name":"apply_patch","tool_input":{"path":"b.cs","patch":"+ var y = 2;"}}
      """);

    Assert.Equal("b.cs", payload.FilePath);
    Assert.Equal("+ var y = 2;", payload.EditedText);
  }

  [Fact]
  public void ReadPayload_CaiParaInputQuandoSoHaOPatchInteiro()
  {
    var payload = Read("""
      {"toolName":"apply_patch","toolArgs":{"input":"*** Begin Patch"}}
      """);

    Assert.Contains("Begin Patch", payload.EditedText);
  }

  [Fact]
  public void ReadPayload_ContentTemPrecedenciaSobrePatch()
  {
    var payload = Read("""
      {"tool_name":"Write","tool_input":{"file_path":"c.md","content":"texto","patch":"ignorado"}}
      """);

    Assert.Equal("texto", payload.EditedText);
  }

  [Fact]
  public void ReadPayload_PayloadInvalidoNaoQuebra()
  {
    var payload = Read("nao e json");

    Assert.Null(payload.FilePath);
    Assert.Null(payload.EditedText);
  }
}
