using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Servidor da chamada nativa em andamento, no escopo da requisicao. O host o preenche antes de
/// despachar e o conjunto de tools que depende dele (o de banco por ambiente) le daqui, sem que o
/// contrato de <see cref="INativeMcpToolSet"/> mude para todos os outros conjuntos.
/// </summary>
public sealed class NativeMcpInvocationContext
{
  private readonly AsyncLocal<NativeMcpServerContext?> _server = new();
  /// <summary>Servidor da chamada; nulo quando ela nao veio por um servidor do catalogo.</summary>
  public NativeMcpServerContext? Server { get => _server.Value; set => _server.Value = value; }
}
