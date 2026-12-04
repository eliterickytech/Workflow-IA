namespace PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;

/// <summary>
/// Leitura do arquivo de bootstrap materializado na raiz do repositorio que a API enxerga
/// (RIC-280). So LE: quem escreve e a Sincronizacao do Ambiente, por acao do usuario.
///
/// <para>Porta separada porque a Application nao conhece disco nem a raiz do repositorio
/// (<c>IRepoRootResolver</c> vive na Infrastructure). O servico de bootstrap so precisa
/// responder "o hash do arquivo local e o mesmo do banco?".</para>
/// </summary>
public interface IBootstrapLocalFile
{
  /// <summary>Hash canonico do arquivo em disco, ou nulo quando ele nao existe (ou a raiz
  /// do repositorio nao foi encontrada).</summary>
  Task<string?> ReadContentHashAsync(string fileName, CancellationToken ct = default);
}
