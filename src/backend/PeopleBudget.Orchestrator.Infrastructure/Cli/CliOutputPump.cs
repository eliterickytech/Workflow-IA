namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Le a saida de um processo EM PEDACOS, entregando cada um assim que chega, e devolve o
/// texto completo ao final (RIC-227, Frente 2).
///
/// Existe porque o caminho one-shot lia com <c>ReadToEndAsync</c> e so publicava a saida
/// depois que o processo terminava. Como uma etapa leva de 15 a 25 minutos, a trilha ficava
/// vazia esse tempo inteiro e a tela nao tinha como distinguir "trabalhando" de "travado":
/// na primeira execucao real, uma sessao de 12 minutos gravou 75 caracteres.
///
/// Fica fora do gerenciador de sessoes para poder ser exercitado sem spawn de processo — o
/// comportamento que importa (emitir enquanto le, e nao no fim) e o que se quer travar.
/// </summary>
public static class CliOutputPump
{
  private const int BufferSize = 4096;

  /// <summary>
  /// Bombeia o leitor ate o fim. Cada pedaco vai CRU, com as sequencias ANSI que a CLI
  /// escreve: limpar aqui esconderia do log o que a CLI realmente emitiu.
  /// </summary>
  /// <param name="reader">Saida do processo.</param>
  /// <param name="onChunk">Recebe cada pedaco. Excecao aqui NAO interrompe a leitura — um
  /// consumidor com defeito nao pode fazer o processo perder saida.</param>
  /// <param name="onChunkFailure">Chamado quando <paramref name="onChunk"/> lanca, para o
  /// chamador registrar o problema sem que este helper conheca o log da aplicacao.</param>
  /// <param name="ct">Cancelamento.</param>
  public static async Task<string> PumpAsync(
    TextReader reader,
    Action<string> onChunk,
    Action<Exception>? onChunkFailure = null,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(reader);
    ArgumentNullException.ThrowIfNull(onChunk);

    var buffer = new char[BufferSize];
    var full = new System.Text.StringBuilder();

    while (true)
    {
      var read = await reader.ReadAsync(buffer.AsMemory(), ct);
      if (read == 0) break;

      var chunk = new string(buffer, 0, read);
      full.Append(chunk);

      try
      {
        onChunk(chunk);
      }
      catch (Exception ex)
      {
        onChunkFailure?.Invoke(ex);
      }
    }

    return full.ToString();
  }
}
