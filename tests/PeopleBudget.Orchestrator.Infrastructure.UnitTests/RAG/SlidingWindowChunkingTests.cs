using System.Collections;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.RAG.Configuration;
namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Chunking por janela deslizante e os metadados de secao (RIC-253).
///
/// <para>Cada secao vira janelas de <c>ChunkChars</c> avancando de <c>ChunkStride</c>, entao
/// 300/200 produz 0-300, 200-500, 400-700 — com 100 caracteres repetidos entre vizinhas. A
/// sobreposicao existe para que uma frase cortada na borda apareca inteira na janela seguinte;
/// sem ela o trecho que responde a pergunta fica partido em dois chunks e nenhum pontua bem.</para>
///
/// <para>A janela e aplicada DENTRO da secao. Se atravessasse o cabecalho seguinte, o metadado
/// <c>section</c> passaria a mentir em parte dos chunks e a emenda colaria o fim de uma secao no
/// comeco de outra — produzindo um trecho que nao existe no documento.</para>
/// </summary>
public class SlidingWindowChunkingTests
{
  private static readonly Type IndexerType = typeof(FolderDocumentIndexer);

  private static FolderDocumentIndexer NewIndexer(RagChunkingSettings settings)
  {
    var config = Substitute.For<IConfiguration>();
    config["RAG:BasePath"].Returns((string?)null);
    return new FolderDocumentIndexer(
      Substitute.For<IMongoDatabase>(),
      Substitute.For<IDocumentIndexer>(),
      Options.Create(settings),
      config,
      Substitute.For<ILogger<FolderDocumentIndexer>>());
  }

  /// <summary>
  /// Configuracao para os testes da JANELA deslizante, com a juncao de secoes irmas DESLIGADA
  /// (<c>target: 0</c>).
  ///
  /// <para>Sao dois mecanismos independentes: a janela fatia uma secao grande, e a juncao
  /// emenda secoes irmas pequenas. Deixar a juncao no default aqui faria os testes de janela
  /// falharem por causa dela — foi o que aconteceu ao ligar o default em 13/09/2026, com tres
  /// testes acusando "chunk emendou duas secoes". O comportamento estava certo; o teste e que
  /// media dois mecanismos ao mesmo tempo.</para>
  ///
  /// <para>A juncao tem cobertura propria em <c>Juncao_*</c> e o default em
  /// <c>Default_JuncaoDeSecoesIrmasEstaLigada</c>.</para>
  /// </summary>
  private static RagChunkingSettings Settings(
    int chunk = 300, int stride = 200, bool sliding = true, int min = 40, int target = 0)
    => new()
    {
      ChunkChars = chunk,
      ChunkStride = stride,
      UseSlidingWindow = sliding,
      MinChunkChars = min,
      TargetChunkChars = target
    };

  private static List<(string Content, Dictionary<string, string> Metadata)> BuildChunks(
    FolderDocumentIndexer indexer, string relativePath, string content)
  {
    var source = new RAGFolderSource { Path = "data/workflowai/out", Category = "activity-outputs" };
    var raw = (IEnumerable)IndexerType.GetMethod("BuildChunks", BindingFlags.NonPublic | BindingFlags.Instance)!
      .Invoke(indexer, [relativePath, source, content, "HASH"])!;

    var list = new List<(string, Dictionary<string, string>)>();
    foreach (var item in raw)
      list.Add(((string, Dictionary<string, string>))item!);
    return list;
  }

  private static string Texto(int tamanho, char letra = 'a')
    => new string(letra, tamanho);

  [Fact]
  public void SecaoMenorQueAJanela_ViraUmChunkSo()
  {
    var indexer = NewIndexer(Settings());
    var corpo = "# Doc\n\n## 1. Resumo Tecnico\n\n" + Texto(120);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    Assert.Single(chunks);
    Assert.Equal("0", chunks[0].Metadata["charStart"]);
  }

  /// <summary>
  /// 700 caracteres, janela 300, passo 200. A janela que comeca em 400 ja alcanca o fim do
  /// texto, entao nao se emite outra em 600: seria um sufixo inteiramente contido na anterior,
  /// custando um embedding e uma linha no indice para nao acrescentar nada.
  /// </summary>
  [Fact]
  public void SecaoMaiorQueAJanela_ProduzJanelasComPassoDeStride()
  {
    var indexer = NewIndexer(Settings(chunk: 300, stride: 200));
    var corpo = "# Doc\n\n## 1. Resumo Tecnico\n\n" + Texto(700);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    var inicios = chunks.Select(c => int.Parse(c.Metadata["charStart"])).ToList();

    Assert.Equal([0, 200, 400], inicios);
  }

  [Fact]
  public void JanelasVizinhas_CompartilhamOTrechoDaBorda()
  {
    var indexer = NewIndexer(Settings(chunk: 300, stride: 200));
    var letras = string.Concat(Enumerable.Range(0, 700).Select(i => (char)('a' + i % 26)));
    var corpo = "# Doc\n\n## 1. Resumo Tecnico\n\n" + letras;

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    var primeiro = chunks[0].Content;
    var segundo = chunks[1].Content;
    var sobreposicao = letras.Substring(200, 100);

    Assert.Contains(sobreposicao, primeiro, StringComparison.Ordinal);
    Assert.Contains(sobreposicao, segundo, StringComparison.Ordinal);
  }

  [Fact]
  public void JanelaDesligada_MantemASecaoInteiraNumChunk()
  {
    var indexer = NewIndexer(Settings(sliding: false));
    var corpo = "# Doc\n\n## 1. Resumo Tecnico\n\n" + Texto(700);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    Assert.Single(chunks);
  }

  [Fact]
  public void AJanelaNaoAtravessaAFronteiraDaSecao()
  {
    var indexer = NewIndexer(Settings(chunk: 300, stride: 200));
    var corpo =
      "# Doc\n\n"
      + "## 3. Projetos e Camadas Impactadas\n\n" + Texto(250, 'x') + "\n\n"
      + "### Fora de Escopo\n\n" + Texto(250, 'y');

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    foreach (var chunk in chunks)
    {
      var temX = chunk.Content.Contains('x');
      var temY = chunk.Content.Contains('y');
      Assert.False(temX && temY, "chunk emendou duas secoes: " + chunk.Metadata["section"]);
    }
  }

  [Fact]
  public void CadaChunkCarregaASecaoQueOOriginou()
  {
    var indexer = NewIndexer(Settings(chunk: 300, stride: 200));
    var corpo =
      "# Refinamento Tecnico\n\n"
      + "## 1. Resumo Tecnico\n\n" + Texto(500, 'x') + "\n\n"
      + "## 8. Cenarios BDD\n\n" + Texto(500, 'y');

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/refinamento-tecnico.md", corpo);

    var resumo = chunks.Where(c => c.Metadata["section"] == "1. Resumo Tecnico").ToList();
    var bdd = chunks.Where(c => c.Metadata["section"] == "8. Cenarios BDD").ToList();

    Assert.True(resumo.Count > 1, "a secao de 500 chars deveria render mais de uma janela");
    Assert.True(bdd.Count > 1);
    Assert.All(resumo, c => Assert.Contains('x', c.Content));
    Assert.All(bdd, c => Assert.Contains('y', c.Content));
  }

  /// <summary>
  /// O <c># Spec</c> nao aparece no caminho porque vira o TITULO do documento (o SplitHeader o
  /// retira do corpo antes do fatiamento) e ja e gravado no metadado <c>title</c>.
  /// </summary>
  [Fact]
  public void SubsecaoDeNivelTres_ViraSecaoPropriaComHierarquia()
  {
    var indexer = NewIndexer(Settings());
    var corpo =
      "# Spec\n\n"
      + "## 2. Escopo\n\n" + Texto(60, 'x') + "\n\n"
      + "### Fora de Escopo\n\n" + Texto(60, 'y');

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    var fora = Assert.Single(chunks, c => c.Metadata["section"] == "Fora de Escopo");
    Assert.Equal("3", fora.Metadata["sectionLevel"]);
    Assert.Equal("2. Escopo > Fora de Escopo", fora.Metadata["sectionPath"]);
  }

  [Fact]
  public void ProjectIdEEscoposSeguemNoMetadado()
  {
    var indexer = NewIndexer(Settings());
    var corpo = "# Doc\n\n## 1. Resumo Tecnico\n\n" + Texto(120);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    var metadata = chunks[0].Metadata;
    Assert.True(metadata.ContainsKey("projectId"));
    Assert.True(metadata.ContainsKey("projectScope"));
    Assert.True(metadata.ContainsKey("moduleScope"));
    Assert.Equal("filesystem-docs", metadata["indexer"]);
  }

  [Fact]
  public void StrideZero_NaoEntraEmLacoInfinito()
  {
    var indexer = NewIndexer(Settings(chunk: 300, stride: 0));
    var corpo = "# Doc\n\n## 1. Resumo Tecnico\n\n" + Texto(900);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    Assert.Equal(3, chunks.Count);
    Assert.Equal([0, 300, 600], chunks.Select(c => int.Parse(c.Metadata["charStart"])).ToList());
  }

  /// <summary>
  /// O DEFAULT, nao o mecanismo. Os demais testes passam janela e passo explicitos, entao
  /// provavam que a janela deslizante funciona sem nunca olhar o valor que a producao usa - e o
  /// valor estava errado por uma troca de unidade: 300 CARACTERES onde a faixa recomendada para
  /// RAG (300 a 500) e em TOKEN.
  ///
  /// <para>O indice medido em 10/09/2026 tinha 25.561 chunks para 937 arquivos, media de 354
  /// caracteres. Pedaco curto demais para conter uma ideia: a busca acertava o documento e
  /// devolvia um trecho que nao respondia.</para>
  ///
  /// <para>Este teste existe para que voltar a um numero pequeno seja uma decisao, nao um
  /// descuido. Se o valor mudar de proposito, mude aqui tambem — e registre o porque.</para>
  /// </summary>
  [Fact]
  public void Default_JanelaEstaNaFaixaDeTokensRecomendada()
  {
    var padrao = new RagChunkingSettings();

    Assert.Equal(1600, padrao.ChunkChars);
    Assert.Equal(1300, padrao.ChunkStride);

    var tokensAproximados = padrao.ChunkChars / 4;
    Assert.InRange(tokensAproximados, 300, 500);
  }

  /// <summary>A sobreposicao precisa existir e ser modesta: sem ela a frase da borda se perde;
  /// exagerada, infla a contagem de chunks sem acrescentar conteudo. 10 a 20% e a faixa usual —
  /// o valor anterior repetia 33%.</summary>
  [Fact]
  public void Default_SobreposicaoEntre10E20PorCento()
  {
    var padrao = new RagChunkingSettings();
    var sobreposicao = padrao.ChunkChars - padrao.ChunkStride;

    Assert.True(sobreposicao > 0, "sem sobreposicao a frase cortada na borda se perde");
    var percentual = 100.0 * sobreposicao / padrao.ChunkChars;
    Assert.InRange(percentual, 10.0, 20.0);
  }

  /// <summary>
  /// A juncao de secoes irmas fica LIGADA, e o numero tem historia: o mesmo 900 havia piorado a
  /// recuperacao quando o acervo nao tinha vetor (MRR 0,552 para 0,500, porque BM25 pontua por
  /// densidade e o termo relevante se dilui). Com busca semantica o efeito inverte — o embedding
  /// premia contexto — e medido em 13/09/2026 o MRR medio subiu 8,8% e o Hit@3 subiu 14,5
  /// pontos, com 46% menos chunks.
  ///
  /// <para>Este teste existe porque o valor certo depende de COMO a busca roda. Se alguem
  /// desligar (0), que seja decisao consciente de quem sabe que a busca voltou a ser lexical —
  /// nao um ajuste solto.</para>
  /// </summary>
  [Fact]
  public void Default_JuncaoDeSecoesIrmasEstaLigada()
  {
    var padrao = new RagChunkingSettings();

    Assert.Equal(900, padrao.TargetChunkChars);
    Assert.True(
      padrao.TargetChunkChars > padrao.MinChunkChars,
      "o piso util precisa ser maior que o descarte de resto, senao a juncao nunca acontece");
    Assert.True(
      padrao.TargetChunkChars < padrao.MaxChunkChars,
      "o piso util nao pode passar do teto por secao");
  }

  /// <summary>
  /// Com a juncao ligada, secoes irmas PEQUENAS entram num chunk so — e cada uma leva o proprio
  /// cabecalho, para o trecho recuperado continuar dizendo de onde cada parte veio.
  /// </summary>
  [Fact]
  public void Juncao_SecoesIrmasPequenas_EntramNoMesmoChunkComSeusTitulos()
  {
    var indexer = NewIndexer(Settings(sliding: false, target: 900));
    var corpo = "# Doc\n\n## 01. VISAO GERAL\n\n" + Texto(150)
              + "\n\n## 02. EXEMPLO\n\n" + Texto(150)
              + "\n\n## 03. TELA\n\n" + Texto(150);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    Assert.Single(chunks);
    Assert.Contains("02. EXEMPLO", chunks[0].Content);
    Assert.Contains("03. TELA", chunks[0].Content);
  }

  /// <summary>Secao que ja passa do piso nao absorve a vizinha: a juncao existe para dar corpo a
  /// secao curta, nao para colar tudo que couber no teto.</summary>
  [Fact]
  public void Juncao_SecaoQueJaTemCorpo_NaoAbsorveAVizinha()
  {
    var indexer = NewIndexer(Settings(sliding: false, target: 900));
    var corpo = "# Doc\n\n## 1. Resumo\n\n" + Texto(1000)
              + "\n\n## 2. Escopo\n\n" + Texto(1000);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    Assert.Equal(2, chunks.Count);
  }

  /// <summary>Desligada (0), volta ao corte por secao pura — o caminho para quando a busca e
  /// lexical, onde a juncao PIOROU a recuperacao.</summary>
  [Fact]
  public void Juncao_Desligada_MantemUmaSecaoPorChunk()
  {
    var indexer = NewIndexer(Settings(sliding: false, target: 0));
    var corpo = "# Doc\n\n## 01. VISAO GERAL\n\n" + Texto(150)
              + "\n\n## 02. EXEMPLO\n\n" + Texto(150);

    var chunks = BuildChunks(indexer, "data/workflowai/out/RIC-1/spec.md", corpo);

    Assert.Equal(2, chunks.Count);
  }
}