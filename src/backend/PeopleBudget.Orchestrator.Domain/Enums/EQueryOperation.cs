namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Operacoes que o modo `Base de dados` aceita propor (RIC-229).
///
/// E uma ALLOWLIST, nao uma lista de sugestoes: operacao que nao esteja aqui e
/// recusada antes de abrir conexao. A escolha por allowlist em vez de bloquear
/// "delete" pelo nome e deliberada — `deleteMany` e obvio, mas `drop`,
/// `renameCollection`, `$out` e `$merge` tambem gravam ou destroem, e passariam
/// despercebidos numa lista de proibicoes.
///
/// <para><b>Por que proibir exclusao custa quase nada neste produto.</b> `Active` e
/// soft delete herdado por toda entidade: desativar registro ja e um
/// <see cref="Update"/>. O caminho legitimo continua aberto; o que fica fechado e o
/// caminho errado.</para>
///
/// <para><b>Insert e update entram, mas o modulo nao escreve.</b> Eles descrevem o que
/// o SCRIPT pode conter — o script quem executa e o usuario, no Studio 3T. Do lado do
/// backend, validar uma escrita e executar apenas o seletor, o que continua sendo
/// leitura.</para>
/// </summary>
public enum EQueryOperation
{
  /// <summary>Leitura de documentos.</summary>
  Find = 0,

  /// <summary>Contagem de documentos.</summary>
  Count = 1,

  /// <summary>Pipeline de agregacao, sob allowlist propria de estagios.</summary>
  Aggregate = 2,

  /// <summary>Insercao — permitida no script (inclusive para o snapshot de backup),
  /// nunca executada pelo modulo.</summary>
  Insert = 3,

  /// <summary>Atualizacao — permitida no script, nunca executada pelo modulo. Inclui
  /// a desativacao por `Active`, que e como o produto exclui.</summary>
  Update = 4
}
