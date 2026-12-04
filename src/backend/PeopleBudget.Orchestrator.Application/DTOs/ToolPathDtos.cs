namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Estado de descoberta/persistencia do caminho de uma ferramenta, para a UI do gate
/// de configuracao pos-login.</summary>
/// <param name="Tool">Chave da ferramenta (ex.: <c>copilot</c>, <c>node</c>, <c>dotnet</c>).</param>
/// <param name="Path">Caminho absoluto resolvido, ou null quando nao encontrado.</param>
/// <param name="Found">True quando um caminho lancavel foi resolvido.</param>
public sealed record ToolPathItemDto(string Tool, string? Path, bool Found);

/// <summary>Resultado da descoberta/leitura dos caminhos de ferramentas do usuario.</summary>
/// <param name="Items">Um item por ferramenta avaliada, na ordem do catalogo.</param>
/// <param name="Persisted">Quantidade de caminhos efetivamente persistidos no usuario.</param>
public sealed record ToolPathsResultDto(IReadOnlyList<ToolPathItemDto> Items, int Persisted);
