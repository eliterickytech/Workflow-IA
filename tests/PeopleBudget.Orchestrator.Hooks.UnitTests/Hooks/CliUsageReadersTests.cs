using PeopleBudget.Orchestrator.Hooks.Application.Services;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// Leitura do consumo de Codex, Gemini e Copilot pelos arquivos que as proprias CLIs gravam. As
/// fixtures de Codex e Copilot sao linhas REAIS colhidas nesta maquina (rollout do Codex 0.162 e
/// events.jsonl do Copilot 1.0.104), so com campos grandes cortados; a do Gemini segue o formato
/// JSONL da gravacao de chat (metadado, linhas <c>$set</c> e mensagens).
/// </summary>
public class CliUsageReadersTests
{
  private static string Fixture(string name)
    => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Usage", name);

  [Theory]
  [InlineData("codex-rollout.jsonl", ECliTranscriptFormat.Codex)]
  [InlineData("gemini-chat.jsonl", ECliTranscriptFormat.Gemini)]
  [InlineData("copilot-events.jsonl", ECliTranscriptFormat.Copilot)]
  [InlineData("copilot-events-legacy.jsonl", ECliTranscriptFormat.Copilot)]
  public void Detecta_OFormatoPeloConteudo(string fixture, ECliTranscriptFormat expected)
    => Assert.Equal(expected, CliTranscriptReader.Detect(File.ReadAllLines(Fixture(fixture))));

  [Fact]
  public void Detecta_TranscriptDoClaude()
  {
    string[] lines = ["""{"type":"user","timestamp":"2026-10-27T10:00:00Z","message":{"content":"oi"}}"""];
    Assert.Equal(ECliTranscriptFormat.Claude, CliTranscriptReader.Detect(lines));
  }

  [Fact]
  public void Codex_UsaOUltimoAcumuladoESeparaOCache()
  {
    var usage = CliTranscriptReader.ReadFile(Fixture("codex-rollout.jsonl"), skipSidechain: true)!;

    Assert.True(usage.Measured);
    Assert.Equal(CodexRolloutUsageReader.Source, usage.Source);
    Assert.Equal(75252 - 49664, usage.InputTokens);
    Assert.Equal(49664, usage.CacheReadTokens);
    Assert.Equal(246, usage.OutputTokens);
    Assert.Equal(75498, usage.TotalTokens);
    Assert.Equal(3, usage.Turns);
    Assert.Equal(2, usage.ToolCounts["exec"]);
    Assert.Equal(1, usage.ToolCounts["request_user_input_async"]);
    Assert.Equal(DateTimeOffset.Parse("2026-10-19T12:37:23.344Z"), usage.FirstTimestamp);
  }

  [Fact]
  public void Codex_SemTokenCount_NaoMedido()
  {
    string[] lines = ["""{"timestamp":"2026-10-19T12:37:23.344Z","type":"session_meta","payload":{"id":"x"}}"""];

    var usage = CodexRolloutUsageReader.Parse(lines);

    Assert.False(usage.Measured);
    Assert.Equal(0, usage.TotalTokens);
  }

  [Fact]
  public void Gemini_UltimaVersaoDeCadaMensagem_RaciocinioComoSaida()
  {
    var usage = CliTranscriptReader.ReadFile(Fixture("gemini-chat.jsonl"), skipSidechain: true)!;

    Assert.True(usage.Measured);
    Assert.Equal(GeminiChatUsageReader.Source, usage.Source);
    Assert.Equal(2, usage.Turns);
    Assert.Equal(200 + 300 + 10, usage.InputTokens);
    Assert.Equal(80 + 20 + 40, usage.OutputTokens);
    Assert.Equal(1000 + 1200, usage.CacheReadTokens);
    Assert.Equal(1300 + 1550, usage.TotalTokens);
    Assert.Equal(1, usage.ToolCounts["read_file"]);
    Assert.Equal(1, usage.ToolCounts["run_shell_command"]);
  }

  [Fact]
  public void Gemini_FormatoAntigoJsonUnico()
  {
    const string json = """
      {"sessionId":"s","startTime":"2026-06-01T10:00:00Z","messages":[
        {"id":"g1","timestamp":"2026-06-01T10:00:02Z","type":"gemini","tokens":{"input":100,"output":10,"cached":40,"thoughts":5,"tool":0,"total":115}}
      ]}
      """;

    var usage = CliTranscriptReader.Parse(json, isJsonDocument: true);

    Assert.True(usage.Measured);
    Assert.Equal(115, usage.TotalTokens);
    Assert.Equal(40, usage.CacheReadTokens);
  }

  [Fact]
  public void Gemini_SoMensagemDoUsuario_NaoMedido()
  {
    var lines = File.ReadAllLines(Fixture("gemini-chat.jsonl")).Take(2);

    var usage = GeminiChatUsageReader.Parse(string.Join('\n', lines));

    Assert.False(usage.Measured);
  }

  [Fact]
  public void Copilot_CheckpointAcumulado_EntradaSemCache()
  {
    var usage = CliTranscriptReader.ReadFile(Fixture("copilot-events.jsonl"), skipSidechain: true)!;

    Assert.True(usage.Measured);
    Assert.Equal(CopilotEventsUsageReader.Source, usage.Source);
    Assert.Equal(3, usage.InputTokens);
    Assert.Equal(14632, usage.CacheCreationTokens);
    Assert.Equal(0, usage.CacheReadTokens);
    Assert.Equal(5, usage.OutputTokens);
    Assert.Equal(14640, usage.TotalTokens);
    Assert.Equal(1, usage.Turns);
    Assert.Equal(1716, usage.ApiDurationMs);
  }

  [Fact]
  public void Copilot_VersaoAntiga_SomaOsTrechosDoEncerramento()
  {
    var usage = CliTranscriptReader.ReadFile(Fixture("copilot-events-legacy.jsonl"), skipSidechain: true)!;

    Assert.True(usage.Measured);
    Assert.Equal(7920637 + 20627, usage.TotalTokens);
    Assert.Equal(7095037, usage.CacheReadTokens);
    Assert.Equal(825516, usage.CacheCreationTokens);
    Assert.Equal(20627, usage.OutputTokens);
    Assert.Equal(6 + 23 + 8, usage.Turns);
    Assert.Equal(17407 + 108633 + 33540, usage.ApiDurationMs);
    Assert.Equal(1, usage.ToolCounts["powershell"]);
  }

  [Fact]
  public void Copilot_SoRegistrosPorChamada_SomaSemRepetir()
  {
    string[] lines =
    [
      """{"type":"session.start","data":{"sessionId":"s"},"timestamp":"2026-10-29T12:00:00Z"}""",
      """{"type":"session.usage_record","data":{"usage":{"inputTokens":110,"outputTokens":7,"cacheReadTokens":100,"cacheWriteTokens":0,"duration":500,"accounting":{"usageId":"u1"}}},"timestamp":"2026-10-29T12:00:01Z"}""",
      """{"type":"session.usage_record","data":{"usage":{"inputTokens":110,"outputTokens":7,"cacheReadTokens":100,"cacheWriteTokens":0,"duration":500,"accounting":{"usageId":"u1"}}},"timestamp":"2026-10-29T12:00:01Z"}""",
      """{"type":"session.usage_record","data":{"usage":{"inputTokens":220,"outputTokens":3,"cacheReadTokens":200,"cacheWriteTokens":10,"duration":700,"accounting":{"usageId":"u2"}}},"timestamp":"2026-10-29T12:00:02Z"}""",
    ];

    var usage = CopilotEventsUsageReader.Parse(lines);

    Assert.Equal(330 + 10, usage.TotalTokens);
    Assert.Equal(20, usage.InputTokens);
    Assert.Equal(2, usage.Turns);
    Assert.Equal(1200, usage.ApiDurationMs);
  }

  [Fact]
  public void Copilot_SemConsumoAinda_NaoMedidoENaoZero()
  {
    string[] lines =
    [
      """{"type":"session.start","data":{"sessionId":"s"},"timestamp":"2026-10-29T12:00:00Z"}""",
      """{"type":"assistant.message","data":{"content":"ok","outputTokens":12},"timestamp":"2026-10-29T12:00:01Z"}""",
    ];

    var usage = CopilotEventsUsageReader.Parse(lines);

    Assert.False(usage.Measured);
  }

  [Fact]
  public void ArquivoInexistente_DevolveNulo()
    => Assert.Null(CliTranscriptReader.ReadFile(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.jsonl"), true));
}
