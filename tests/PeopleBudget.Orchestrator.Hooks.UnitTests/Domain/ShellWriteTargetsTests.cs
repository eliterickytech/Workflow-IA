using PeopleBudget.Orchestrator.Hooks.Domain.Shell;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Domain;

/// <summary>
/// Extracao dos alvos de escrita de uma linha de shell (RIC-254). O contrato tem dois
/// lados e os dois importam: escrita precisa ser vista, leitura precisa passar livre.
/// </summary>
public class ShellWriteTargetsTests
{
  private static IReadOnlyList<string> Extract(string command)
    => ShellWriteTargets.Extract(command);

  [Theory]
  [InlineData("cat > src/App.tsx", "src/App.tsx")]
  [InlineData("cat >src/App.tsx", "src/App.tsx")]
  [InlineData("echo oi >> docs/notas.md", "docs/notas.md")]
  [InlineData("printf x > \"src/arquivo com espaco.ts\"", "src/arquivo com espaco.ts")]
  public void Redirecionamento_EhAlvoDeEscrita(string command, string expected)
    => Assert.Equal([expected], Extract(command));

  [Fact]
  public void HeredocParaArquivo_EhAlvoDeEscrita()
    => Assert.Contains("src/App.tsx", Extract("cat > src/App.tsx <<'EOF'"));

  [Theory]
  [InlineData("cat src/App.tsx")]
  [InlineData("grep -rn TODO src/")]
  [InlineData("sed -n '1,5p' src/App.tsx")]
  [InlineData("ls -la")]
  [InlineData("git status")]
  public void Leitura_NaoEhAlvoDeEscrita(string command)
    => Assert.Empty(Extract(command));

  [Theory]
  [InlineData("dotnet build 2>&1")]
  [InlineData("dotnet build > /dev/null")]
  [InlineData("dotnet build 2> /dev/null")]
  public void DescritorEsumidouro_NaoContam(string command)
    => Assert.Empty(Extract(command));

  [Fact]
  public void Tee_EhAlvoDeEscrita()
    => Assert.Equal(["saida.log"], Extract("dotnet build | tee saida.log"));

  [Fact]
  public void TeeAppend_EhAlvoDeEscrita()
    => Assert.Equal(["saida.log"], Extract("dotnet build | tee -a saida.log"));

  [Fact]
  public void Copia_TemDestinoComoAlvo()
    => Assert.Equal(["dst/App.tsx"], Extract("cp src/App.tsx dst/App.tsx"));

  [Fact]
  public void Move_TemDestinoComoAlvo()
    => Assert.Equal(["dst/App.tsx"], Extract("mv src/App.tsx dst/App.tsx"));

  [Fact]
  public void SedInPlace_TemArquivoComoAlvo()
    => Assert.Equal(["src/App.tsx"], Extract("sed -i 's/a/b/' src/App.tsx"));

  [Fact]
  public void SedInPlaceComExpressao_TemArquivoComoAlvo()
    => Assert.Equal(["src/App.tsx"], Extract("sed -i -e 's/a/b/' src/App.tsx"));

  [Fact]
  public void VariosSegmentos_ColetamTodosOsAlvos()
  {
    var targets = Extract("cat > a.txt && echo x >> b.txt");

    Assert.Contains("a.txt", targets);
    Assert.Contains("b.txt", targets);
  }

  [Fact]
  public void MesmoAlvoDuasVezes_NaoDuplica()
    => Assert.Equal(["a.txt"], Extract("echo x > a.txt && echo y >> a.txt"));

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void ComandoVazio_NaoTemAlvo(string? command)
    => Assert.Empty(ShellWriteTargets.Extract(command));
}
