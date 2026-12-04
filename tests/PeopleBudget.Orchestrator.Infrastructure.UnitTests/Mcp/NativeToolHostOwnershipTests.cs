using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// Reconhecimento do servidor MCP que E o proprio orquestrador.
///
/// <para>O criterio e um marcador no <c>command</c> do registro, e nao o nome: o admin pode
/// renomear o servidor na tela de MCP, e o nome deixaria de casar sem ninguem perceber — as
/// tools proprias sairiam do caminho em processo e desceriam para o transporte de terceiros,
/// falhando com "has no command configured".</para>
///
/// <para>O marcador deixou de ser o caminho de um executavel. Amarrar a identidade do servidor
/// proprio ao <c>pb-mcp.exe</c> significava que um binario velho ou nao publicado tirava as
/// tools do ar — foi o que custou dias na RIC-180. O marcador antigo (<c>{PB_MCP}</c>) foi
/// retirado junto com o executavel: nenhum registro do catalogo nem o seed usam mais.</para>
/// </summary>
public class NativeToolHostOwnershipTests
{
  private static NativeOrchestratorMcpToolHost Host()
    => new([]);

  [Theory]
  [InlineData("{ORCHESTRATOR_NATIVE}")]
  [InlineData("{ORCHESTRATOR_NATIVE}:azure-devops")]
  public void ReconheceOServidorProprioPeloMarcador(string command)
  {
    Assert.True(Host().Owns(command));
  }

  [Theory]
  [InlineData("{PB_MCP}")]
  [InlineData("cmd /c {ORCHESTRATOR_NATIVE}")]
  [InlineData("npx -y @azure-devops/mcp totvstfs")]
  [InlineData("npx -y @drawio/mcp")]
  [InlineData("uvx markitdown-mcp")]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void NaoReconheceServidorDeTerceiro(string? command)
  {
    Assert.False(Host().Owns(command));
  }

  /// <summary>
  /// O nome NAO decide. Um servidor de terceiro batizado de "pb-mcp" na tela continua
  /// terceiro — e o proprio, renomeado, continua proprio pelo marcador.
  /// </summary>
  [Fact]
  public void ONomeNaoInterfereNoReconhecimento()
  {
    Assert.False(Host().Owns("npx -y algum-mcp-de-terceiro"));
    Assert.True(Host().Owns(INativeMcpToolHost.NativeMarker));
  }
}
