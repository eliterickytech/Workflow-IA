using PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Build;

/// <summary>
/// A instalacao do publish do <c>ma-hooks</c> nao pode depender de a pasta estar livre.
///
/// <para>Medido em 04/10/2026: com uma ponte <c>mcp-proxy</c> no ar, o publish direto em
/// <c>.ai/hooks/bin</c> falhava e os guardrails seguiam com o binario antigo. Renomear o arquivo
/// em uso funcionou; sobrescrever, nao.</para>
/// </summary>
public class PublishedFilesInstallerTests
{
  private static string NovaPasta() => Directory.CreateTempSubdirectory().FullName;

  private static string Escreve(string pasta, string nome, string conteudo)
  {
    var caminho = Path.Combine(pasta, nome);
    Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
    File.WriteAllText(caminho, conteudo);
    return caminho;
  }

  [Fact]
  public void DestinoLivre_RecebeOsArquivosNovos()
  {
    var staging = NovaPasta();
    var destino = NovaPasta();
    Escreve(staging, "ma-hooks.dll", "novo");
    Escreve(staging, Path.Combine("runtimes", "win", "nativo.dll"), "nativo");
    Escreve(destino, "ma-hooks.dll", "antigo");

    var postosDeLado = PublishedFilesInstaller.Install(staging, destino);

    Assert.Equal(0, postosDeLado);
    Assert.Equal("novo", File.ReadAllText(Path.Combine(destino, "ma-hooks.dll")));
    Assert.Equal("nativo", File.ReadAllText(Path.Combine(destino, "runtimes", "win", "nativo.dll")));
  }

  /// <summary>
  /// O arquivo aberto por um processo no ar e posto de lado e o novo entra no lugar. Quem ja
  /// tinha o arquivo aberto continua lendo o conteudo antigo.
  /// </summary>
  [Fact]
  public void ArquivoEmUso_EPostoDeLadoEONovoEntra()
  {
    var staging = NovaPasta();
    var destino = NovaPasta();
    Escreve(staging, "ma-hooks.dll", "novo");
    var emUso = Escreve(destino, "ma-hooks.dll", "antigo");

    using (var aberto = new FileStream(emUso, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
    {
      var postosDeLado = PublishedFilesInstaller.Install(staging, destino);

      Assert.Equal(1, postosDeLado);
      Assert.Equal("novo", File.ReadAllText(emUso));
      Assert.Equal("antigo", new StreamReader(aberto).ReadToEnd());
    }

    Assert.Single(Directory.GetFiles(destino, "*" + PublishedFilesInstaller.SetAsideMarker + "*"));
  }

  /// <summary>Dependencia que nao mudou nao e tocada: ela tambem esta carregada pela ponte, e
  /// po-la de lado a cada publish so acumularia arquivo.</summary>
  [Fact]
  public void ArquivoIgual_NaoETocado()
  {
    var staging = NovaPasta();
    var destino = NovaPasta();
    Escreve(staging, "dependencia.dll", "igual");
    var existente = Escreve(destino, "dependencia.dll", "igual");

    using var aberto = new FileStream(existente, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

    Assert.Equal(0, PublishedFilesInstaller.Install(staging, destino));
    Assert.Empty(Directory.GetFiles(destino, "*" + PublishedFilesInstaller.SetAsideMarker + "*"));
  }

  [Fact]
  public void InstalacaoSeguinte_ApagaOQueFoiPostoDeLado()
  {
    var staging = NovaPasta();
    var destino = NovaPasta();
    Escreve(staging, "ma-hooks.dll", "novo");
    Escreve(destino, "ma-hooks.dll" + PublishedFilesInstaller.SetAsideMarker + "abc", "resto");

    PublishedFilesInstaller.Install(staging, destino);

    Assert.Empty(Directory.GetFiles(destino, "*" + PublishedFilesInstaller.SetAsideMarker + "*"));
  }
}
