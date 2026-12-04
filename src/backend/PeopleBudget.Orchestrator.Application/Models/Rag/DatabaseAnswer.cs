using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;

namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>
/// Resultado do modo. Quando <see cref="Answered"/> e falso, <see cref="Message"/>
/// traz as perguntas do entrevistador e <see cref="Queries"/> vem vazio — o agente
/// ainda nao tinha certeza de qual colecao e filtro respondem.
/// </summary>
/// <param name="Kind">Rota efetivamente seguida. Default <see cref="EDatabaseAnswerKind.Query"/>
/// para que resposta sem tipo declarado — prompt antigo, saida truncada — caia no
/// caminho conhecido em vez de num estado novo.</param>
/// <param name="Script">Script `mongosh` completo, nas rotas de script. Nulo na rota
/// de dado, onde a saida e o numero e a consulta executada.</param>
/// <param name="Validation">Prova de que o script foi conferido antes de sair, ou o
/// motivo da recusa. Nulo quando nao houve o que validar.</param>
public sealed record DatabaseAnswer(
  bool Answered,
  string Message,
  IReadOnlyList<DatabaseAnswerQuery> Queries,
  int Certainty,
  EDatabaseAnswerKind Kind = EDatabaseAnswerKind.Query,
  string? Script = null,
  QueryValidationResult? Validation = null);

/// <summary>
/// O que a validacao apurou antes de o script ser entregue.
///
/// Existe para o usuario nao receber um script no escuro. Num `update`, o dado que
/// importa nao e "a sintaxe esta certa" — e "quantos documentos esse filtro pega".
/// E ai que update quebra, e e o unico numero que revela um seletor errado antes de
/// ele ser aplicado em producao.
/// </summary>
/// <param name="Operation">Operacao classificada contra a allowlist.</param>
/// <param name="Passed">Falso quando a operacao foi recusada ou a execucao estourou o
/// tempo. Script reprovado nao chega ao usuario.</param>
/// <param name="AffectedCount">Documentos que o filtro alcanca. Em leitura, o que a
/// consulta retornaria; em escrita, o que o seletor pegaria — sem aplicar nada.</param>
/// <param name="Sample">Ate 10 documentos alcancados, para conferencia visual.</param>
/// <param name="ElapsedMs">Tempo da validacao. Perto do teto de 2 minutos com apenas
/// 10 registros, o numero deixa de ser custo e vira diagnostico: falta indice.</param>
/// <param name="RejectionReason">Por que foi recusado, quando foi.</param>
/// <param name="Alternative">Caminho correto quando a recusa tem um. Pedido de
/// exclusao recebe aqui o `update` de `Active` — recusa sem alternativa deixaria o
/// usuario sem saida para uma necessidade legitima.</param>
public sealed record QueryValidationResult(
  EQueryOperation Operation,
  bool Passed,
  long? AffectedCount = null,
  IReadOnlyList<IReadOnlyDictionary<string, string>>? Sample = null,
  int ElapsedMs = 0,
  string? RejectionReason = null,
  string? Alternative = null);

/// <summary>Uma consulta efetivamente executada, para o "Veja a consulta" da tela.</summary>
public sealed record DatabaseAnswerQuery(
  string Database,
  string Collection,
  string Operation,
  string? FilterJson,
  string MongoShell,
  string Outcome,
  string? ProjectionJson = null,
  string? SortJson = null,
  int? Limit = null,
  /// <summary>Mapa coluna -> (valor -> rotulo) aplicado na resposta. Vai junto para o
  /// "Veja a consulta" poder mostrar COMO o numero virou texto: sem isso a tela exibe
  /// `Ready` e a consulta exibe `Status: 1`, e nao ha como ligar um ao outro.</summary>
  IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? Translations = null);
