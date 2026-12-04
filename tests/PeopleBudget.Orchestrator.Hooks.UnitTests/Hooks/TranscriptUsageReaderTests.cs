using PeopleBudget.Orchestrator.Hooks.Application.Services;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// Leitura do transcript JSONL do Claude Code. O ponto delicado e a duplicacao: o Claude grava
/// uma linha por bloco de conteudo da mesma resposta, todas com o mesmo <c>usage</c>, e somar
/// linha a linha multiplicaria o consumo.
/// </summary>
public class TranscriptUsageReaderTests
{
  private static readonly string[] Sample =
  [
    """{"type":"user","timestamp":"2026-10-27T10:00:00Z","message":{"role":"user","content":"faz a tarefa"}}""",
    """{"type":"assistant","timestamp":"2026-10-27T10:00:05Z","requestId":"req_1","message":{"id":"msg_1","model":"claude-opus","content":[{"type":"text","text":"vou ler"}],"usage":{"input_tokens":10,"output_tokens":5,"cache_read_input_tokens":100,"cache_creation_input_tokens":20}}}""",
    """{"type":"assistant","timestamp":"2026-10-27T10:00:06Z","requestId":"req_1","message":{"id":"msg_1","model":"claude-opus","content":[{"type":"tool_use","id":"tu_1","name":"Read","input":{}}],"usage":{"input_tokens":10,"output_tokens":5,"cache_read_input_tokens":100,"cache_creation_input_tokens":20}}}""",
    """{"type":"user","timestamp":"2026-10-27T10:00:07Z","message":{"role":"user","content":[{"type":"tool_result","tool_use_id":"tu_1","content":"..."}]}}""",
    """{"type":"assistant","timestamp":"2026-10-27T10:00:10Z","requestId":"req_2","message":{"id":"msg_2","model":"claude-opus","content":[{"type":"tool_use","id":"tu_2","name":"Bash","input":{}},{"type":"tool_use","id":"tu_3","name":"Edit","input":{}}],"usage":{"input_tokens":1,"output_tokens":2,"cache_read_input_tokens":3,"cache_creation_input_tokens":4}}}""",
    """{"type":"assistant","timestamp":"2026-10-27T10:00:11Z","requestId":"req_2","message":{"id":"msg_2","model":"claude-opus","content":[{"type":"tool_use","id":"tu_2","name":"Bash","input":{}}],"usage":{"input_tokens":1,"output_tokens":2,"cache_read_input_tokens":3,"cache_creation_input_tokens":4}}}""",
    """{"type":"assistant","isSidechain":true,"timestamp":"2026-10-27T10:05:00Z","message":{"id":"msg_side","model":"claude-opus","content":[{"type":"tool_use","id":"tu_9","name":"Grep","input":{}}],"usage":{"input_tokens":1000,"output_tokens":1000,"cache_read_input_tokens":0,"cache_creation_input_tokens":0}}}""",
    """{"type":"assistant","timestamp":"2026-10-27T10:00:12Z","message":{"id":"msg_synth","model":"<synthetic>","content":[{"type":"text","text":"erro"}],"usage":{"input_tokens":0,"output_tokens":0}}}""",
    """{"type":"assistant","message":{"id":"msg_parcial" """,
  ];

  [Fact]
  public void DeduplicaPorMessageIdESomaOsQuatroContadores()
  {
    var usage = TranscriptUsageReader.Parse(Sample, skipSidechain: true);

    Assert.Equal(11, usage.InputTokens);
    Assert.Equal(7, usage.OutputTokens);
    Assert.Equal(103, usage.CacheReadTokens);
    Assert.Equal(24, usage.CacheCreationTokens);
    Assert.Equal(145, usage.TotalTokens);
    Assert.Equal(2, usage.Turns);
  }

  [Fact]
  public void ContaFerramentasUmaVezPorChamada()
  {
    var usage = TranscriptUsageReader.Parse(Sample, skipSidechain: true);

    Assert.Equal(1, usage.ToolCounts["Read"]);
    Assert.Equal(1, usage.ToolCounts["Bash"]);
    Assert.Equal(1, usage.ToolCounts["Edit"]);
    Assert.False(usage.ToolCounts.ContainsKey("Grep"));
    Assert.Equal("Bash x1, Edit x1, Read x1", usage.ToolSummary());
  }

  [Fact]
  public void GuardaPrimeiroEUltimoInstanteSemAsLinhasDeSubagente()
  {
    var usage = TranscriptUsageReader.Parse(Sample, skipSidechain: true);

    Assert.Equal(DateTimeOffset.Parse("2026-10-27T10:00:00Z"), usage.FirstTimestamp);
    Assert.Equal(DateTimeOffset.Parse("2026-10-27T10:00:12Z"), usage.LastTimestamp);
  }

  [Fact]
  public void TranscriptDoSubagenteContaAsLinhasSidechain()
  {
    var usage = TranscriptUsageReader.Parse(Sample, skipSidechain: false);

    Assert.Equal(2145, usage.TotalTokens);
    Assert.Equal(3, usage.Turns);
    Assert.Equal(1, usage.ToolCounts["Grep"]);
  }

  [Fact]
  public void ResumoOrdenaPelaFerramentaMaisUsada()
  {
    var lines = new[]
    {
      """{"type":"assistant","message":{"id":"a","content":[{"type":"tool_use","id":"1","name":"Read"},{"type":"tool_use","id":"2","name":"Read"},{"type":"tool_use","id":"3","name":"Edit"}]}}""",
    };

    Assert.Equal("Read x2, Edit x1", TranscriptUsageReader.Parse(lines).ToolSummary());
  }

  [Fact]
  public void TranscriptInexistente_DevolveNulo()
  {
    var path = Path.Combine(Path.GetTempPath(), $"nao-existe-{Guid.NewGuid():N}.jsonl");

    Assert.Null(TranscriptUsageReader.ReadFile(path, skipSidechain: true));
    Assert.Null(TranscriptUsageReader.ReadFile(null, skipSidechain: true));
  }

  [Fact]
  public void LeArquivoDoDisco()
  {
    var path = Path.Combine(Path.GetTempPath(), $"transcript-{Guid.NewGuid():N}.jsonl");
    File.WriteAllLines(path, Sample);
    try
    {
      var usage = TranscriptUsageReader.ReadFile(path, skipSidechain: true);

      Assert.NotNull(usage);
      Assert.Equal(145, usage!.TotalTokens);
    }
    finally
    {
      File.Delete(path);
    }
  }

  [Fact]
  public void SemFerramenta_ResumoNulo()
  {
    Assert.Null(TranscriptUsageReader.Parse([]).ToolSummary());
  }
}
