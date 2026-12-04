using PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// De onde sai o carimbo do binario (RIC-261).
///
/// <para>Os testes do <c>CheckHooksBuildHook</c> usam um <c>IHooksBuild</c> dublado, entao
/// provam a REGRA de comparacao e nao a LEITURA do disco. O defeito que motivou esta classe
/// morava justamente na leitura, onde nenhum teste olhava.</para>
///
/// <para>Enquanto o hook era um exe Native AOT, <c>Environment.ProcessPath</c> apontava para o
/// proprio <c>pb-hooks.exe</c>. Com <c>dotnet ma-hooks.dll</c> o processo passou a ser o
/// <c>dotnet.exe</c>, e a comparacao virou "data em que a Microsoft publicou o runtime" contra
/// "data do fonte dos hooks" — o aviso de binario defasado disparava em toda sessao, para
/// sempre, apontando 2026-04-30 com o artefato publicado minutos antes.</para>
///
/// <para>Alarme que soa sempre e alarme que se aprende a ignorar. Quando a defasagem fosse
/// real, ninguem olharia — e a defasagem silenciosa e exatamente o que este hook existe para
/// impedir.</para>
/// </summary>
public class HooksBuildStampTests
{
  /// <summary>
  /// Le o carimbo do arquivo antes e depois de consultar o <see cref="HooksBuildStamp"/>, e
  /// repete enquanto as duas leituras divergirem.
  ///
  /// <para>O MSBuild pode estar reescrevendo o <c>.dll</c> na pasta de saida enquanto o teste
  /// roda — aconteceu duas vezes ao escrever esta classe. Comparar duas leituras de um arquivo
  /// em movimento nao diz nada sobre o codigo, e afirmar "inconclusivo" com
  /// <c>Assert.True</c> nao resolve: continua reprovando o build, que e exatamente o que
  /// ensina a reexecutar a suite em vez de investigar.</para>
  ///
  /// <para>A janela de reescrita e de milissegundos; tres tentativas bastam. Se todas
  /// pegarem o arquivo em movimento, ai sim e sinal de que algo esta reescrevendo o artefato
  /// em loop, e reprovar e a resposta certa.</para>
  /// </summary>
  [Fact]
  public void CarimboDoBinario_VemDoArtefatoENaoDoProcesso()
  {
    var assemblyPath = typeof(HooksBuildStamp).Assembly.Location;
    Assert.True(File.Exists(assemblyPath), $"assembly nao encontrado em '{assemblyPath}'.");

    for (var tentativa = 1; tentativa <= 3; tentativa++)
    {
      var before = File.GetLastWriteTimeUtc(assemblyPath);
      var stamp = new HooksBuildStamp().BinaryUtc;
      var after = File.GetLastWriteTimeUtc(assemblyPath);

      if (before != after)
      {
        Thread.Sleep(50);
        continue;
      }

      Assert.Equal(before, stamp);
      return;
    }

    Assert.Fail("O artefato foi reescrito em todas as tentativas — algo esta republicando em loop.");
  }

  /// <summary>
  /// O executavel do processo (<c>testhost</c> aqui, <c>dotnet.exe</c> em producao) nao pode
  /// ser a fonte do carimbo. Este e o caso exato da regressao.
  /// </summary>
  [Fact]
  public void CarimboDoBinario_NaoVemDoExecutavelDoProcesso()
  {
    var processPath = Environment.ProcessPath;
    var assemblyPath = typeof(HooksBuildStamp).Assembly.Location;

    Assert.False(
      string.Equals(processPath, assemblyPath, StringComparison.OrdinalIgnoreCase),
      "Teste inconclusivo: processo e artefato sao o mesmo arquivo neste ambiente.");

    var stamp = new HooksBuildStamp();

    Assert.NotEqual(File.GetLastWriteTimeUtc(processPath!), stamp.BinaryUtc);
  }
}
