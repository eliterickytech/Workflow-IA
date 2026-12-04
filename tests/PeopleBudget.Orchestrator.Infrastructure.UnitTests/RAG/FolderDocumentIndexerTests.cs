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

// Cobre os ramos de curto-circuito do IndexAsync (via API publica, sem tocar o
// Mongo) e a logica pura de chunking/scope/hash (metodos privados, deterministicos)
// via reflexao. O chunking foi reescrito (M089+): a antiga SplitIntoChunks deu
// lugar ao pipeline SectionByHeadings -> ComposeSectionChunks -> SplitByParagraph/
// SplitByLine, com piso MinChunkChars (secoes pequenas sao fundidas/descartadas).
public class DocumentationKnowledgeIndexerTests
{
  private static readonly Type IndexerType = typeof(FolderDocumentIndexer);

  private readonly IMongoDatabase _database = Substitute.For<IMongoDatabase>();
  private readonly IDocumentIndexer _documentIndexer = Substitute.For<IDocumentIndexer>();
  private readonly ILogger<FolderDocumentIndexer> _logger =
    Substitute.For<ILogger<FolderDocumentIndexer>>();

  private FolderDocumentIndexer NewIndexer(
    RagChunkingSettings? settings = null,
    string? basePath = null)
  {
    var config = Substitute.For<IConfiguration>();
    config["RAG:BasePath"].Returns(basePath);
    return new FolderDocumentIndexer(
      _database, _documentIndexer, Options.Create(settings ?? new RagChunkingSettings()), config, _logger);
  }

  // ==== IndexAsync: curto-circuitos ====

  [Fact]
  public async Task IndexAsync_WhenIndexingDisabled_ReturnsWarningAndZero()
  {
    var settings = new RagChunkingSettings { EnableDocumentIndexing = false };

    var result = await NewIndexer(settings).IndexAsync(new DocumentKnowledgeIndexRequest());

    Assert.Equal(0, result.SourcesIndexed);
    Assert.Contains(result.Warnings, w => w.Contains("disabled", StringComparison.OrdinalIgnoreCase));
  }

  [Fact]
  public async Task IndexAsync_WhenBasePathMissing_ReturnsWarningAndZero()
  {
    var basePath = @"Z:\pasta_inexistente_" + Guid.NewGuid().ToString("N");

    var result = await NewIndexer(basePath: basePath).IndexAsync(new DocumentKnowledgeIndexRequest());

    Assert.Equal(0, result.SourcesIndexed);
    Assert.Contains(result.Warnings, w => w.Contains("base path not found", StringComparison.OrdinalIgnoreCase));
  }

  // ==== SectionByHeadings: fatiamento por titulo ate H3 ====

  [Fact]
  public void SectionByHeadings_SplitsBodyByHeadingsUpToLevelThree()
  {
    var sections = SectionByHeadings("intro\n# H1\naaa\n## H2\nbbb\n### H3\nccc\n#### H4\nddd");

    Assert.Equal(4, sections.Count);
    Assert.Equal(string.Empty, sections[0].Heading);
    Assert.Equal("intro", sections[0].Body);
    Assert.Equal("H1", sections[1].Heading);
    Assert.Equal("H2", sections[2].Heading);
    Assert.Equal(2, sections[2].Level);
    Assert.Equal("H3", sections[3].Heading);
    Assert.Equal(3, sections[3].Level);
    Assert.Contains("H4:", sections[3].Body);
  }

  // ==== SplitByParagraph: quebra por linha em branco, respeitando o teto ====

  [Fact]
  public void SplitByParagraph_FlushesBetweenBlocksWhenOverBudget()
  {
    var chunks = SplitByParagraph("block1\n\nblock2", maxChars: 8);

    Assert.Equal(2, chunks.Count);
    Assert.Contains("block1", chunks);
    Assert.Contains("block2", chunks);
  }

  [Fact]
  public void SplitByParagraph_MergesParagraphsWhenBudgetAllows()
  {
    var chunks = SplitByParagraph("aa\n\nbb", maxChars: 100);

    Assert.Single(chunks);
    Assert.Contains("aa", chunks[0]);
    Assert.Contains("bb", chunks[0]);
  }

  // ==== SplitByLine: quebra por linha quando estoura o teto ====

  [Fact]
  public void SplitByLine_SplitsByLineWhenOverBudget()
  {
    var chunks = SplitByLine("aaaa\nbbbb\ncccc", maxChars: 4);

    Assert.Equal(new[] { "aaaa", "bbbb", "cccc" }, chunks);
  }

  // ==== BuildChunks (conteudo + metadata) ====

  [Fact]
  public void BuildChunks_ProducesMetadataWithScopesAndHash()
  {
    var indexer = NewIndexer();
    var source = new RAGFolderSource { Path = ".ai/hr-peoplebudget/stack/management", Category = "Stack" };
    // Corpo com caracteres uteis suficientes (>= MinChunkChars=40) para nao ser
    // descartado; linha unica sem titulos -> exatamente 1 chunk (index 0).
    var content = "corpo do documento com texto suficiente para formar um unico chunk valido";

    var chunks = BuildChunks(indexer, ".ai/hr-peoplebudget/stack/management/AGENTS.md", source, content, "HASHABC");

    Assert.Single(chunks);
    var meta = chunks[0].Metadata;
    Assert.Equal("filesystem-docs", meta["indexer"]);
    Assert.Equal("HASHABC", meta["fileHash"]);
    Assert.Equal(".ai/hr-peoplebudget/stack/management/AGENTS.md", meta["relativePath"]);
    Assert.Equal("0", meta["chunkIndex"]);
    Assert.Equal("hr-peoplebudget", meta["projectScope"]);
    Assert.Equal("Stack", meta["category"]);
    Assert.Contains("stack", meta["moduleScope"]);
  }

  [Fact]
  public void BuildChunks_MergesSmallHeaderSectionsIntoOneChunk()
  {
    var indexer = NewIndexer();
    var source = new RAGFolderSource { Path = "docs", Category = "Docs" };
    // Duas secoes individualmente abaixo do piso (MinChunkChars=40), mas cuja
    // fusao ultrapassa o piso -> 1 unico chunk contendo os dois corpos.
    var content = "# H1\nprimeira secao curta\n## H2\nsegunda secao tambem curta";

    var chunks = BuildChunks(indexer, "docs/readme.md", source, content, "HASH");

    Assert.Single(chunks);
    Assert.Contains("primeira secao curta", chunks[0].Content);
    Assert.Contains("segunda secao tambem curta", chunks[0].Content);
  }

  [Fact]
  public void BuildChunks_WhenContentBelowMinChunk_ReturnsEmpty()
  {
    var indexer = NewIndexer();
    var source = new RAGFolderSource { Path = "docs", Category = "Docs" };

    // "corpo" tem 5 chars uteis, abaixo de MinChunkChars(40), sem vizinho para
    // fundir -> descartado como ruido.
    var chunks = BuildChunks(indexer, "docs/tiny.md", source, "corpo", "HASH");

    Assert.Empty(chunks);
  }

  // ==== ResolveProjectScope / ResolveModuleScope ====

  [Fact]
  public void ResolveProjectScope_ForStackPath_ReturnsProjectSegment()
  {
    var scope = ResolveProjectScope(".ai/hr-peoplebudget/stack/worker/README.md");
    Assert.Equal(new[] { "hr-peoplebudget" }, scope);
  }

  [Fact]
  public void ResolveProjectScope_ForNonStackPath_ReturnsEmpty()
  {
    Assert.Empty(ResolveProjectScope("docs/readme.md"));
  }

  [Fact]
  public void ResolveModuleScope_TakesFirstThreeSegmentsDistinctLowercase()
  {
    var scope = ResolveModuleScope("A/B/C/D/E").ToList();

    Assert.Equal(new[] { "a", "b", "c" }, scope);
  }

  [Fact]
  public void ResolveModuleScope_Deduplicates()
  {
    var scope = ResolveModuleScope("A/B/A").ToList();

    Assert.Equal(new[] { "a", "b" }, scope);
  }

  // ==== ComputeHash ====

  [Fact]
  public void ComputeHash_IsDeterministicHex64Uppercase()
  {
    var h1 = ComputeHash("conteudo");
    var h2 = ComputeHash("conteudo");
    var h3 = ComputeHash("outro");

    Assert.Equal(h1, h2);
    Assert.NotEqual(h1, h3);
    Assert.Equal(64, h1.Length);              // SHA-256 -> 32 bytes -> 64 hex
    Assert.Equal(h1.ToUpperInvariant(), h1);  // hex maiusculo
  }

  // ==== Reflexao ====

  private static List<(int Level, string Heading, string Body)> SectionByHeadings(string body)
  {
    var raw = (IEnumerable)IndexerType.GetMethod("SectionByHeadings", BindingFlags.NonPublic | BindingFlags.Static)!
      .Invoke(null, new object[] { body })!;

    var list = new List<(int, string, string)>();
    foreach (var item in raw)
    {
      var t = item!.GetType();
      list.Add((
        (int)t.GetProperty("Level")!.GetValue(item)!,
        (string)t.GetProperty("Heading")!.GetValue(item)!,
        (string)t.GetProperty("Body")!.GetValue(item)!));
    }

    return list;
  }

  private static List<string> SplitByParagraph(string text, int maxChars)
    => ((IEnumerable<string>)IndexerType
        .GetMethod("SplitByParagraph", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { text, maxChars })!).ToList();

  private static List<string> SplitByLine(string text, int maxChars)
    => ((IEnumerable<string>)IndexerType
        .GetMethod("SplitByLine", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { text, maxChars })!).ToList();

  private static List<(string Content, Dictionary<string, string> Metadata)> BuildChunks(
    FolderDocumentIndexer indexer, string relativePath, RAGFolderSource source, string content, string fileHash)
  {
    var raw = (IEnumerable)IndexerType.GetMethod("BuildChunks", BindingFlags.NonPublic | BindingFlags.Instance)!
      .Invoke(indexer, new object[] { relativePath, source, content, fileHash })!;

    var list = new List<(string, Dictionary<string, string>)>();
    foreach (var item in raw)
      list.Add(((string, Dictionary<string, string>))item!);
    return list;
  }

  private static IReadOnlyCollection<string> ResolveProjectScope(string relativePath)
    => (IReadOnlyCollection<string>)IndexerType
        .GetMethod("ResolveProjectScope", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { relativePath })!;

  private static IReadOnlyCollection<string> ResolveModuleScope(string relativePath)
    => (IReadOnlyCollection<string>)IndexerType
        .GetMethod("ResolveModuleScope", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { relativePath })!;

  private static string ComputeHash(string content)
    => (string)IndexerType.GetMethod("ComputeHash", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { content })!;
}
