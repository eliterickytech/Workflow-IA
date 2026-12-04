namespace PeopleBudget.Orchestrator.RAG.Api;

/// <summary>
/// Ancora de assembly para o host de teste.
///
/// <para>O <c>Program</c> de top-level statements e gerado como <c>internal</c>, entao
/// <c>WebApplicationFactory&lt;Program&gt;</c> nao consegue apontar para ele de fora sem
/// <c>InternalsVisibleTo</c>. Com duas APIs na solucao, o nome <c>Program</c> ainda ficaria
/// ambiguo entre elas. Este marcador publico resolve os dois problemas de uma vez e diz, no
/// nome, para qual host o teste esta subindo.</para>
/// </summary>
public sealed class RagApiAssemblyMarker;
