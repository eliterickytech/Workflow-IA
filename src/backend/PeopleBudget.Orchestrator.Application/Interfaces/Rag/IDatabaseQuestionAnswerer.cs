using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Responde perguntas de negocio sobre a base do produto (modo `Base de dados` do
/// Pergunte para IA).
///
/// Duas rotas, com garantias diferentes (RIC-229):
///
/// <para><b>Rota de dado</b> (<see cref="EDatabaseAnswerKind.Query"/>): a LLM NAO
/// executa a consulta e NAO produz o numero. Ela traduz a pergunta em uma intencao; o
/// backend valida, executa e formata. O motivo e estrutural — <c>IPromptCompletion</c>
/// e geracao one-shot e o canal CLI nao recebe configuracao de MCP, entao a LLM desta
/// tela nao tem como chamar ferramenta. Fazer o numero nascer no codigo resolve isso
/// e, de quebra, torna "nunca inventar numero" impossivel de violar em vez de ser so
/// uma instrucao no prompt.</para>
///
/// <para><b>Rota de script</b> (<see cref="EDatabaseAnswerKind.Script"/> e
/// <see cref="EDatabaseAnswerKind.Extraction"/>): a saida e TEXTO — um script
/// `mongosh` para o usuario rodar no Studio 3T. Nao ha numero a proteger, entao a
/// garantia muda de lugar: o script e VALIDADO antes de sair (a query roda com teto de
/// 10 registros e 2 minutos) e sai com dry-run obrigatorio. O modulo entrega; quem
/// executa e o usuario.</para>
///
/// O que NAO muda entre as rotas: o modulo nunca escreve. Validar uma escrita e
/// executar apenas o seletor, o que continua sendo leitura — por isso
/// <c>IProductDatabaseReadService</c> segue sem nenhum metodo de escrita.
/// </summary>
public interface IDatabaseQuestionAnswerer
{
  Task<DatabaseAnswer> AnswerAsync(string question, CancellationToken ct = default);
}
