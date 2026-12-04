[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace PeopleBudget.Orchestrator.IntegrationTests;

[CollectionDefinition("Integration")]
public class IntegrationTestCollection : ICollectionFixture<CustomWebApplicationFactory>
{
}

/// <summary>
/// Colecao dos testes que sobem a API do RAG.
///
/// <para>Separada da colecao "Integration" porque sao DOIS hosts desde que o RAG virou
/// servico proprio: um teste na colecao errada recebe 404 e parece rota mal escrita, quando o
/// host e que nao tem aquele controller. Colecoes distintas tambem evitam que os dois hosts
/// subam no mesmo mongod efemero e disputem estado.</para>
///
/// <para>Separadas, mas NUNCA em paralelo (o <c>CollectionBehavior</c> do topo do arquivo).
/// O xUnit roda colecoes distintas ao mesmo tempo, e os dois <c>WebApplicationFactory</c>
/// subindo o host no mesmo processo se atropelam: em 23/09/2026 a suite falhou em rodadas
/// seguidas com "The entry point exited without ever building an IHost", cada vez num teste
/// diferente, sempre de uma destas duas colecoes, e todos passavam isolados. Serializar custa
/// segundos numa suite de ~35s; a falha intermitente custava a confianca no numero.</para>
/// </summary>
[CollectionDefinition("RagApi")]
public class RagApiTestCollection : ICollectionFixture<RagApiWebApplicationFactory>
{
}
