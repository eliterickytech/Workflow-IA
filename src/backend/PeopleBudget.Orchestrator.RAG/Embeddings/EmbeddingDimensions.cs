namespace PeopleBudget.Orchestrator.RAG.Embeddings;

/// <summary>
/// Dimensao dos vetores em uso, resolvida em um unico lugar.
///
/// <para>Antes esta era uma constante publica dentro do proprio servico de embedding,
/// alcancada pelos demais pontos atraves do nome do provedor. Isso amarrava a dimensao ao
/// provedor: trocar de modelo exigia recompilar, e duas implementacoes de
/// <c>IRagEmbeddingGenerator</c> com dimensoes diferentes nao podiam coexistir — justamente o
/// cenario de comparar um modelo local com o remoto.</para>
///
/// <para>O valor precisa bater com o <c>numDimensions</c> do <c>vector_index</c> no Atlas.
/// Mudar aqui sem recriar o indice faz toda consulta vetorial falhar em silencio, porque a
/// dimensao do vetor de consulta deixa de casar com a do indice.</para>
/// </summary>
public static class EmbeddingDimensions
{
  /// <summary>
  /// 1024 — a dimensao do <c>vector_index</c> vigente no Atlas.
  ///
  /// <para>Hoje quem a serve e <c>text-embedding-3-large</c> truncado: a familia 3-* e
  /// treinada com Matryoshka, entao cortar de 3072 para 1024 preserva a qualidade e nao e um
  /// corte cego. O numero foi escolhido para casar com o nativo do
  /// <c>Qwen3-Embedding-0.6B</c>, o modelo local previsto em <c>docs/rag-map.md</c>.</para>
  ///
  /// <para><b>Casar a dimensao poupa recriar o indice; nao poupa reindexar.</b> Espacos
  /// vetoriais de modelos diferentes nao sao intercambiaveis: o vetor que um modelo produz
  /// para um texto nao fica proximo do que outro modelo produz para o MESMO texto, porque
  /// cada espaco e aprendido de forma independente. Trocar o motor obriga a regerar todos os
  /// embeddings do corpus, e nao pode haver mistura — metade de um modelo e metade de outro
  /// no mesmo indice transforma o score em ruido. O que a dimensao igual evita e recriar o
  /// <c>vector_index</c>, cujo <c>numDimensions</c> e imutavel; essa e a parte irreversivel,
  /// nao a demorada.</para>
  ///
  /// <para>Matryoshka tambem vale para baixo: da para truncar para 512 ou 256 com perda
  /// pequena. Reduzir exige recriar o indice do Atlas.</para>
  /// </summary>
  public const int Default = 1024;
}
