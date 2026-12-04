using System.Text.Json;
using Microsoft.Extensions.AI;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

/// <summary>
/// <see cref="AIFunction"/> que expoe o JSON Schema NATIVO de uma tool MCP (anunciado
/// pelo servidor no `tools/list`) para o modelo ver os parametros tipados, em vez de um
/// unico argumento opaco. A invocacao e delegada de volta ao provider, que a roteia pelo
/// <c>IMCPClient</c> — preservando politica (allowWrite/allowedServers/allowedTools),
/// autenticacao por usuario e telemetria <c>MCPToolResult</c> intactas.
/// </summary>
internal sealed class NativeMcpAIFunction : AIFunction
{
  private readonly string _name;
  private readonly string _description;
  private readonly JsonElement _schema;
  private readonly Func<AIFunctionArguments, CancellationToken, ValueTask<object?>> _invoke;

  public NativeMcpAIFunction(
    string name,
    string description,
    JsonElement schema,
    Func<AIFunctionArguments, CancellationToken, ValueTask<object?>> invoke)
  {
    _name = name;
    _description = description;
    _schema = schema;
    _invoke = invoke;
  }

  public override string Name => _name;

  public override string Description => _description;

  public override JsonElement JsonSchema => _schema;

  protected override ValueTask<object?> InvokeCoreAsync(
    AIFunctionArguments arguments,
    CancellationToken cancellationToken)
    => _invoke(arguments, cancellationToken);
}
