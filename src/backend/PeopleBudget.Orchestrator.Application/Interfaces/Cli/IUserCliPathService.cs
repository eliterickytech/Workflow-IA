using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Leitura e escrita dos caminhos de ferramentas de UM usuario, roteando cada chave para a
/// sua residencia: CLIs de LLM em <c>projects[].llmProviders[].resolvedPath</c>, ferramentas
/// de ambiente em <c>resolvedToolPaths</c>. Concentra tambem a VALIDACAO do binario
/// (<see cref="CliToolCatalog"/>) e a leitura atual da base pelo resolvedor, para que
/// nenhum handler precise repetir essas tres coisas.
/// </summary>
public interface IUserCliPathService
{
  /// <summary>Caminhos cadastrados do usuario, ja unificados nas duas residencias.</summary>
  Task<IReadOnlyList<ToolPathItemDto>> GetAsync(Guid userId, CancellationToken ct = default, Guid? projectId = null);

  /// <summary>Substitui os caminhos do usuario pelos informados. Chaves com valor vazio
  /// limpam o cadastro daquela ferramenta. Lanca quando um caminho de CLI de LLM aponta para
  /// um binario fora da lista aceita.</summary>
  Task<IReadOnlyList<ToolPathItemDto>> SaveAsync(
    Guid userId, IReadOnlyDictionary<string, string?> paths, CancellationToken ct = default);
}
