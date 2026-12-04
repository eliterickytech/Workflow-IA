using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Resultado da descoberta de caminho de UMA ferramenta (CLI ou runtime).</summary>
/// <param name="Tool">Chave da ferramenta (ex.: <c>copilot</c>, <c>node</c>, <c>dotnet</c>).</param>
/// <param name="Path">Caminho absoluto lancavel encontrado, ou null quando nao achou.</param>
/// <param name="Found">True quando um caminho lancavel foi resolvido.</param>
public sealed record ToolPathDiscovery(string Tool, string? Path, bool Found);
