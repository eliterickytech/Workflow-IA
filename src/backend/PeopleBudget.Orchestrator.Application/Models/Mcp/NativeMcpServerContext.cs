namespace PeopleBudget.Orchestrator.Application.Models.Mcp;

/// <summary>
/// Servidor do catalogo pelo qual uma tool nativa foi chamada. Varios servidores podem servir as
/// mesmas tools em processo — o proprio do orquestrador e os de banco por ambiente
/// (<c>mongodb-dev</c>, <c>mongodb-prod</c>) — e e o servidor chamado que diz a qual projeto e a
/// qual ambiente a chamada se refere.
/// </summary>
/// <param name="Name">Nome do servidor no catalogo.</param>
/// <param name="ProjectId">Projeto efetivo da chamada, ou o do cadastro quando nao informado.</param>
/// <param name="Environment">Variaveis do cadastro do servidor (sem segredo).</param>
/// <param name="ConnectorKey">Implementacao C# selecionada; nulo para ferramentas proprias.</param>
/// <param name="CallerUserId">Dono autenticado da invocacao, inclusive em jobs sem HTTP.</param>
public sealed record NativeMcpServerContext(
  string Name,
  Guid? ProjectId,
  IReadOnlyDictionary<string, string> Environment,
  string? ConnectorKey = null,
  Guid? CallerUserId = null)
{
  /// <summary>Valor de uma variavel do cadastro, ou nulo.</summary>
  public string? Variable(string name)
    => Environment.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
}
