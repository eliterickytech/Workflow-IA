using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Confere a query proposta ANTES de o script chegar ao usuario (RIC-229).
///
/// A diferenca entre pedir um script a este modulo e pedir a uma LLM avulsa e
/// exatamente esta: aqui alguem roda a query primeiro. Um script que nunca foi
/// executado e uma hipotese bem formatada.
///
/// <para><b>Leitura</b> executa a query real, com teto de 10 registros e de tempo. O
/// teto e da CONFERENCIA, nao da entrega: o script entregue nao carrega esse limite,
/// porque extrair tudo e o proposito.</para>
///
/// <para><b>Escrita</b> executa SOMENTE o seletor, como contagem mais amostra. Nao ha
/// dry-run nativo de <c>updateMany</c> no MongoDB, e rodar o update para "testar"
/// seria escrever. O que o seletor responde — quantos documentos isso pega — e
/// justamente onde update quebra, e o unico numero capaz de revelar um filtro errado
/// antes de ele ser aplicado.</para>
///
/// Consequencia de desenho: a validacao usa apenas
/// <c>IProductDatabaseReadService</c>, que nao tem metodo de escrita. A garantia de que
/// o modulo nao grava continua estrutural, e nao uma promessa no prompt.
/// </summary>
public interface IScriptValidationService
{
  Task<QueryValidationResult> ValidateAsync(
    QueryValidationRequest request,
    CancellationToken ct = default);
}
