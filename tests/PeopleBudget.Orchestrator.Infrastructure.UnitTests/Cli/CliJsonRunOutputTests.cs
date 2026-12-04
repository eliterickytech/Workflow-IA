using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// RIC-227, Frente 5 / RIC-65. O que precisa ficar provado: o consumo sai MEDIDO do envelope da
/// CLI (inclusive os tokens de cache, que a estimativa por tamanho de string nao enxerga) e que
/// nenhuma saida fora do formato derruba a execucao — sem envelope, volta texto cru e o
/// chamador estima como antes.
/// </summary>
public class CliJsonRunOutputTests
{
  private const string RealEnvelope = """
    {"is_error":false,"duration_api_ms":4558,"num_turns":1,"session_id":"3b544634","total_cost_usd":0.212872,
    "usage":{"input_tokens":2,"cache_creation_input_tokens":20076,"cache_read_input_tokens":24004,
    "output_tokens":4,"service_tier":"standard"},"subtype":"success","result":"ok"}
    """;

  [Fact]
  public void Parse_ExtractsTextFromResult()
    => Assert.Equal("ok", CliJsonRunOutput.Parse(RealEnvelope).Text);

  [Fact]
  public void Parse_ExtractsMeasuredUsageIncludingCache()
  {
    var usage = CliJsonRunOutput.Parse(RealEnvelope).Usage;

    Assert.NotNull(usage);
    Assert.Equal(2, usage!.InputTokens);
    Assert.Equal(4, usage.OutputTokens);
    Assert.Equal(24004, usage.CacheReadTokens);
    Assert.Equal(20076, usage.CacheCreationTokens);
    Assert.Equal(0.212872m, usage.CostUsd);
    Assert.Equal(44086, usage.TotalTokens);
  }

  [Fact]
  public void Parse_SurvivesNoiseBeforeAndAfterTheEnvelope()
  {
    var noisy = $"aviso de atualizacao disponivel\n{RealEnvelope}\n\n";

    var (text, usage) = CliJsonRunOutput.Parse(noisy);

    Assert.Equal("ok", text);
    Assert.NotNull(usage);
  }

  [Fact]
  public void Parse_ReturnsRawText_WhenOutputIsNotJson()
  {
    var (text, usage) = CliJsonRunOutput.Parse("resposta em texto puro");

    Assert.Equal("resposta em texto puro", text);
    Assert.Null(usage);
  }

  [Fact]
  public void Parse_ReturnsRawText_WhenJsonHasNoResultField()
  {
    var (text, usage) = CliJsonRunOutput.Parse("""{"algum":"json","sem":"result"}""");

    Assert.Equal("""{"algum":"json","sem":"result"}""", text);
    Assert.Null(usage);
  }

  [Fact]
  public void Parse_ReturnsTextWithoutUsage_WhenEnvelopeOmitsUsage()
  {
    var (text, usage) = CliJsonRunOutput.Parse("""{"result":"so o texto"}""");

    Assert.Equal("so o texto", text);
    Assert.Null(usage);
  }

  [Fact]
  public void Parse_IgnoresBracesInsideStrings()
  {
    var (text, _) = CliJsonRunOutput.Parse("""{"result":"um { dentro de string }","usage":{}}""");

    Assert.Equal("um { dentro de string }", text);
  }

  /// <summary>
  /// RIC-232. As voltas do loop agentico ja chegavam neste mesmo envelope e eram descartadas.
  /// Sao elas que explicam a conta: a DRHOPERACAO-53 gastou 10,2 milhoes de tokens para produzir
  /// 12,5 mil caracteres, e o prompt montado explica 44 mil — o resto e historico reenviado a
  /// cada volta.
  /// </summary>
  [Fact]
  public void Parse_ExtractsAgenticTurnsAndApiDuration()
  {
    var usage = CliJsonRunOutput.Parse(RealEnvelope).Usage;

    Assert.NotNull(usage);
    Assert.Equal(1, usage!.Turns);
    Assert.Equal(4558, usage.ApiDurationMs);
  }

  /// <summary>
  /// Nulo e "nao medido"; zero seria uma medida — "nao deu volta nenhuma" — que e impossivel
  /// para um step que produziu saida. Hoje so a CLI com envelope JSON reporta, entao as demais
  /// gravam nulo e isso precisa continuar legivel como ausencia.
  /// </summary>
  [Fact]
  public void Parse_LeavesTurnsNull_WhenEnvelopeOmitsThem()
  {
    var usage = CliJsonRunOutput.Parse(
      """{"result":"ok","usage":{"input_tokens":10,"output_tokens":5}}""").Usage;

    Assert.NotNull(usage);
    Assert.Null(usage!.Turns);
    Assert.Null(usage.ApiDurationMs);
    Assert.Equal(15, usage.TotalTokens);
  }

  /// <summary>Campo presente mas com tipo errado nao pode derrubar a execucao — a mesma
  /// tolerancia que ja vale para o envelope inteiro.</summary>
  [Fact]
  public void Parse_LeavesTurnsNull_WhenFieldIsNotANumber()
  {
    var usage = CliJsonRunOutput.Parse(
      """{"result":"ok","num_turns":"muitas","duration_api_ms":null,"usage":{"output_tokens":1}}""").Usage;

    Assert.NotNull(usage);
    Assert.Null(usage!.Turns);
    Assert.Null(usage.ApiDurationMs);
  }

  /// <summary>As quatro CLIs emitem eventos validados; ferramenta desconhecida nao.</summary>
  [Fact]
  public void EmitsJson_IsTrueOnlyForToolsAlreadyValidated()
  {
    Assert.True(CliJsonRunOutput.EmitsJson("claude"));
    Assert.True(CliJsonRunOutput.EmitsJson("gemini"));
    Assert.True(CliJsonRunOutput.EmitsJson("codex"));
    Assert.True(CliJsonRunOutput.EmitsJson("Copilot"));
    Assert.False(CliJsonRunOutput.EmitsJson("outra"));
  }

  [Fact]
  public void FormatArgs_AskForEventStream_ClaudeWithTheVerboseItRequires()
  {
    Assert.Equal(["--output-format", "stream-json", "--verbose"], CliJsonRunOutput.FormatArgs("claude"));
    Assert.Equal(["--output-format", "stream-json"], CliJsonRunOutput.FormatArgs("gemini"));
    Assert.Equal(["--json"], CliJsonRunOutput.FormatArgs("codex"));
    Assert.Equal(["--output-format", "json"], CliJsonRunOutput.FormatArgs("copilot"));
    Assert.Empty(CliJsonRunOutput.FormatArgs("outra"));
  }

  /// <summary>RIC-271: o evento final do stream do claude traz os campos do envelope antigo.</summary>
  [Fact]
  public void Parse_ClaudeStream_ReadsTextUsageAndTurnsFromTheResultEvent()
  {
    var (text, usage) = CliJsonRunOutput.Parse(CliStreamSamples.Claude);

    Assert.Equal("2", text);
    Assert.NotNull(usage);
    Assert.Equal(7, usage!.InputTokens);
    Assert.Equal(106, usage.OutputTokens);
    Assert.Equal(60709, usage.CacheCreationTokens);
    Assert.Equal(2, usage.Turns);
    Assert.Equal(0.38264624999999997m, usage.CostUsd);
  }

  /// <summary>O gemini passa a ter consumo MEDIDO: a soma bate com o total que ele informa.</summary>
  [Fact]
  public void Parse_GeminiStream_JoinsAnswerAndReadsMeasuredStats()
  {
    var (text, usage) = CliJsonRunOutput.Parse(CliStreamSamples.Gemini);

    Assert.Equal("2", text);
    Assert.NotNull(usage);
    Assert.Equal(18593, usage!.InputTokens);
    Assert.Equal(12177, usage.CacheReadTokens);
    Assert.Equal(32359, usage.TotalTokens);
    Assert.Equal(2, usage.Turns);
    Assert.Equal(0m, usage.CostUsd);
  }

  /// <summary>A resposta do gemini chega em pedacos: o texto final e a juncao, na ordem.</summary>
  [Fact]
  public void Parse_GeminiStream_JoinsDeltaChunksInOrder()
  {
    const string chunks = """
      {"type":"message","role":"assistant","content":"Sao ","delta":true}
      {"type":"message","role":"assistant","content":"2 arquivos.","delta":true}
      {"type":"result","status":"success","stats":{"total_tokens":10,"input_tokens":8,"input":8,"cached":0}}
      """;

    Assert.Equal("Sao 2 arquivos.", CliJsonRunOutput.Parse(chunks).Text);
  }

  /// <summary>Processo encerrado no meio (teto de voltas): sem evento final, nao ha consumo
  /// medido, mas nada quebra.</summary>
  [Fact]
  public void Parse_StreamCutBeforeTheResultEvent_ReturnsRawWithoutUsage()
  {
    var cut = CliStreamSamples.Claude[..CliStreamSamples.Claude.IndexOf("{\"type\":\"result\"", StringComparison.Ordinal)];

    var (text, usage) = CliJsonRunOutput.Parse(cut);

    Assert.Equal(cut, text);
    Assert.Null(usage);
  }

  /// <summary>
  /// O ConPTY intercala sequencias ANSI quando a linha do evento passa da
  /// largura do terminal. O parse recusava o objeto e o JSON cru, com <c>\n</c> literais, ia
  /// para o refinamento.
  /// </summary>
  [Fact]
  public void Parse_ResultadoLongoComSequenciasDoTerminal_ExtraiOTexto()
  {
    var stream = "{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"text\",\"text\":\"[MENSAGEM]a\\nb\x1B[?25l\x1B[1;1H[/MENSAGEM]\"}]}}\r\n" +
                 "{\"type\":\"result\",\"subtype\":\"success\",\"result\":\"[MENSAGEM]a\\n\x1B[K\r\nb[/MENSAGEM]\",\"usage\":{\"input_tokens\":1,\"output_tokens\":2}}\r\n";

    var (text, usage) = CliJsonRunOutput.Parse(stream);

    Assert.Equal("[MENSAGEM]a\nb[/MENSAGEM]", text);
    Assert.NotNull(usage);
  }

  [Fact]
  public void Parse_EventoIntermediarioIlegivel_NaoDescartaOResultado()
  {
    var stream = "{\"type\":\"assistant\",\"text\":\"quebrado\\x\"}\n{\"type\":\"result\",\"result\":\"ok\"}";

    Assert.Equal("ok", CliJsonRunOutput.Parse(stream).Text);
  }
}
