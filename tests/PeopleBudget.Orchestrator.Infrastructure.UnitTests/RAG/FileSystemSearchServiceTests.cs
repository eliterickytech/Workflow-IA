using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// FileSystemSearchService le do disco e da colecao Mongo de fontes. Cobrimos os
// ramos de curto-circuito (basePath vazio/inexistente, sem tocar o Mongo) via API
// publica e a logica pura de keyword/score via reflexao (metodos estaticos
// privados, deterministicos).
public class FileSystemSearchServiceTests
{
  private static readonly Type SvcType = typeof(FileSystemSearchService);

  private readonly IMongoDatabase _database = Substitute.For<IMongoDatabase>();
  private readonly ILogger<FileSystemSearchService> _logger = Substitute.For<ILogger<FileSystemSearchService>>();

  private FileSystemSearchService NewService(string? basePath)
  {
    var config = Substitute.For<IConfiguration>();
    config["RAG:BasePath"].Returns(basePath);
    return new FileSystemSearchService(_database, config, _logger);
  }

  // ==== Ramos de curto-circuito (API publica) ====

  [Fact]
  public async Task SearchAsync_WhenBasePathEmpty_ReturnsEmpty()
  {
    var results = await NewService(null).SearchAsync("consulta");

    Assert.Empty(results);
  }

  [Fact]
  public async Task SearchAsync_WhenBasePathDoesNotExist_ReturnsEmpty()
  {
    var results = await NewService(@"Z:\pasta_que_nao_existe_" + Guid.NewGuid().ToString("N")).SearchAsync("consulta");

    Assert.Empty(results);
  }

  // ==== ExtractKeywords ====

  [Fact]
  public void ExtractKeywords_RemovesStopWordsShortWordsAndLowercases()
  {
    var keywords = ExtractKeywords("The quick BROWN fox and a Documentation");

    Assert.Contains("quick", keywords);
    Assert.Contains("brown", keywords);     // minusculo
    Assert.Contains("documentation", keywords);
    Assert.DoesNotContain("the", keywords); // stopword
    Assert.DoesNotContain("and", keywords); // stopword
    Assert.DoesNotContain("a", keywords);   // stopword + curta
  }

  [Fact]
  public void ExtractKeywords_Deduplicates()
  {
    var keywords = ExtractKeywords("TDN tdn TDN documentacao");

    Assert.Equal(1, keywords.Count(k => k == "tdn"));
  }

  // ==== CalculateRelevanceScore ====

  [Fact]
  public void CalculateRelevanceScore_WithoutKeywords_IsZero()
  {
    Assert.Equal(0.0, CalculateRelevanceScore("qualquer conteudo", Array.Empty<string>()));
  }

  [Fact]
  public void CalculateRelevanceScore_WithoutMatches_IsZero()
  {
    Assert.Equal(0.0, CalculateRelevanceScore("hello world", new[] { "xyz" }));
  }

  [Fact]
  public void CalculateRelevanceScore_WithMatches_IsPositive()
  {
    var score = CalculateRelevanceScore("rag rag documentation about rag", new[] { "rag" });

    Assert.True(score > 0.0);
  }

  // ==== CountOccurrences ====

  [Theory]
  [InlineData("ababab", "ab", 3)]
  [InlineData("aaaa", "aa", 2)]   // nao sobrepoe: avanca pelo tamanho do padrao
  [InlineData("xyz", "q", 0)]
  public void CountOccurrences_CountsNonOverlapping(string text, string pattern, int expected)
  {
    Assert.Equal(expected, CountOccurrences(text, pattern));
  }

  // ==== TruncateContent ====

  [Fact]
  public void TruncateContent_ShorterThanMax_ReturnsSame()
  {
    Assert.Equal("abc", TruncateContent("abc", 10));
  }

  [Fact]
  public void TruncateContent_LongerThanMax_TruncatesWithEllipsis()
  {
    Assert.Equal("abcde...", TruncateContent("abcdefghij", 5));
  }

  // ==== Reflexao para os metodos estaticos privados ====

  private static string[] ExtractKeywords(string query)
    => (string[])SvcType.GetMethod("ExtractKeywords", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { query })!;

  private static double CalculateRelevanceScore(string content, string[] keywords)
    => (double)SvcType.GetMethod("CalculateRelevanceScore", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { content, keywords })!;

  private static int CountOccurrences(string text, string pattern)
    => (int)SvcType.GetMethod("CountOccurrences", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { text, pattern })!;

  private static string TruncateContent(string content, int maxLength)
    => (string)SvcType.GetMethod("TruncateContent", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { content, maxLength })!;
}
