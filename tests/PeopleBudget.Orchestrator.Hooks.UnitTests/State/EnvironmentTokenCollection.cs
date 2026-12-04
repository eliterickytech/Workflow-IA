namespace PeopleBudget.Orchestrator.Hooks.UnitTests.State;

/// <summary>
/// Colecao das classes que escrevem na variavel de ambiente do Bearer.
///
/// <para>O xUnit roda classes de teste em PARALELO por padrao, e variavel de ambiente e estado
/// GLOBAL do processo — nao ha uma copia por classe. Tres classes mexem na mesma variavel
/// (<c>TelemetryCircuitBreakerTests</c>, <c>BearerFromEnvironmentTests</c> e
/// <c>FileUserSessionReaderTests</c>): enquanto uma delas registra seus eventos, lendo o token
/// a cada envio, outra zera a variavel no meio do caminho.</para>
///
/// <para>Aconteceu de verdade, e o sintoma enganava:
/// <c>TelemetryCircuitBreakerTests.RespostaDeErro_NaoDesligaATelemetria</c> esperava 5 envios e
/// recebia 4. Um numero quase certo aponta para corrida de rede ou disjuntor meio aberto — e o
/// envio e sincrono e o disjuntor e por instancia, entao nao era nem um nem outro. O quinto
/// envio simplesmente encontrou a variavel vazia e desistiu antes de tocar o handler.</para>
///
/// <para>A falha aparecia cerca de uma vez a cada nove execucoes da suite completa e NUNCA com o
/// projeto rodando sozinho, porque isolar o projeto reduz a concorrencia e esconde o defeito.
/// Custou 18 tentativas de reproducao por forca bruta, todas inuteis; quem a capturou foi o
/// registro <c>.trx</c> ligado por padrao em <c>tests/Directory.Build.props</c>.</para>
///
/// <para>Classes na MESMA colecao nunca rodam em paralelo entre si, o que basta aqui. Toda
/// classe nova que escrever em variavel de ambiente precisa entrar nesta colecao.</para>
/// </summary>
[CollectionDefinition(EnvironmentTokenCollection.Name, DisableParallelization = true)]
public sealed class EnvironmentTokenCollection
{
  public const string Name = "environment-token";
}
