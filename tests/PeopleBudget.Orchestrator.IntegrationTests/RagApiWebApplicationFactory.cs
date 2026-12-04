using PeopleBudget.Orchestrator.RAG.Api;

namespace PeopleBudget.Orchestrator.IntegrationTests;

/// <summary>
/// Host de teste da API do RAG (RIC-253).
///
/// <para>Os controllers de conhecimento sairam da API do orquestrador quando o RAG virou
/// servico proprio. Subir o host errado nao da erro de compilacao: da 404, que parece rota
/// mal escrita. Esta classe existe para que a escolha do host seja explicita no teste.</para>
/// </summary>
public sealed class RagApiWebApplicationFactory
  : CustomWebApplicationFactory<RagApiAssemblyMarker>;
