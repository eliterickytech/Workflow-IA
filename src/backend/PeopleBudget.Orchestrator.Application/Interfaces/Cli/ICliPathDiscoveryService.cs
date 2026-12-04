using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Descobre o caminho absoluto lancavel de cada ferramenta de CLI/runtime nesta maquina,
/// executando <c>where &lt;binario&gt;</c> e filtrando o candidato lancavel (no Windows, ignora
/// o script homonimo sem extensao e o <c>.ps1</c>, preferindo <c>.exe &gt; .cmd &gt; .bat</c>). A lista
/// de ferramentas vem do catalogo <c>prerequisites</c>. Nao persiste nada (RIC-156).
/// </summary>
public interface ICliPathDiscoveryService
{
  Task<IReadOnlyList<ToolPathDiscovery>> DiscoverAsync(CancellationToken ct = default);
}
