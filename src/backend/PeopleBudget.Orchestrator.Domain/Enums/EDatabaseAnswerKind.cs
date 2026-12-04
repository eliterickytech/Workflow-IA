namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// A rota que o modo `Base de dados` do Pergunte para IA seguiu (RIC-229).
///
/// O modo nasceu com uma saida so — uma intencao de consulta — e tratava qualquer
/// outra coisa como falha. Isso servia bem a pergunta de dado, onde o numero precisa
/// ser inquestionavel, e servia mal a tudo mais: pedir um script de atualizacao ou uma
/// extracao caia no fallback "nao consegui identificar qual consulta responde".
///
/// A distincao existe porque as rotas tem naturezas diferentes de garantia. Em
/// <see cref="Query"/> o numero nasce no backend e a LLM nunca o toca. Em
/// <see cref="Script"/> e <see cref="Extraction"/> a saida e TEXTO — nao ha numero a
/// proteger, e o que importa e o script ter sido validado antes de sair.
///
/// Resposta sem tipo declarado vale <see cref="Query"/>: prompt antigo e saida
/// truncada continuam caindo no caminho conhecido.
/// </summary>
public enum EDatabaseAnswerKind
{
  /// <summary>Pergunta de dado. O modelo traduz, o backend executa, o numero nasce
  /// no codigo. Comportamento original do modo.</summary>
  Query = 0,

  /// <summary>Pedido de instrucao de alteracao. O modulo ENTREGA o script `mongosh`;
  /// quem executa e o usuario, fora da ferramenta.</summary>
  Script = 1,

  /// <summary>Pedido de extracao ou relatorio. Mesma entrega do
  /// <see cref="Script"/>, com as memorias do projeto como insumo adicional.</summary>
  Extraction = 2
}
