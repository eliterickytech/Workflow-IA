namespace PeopleBudget.Orchestrator.RAG.Configuration;

/// <summary>
/// Parametros do indexador de documentacao. Secao <c>DocumentationKnowledge</c>.
/// </summary>
public class RagChunkingSettings
{
  public const string SectionName = "DocumentationKnowledge";

  /// <summary>Limite optativo por arquivo; zero indexa o documento completo em chunks.</summary>
  public int MaxFileChars { get; set; }
  public int MaxChunkChars { get; set; } = 3200;
  public int MaxSummaryChars { get; set; } = 1400;

  public int MinChunkChars { get; set; } = 40;

  /// <summary>
  /// Piso util de um chunk, em caracteres. Abaixo dele o indexador tenta absorver a proxima
  /// secao IRMA do mesmo documento, respeitando o teto de <see cref="MaxChunkChars"/>.
  ///
  /// <para>Nao confundir com <see cref="MinChunkChars"/>, que vale 40 e serve para descartar
  /// resto de texto. Era ele quem governava a juncao, e por isso ela quase nunca acontecia:
  /// uma secao de 201 caracteres ja passa de 40, entao virava um chunk sozinha. Medido em
  /// 10/09/2026, <b>36,6% dos chunks tinham menos de 400 caracteres</b> — titulo mais duas
  /// frases, pouco sinal para casar com uma pergunta.</para>
  ///
  /// <para>Juntar secoes irmas nao mistura assunto: sao subtitulos do MESMO documento, e cada
  /// uma entra no texto com o proprio cabecalho, entao o trecho recuperado continua dizendo de
  /// onde veio. Um "01. VISAO GERAL" de 201 caracteres sozinho responde menos que ele seguido
  /// de "02. EXEMPLO DE UTILIZACAO".</para>
  ///
  /// <para><b>Default 900 — LIGADO, por medicao.</b> E o mesmo valor que num primeiro teste
  /// havia PIORADO a recuperacao. O que mudou nao foi o chunk: foi a busca.</para>
  ///
  /// <para>Com BM25 puro (acervo sem vetor), juntar irmas derrubou o MRR de 0,552 para 0,500.
  /// O motivo era claro: um chunk com "01. VISAO GERAL" mais "02. EXEMPLO" mais "03. TELA"
  /// carrega tres assuntos, e o termo que responde a pergunta vira fracao menor do texto. BM25
  /// pontua por densidade, entao o documento continuava sendo achado e o rank caia.</para>
  ///
  /// <para>Com busca semantica ativa o efeito se inverte, porque o embedding premia CONTEXTO
  /// onde o BM25 premia especificidade — um vetor representa melhor um trecho que contem a
  /// ideia inteira. Medido em 13/09/2026, duas execucoes de cada lado:</para>
  ///
  /// <para>
  /// sem juncao: MRR 0,585 / 0,598, Hit@3 64,5% / 61,3%, Hit@5 83,9% / 83,9%, 9.144 chunks.<br/>
  /// com juncao: MRR 0,652 / 0,635, Hit@3 77,4% / 77,4%, Hit@5 80,6% / 80,6%, 4.911 chunks.
  /// </para>
  ///
  /// <para>MRR medio sobe 8,8% e o Hit@3 sobe 14,5 pontos, identico nas duas execucoes — e e o
  /// Hit@3 que importa, porque e ali que o agente olha. O Hit@5 cede 3,3 pontos, que e UMA
  /// pergunta em 31: ruido, nao sinal. E tudo isso com 46% menos chunks, ou seja, metade dos
  /// embeddings a gerar a cada reindexacao.</para>
  ///
  /// <para><b>Zero desliga a juncao</b> e restaura o corte por secao pura. Faz sentido se a
  /// busca voltar a ser lexical — sem chave de embedding utilizavel, o numero que vale e o do
  /// primeiro teste.</para>
  ///
  /// <para>Ressalva da medicao: os dois lados rodaram com indices de tamanhos diferentes (9.144
  /// contra 4.911 vetores). E o que se quer comparar, mas significa que "menos chunks" e
  /// "chunks maiores" andam juntos e o ganho nao se separa entre os dois.</para>
  /// </summary>
  public int TargetChunkChars { get; set; } = 900;

  public bool EnableDocumentIndexing { get; set; } = true;

  /// <summary>
  /// Tamanho da janela de chunk, em CARACTERES. Com <see cref="ChunkStride"/> menor que este
  /// valor as janelas se sobrepoem: 1600/1300 produz 1-1600, 1301-2900, 2601-4200 e assim por
  /// diante.
  ///
  /// <para>A sobreposicao existe para que uma frase cortada na borda de um chunk apareca
  /// inteira no seguinte — sem ela, o trecho que responde a pergunta pode ficar partido em duas
  /// janelas e nenhuma das duas pontuar bem.</para>
  ///
  /// <para><b>Era 300, o que sao cerca de 75 tokens.</b> A unidade enganava: o numero parecia
  /// estar na faixa recomendada para RAG — 300 a 500 — mas a faixa e em TOKEN, e aqui e
  /// caractere. O indice medido em 10/09/2026 tinha 25.561 chunks para 937 arquivos, 27 por
  /// arquivo, com media de 354 caracteres: pedacos curtos demais para conter uma ideia inteira,
  /// entao a busca acertava o documento e devolvia um trecho que nao respondia.</para>
  ///
  /// <para>1600 caracteres sao cerca de 400 tokens, dentro da faixa recomendada de verdade.
  /// O teto por secao continua em <see cref="MaxChunkChars"/>.</para>
  /// </summary>
  public int ChunkChars { get; set; } = 1600;

  /// <summary>
  /// Avanco entre janelas, em caracteres. Igual a <see cref="ChunkChars"/> desliga a
  /// sobreposicao; menor que ele define o quanto cada janela repete da anterior.
  ///
  /// <para>1300 deixa 300 caracteres de sobreposicao, cerca de 19% da janela — a faixa usual e
  /// 10 a 20%. Antes eram 200 de avanco para 300 de janela: 33% de repeticao, que inflava a
  /// contagem de chunks sem acrescentar conteudo.</para>
  /// </summary>
  public int ChunkStride { get; set; } = 1300;

  /// <summary>
  /// Liga a janela deslizante. Desligado, cada secao vira um chunk unico (comportamento
  /// anterior a RIC-253), limitado por <see cref="MaxChunkChars"/>.
  /// </summary>
  public bool UseSlidingWindow { get; set; } = true;
}
