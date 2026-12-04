namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Forma esperada do valor de um campo estruturado emitido pelo agente.
///
/// O envelope de transicao normaliza TODO valor para lista de strings, para que
/// igualdade e continencia sejam avaliadas pelo mesmo caminho. O tipo aqui nao
/// muda esse armazenamento: ele existe para instruir o agente no prompt e para
/// validar o que voltou.
/// </summary>
public enum EAgentFieldType
{
  /// <summary>Valor unico. Chega como lista de um elemento.</summary>
  Text = 0,

  /// <summary>Multiplos valores. O caso canonico e
  /// <c>scope: ["backend", "frontend"]</c>.</summary>
  List = 1
}
