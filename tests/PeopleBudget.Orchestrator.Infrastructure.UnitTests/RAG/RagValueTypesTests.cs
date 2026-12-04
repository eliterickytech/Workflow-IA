using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// Cobre POCOs/settings/records simples do RAG: defaults, mutabilidade e o
// context accessor (estado ambiente do usuario para resolver a conexao).
public class RagValueTypesTests
{
  [Fact]
  public void AiSettings_HasExpectedDefaults()
  {
    var settings = new AiSettings();

    Assert.Equal("text-embedding-3-large", settings.EmbeddingModel);
    Assert.Equal("gpt-4o-mini", settings.ChatModel);
    Assert.Equal("Ai", AiSettings.SectionName);
  }

  [Fact]
  public void DocumentationKnowledgeSettings_HasExpectedDefaults()
  {
    var settings = new RagChunkingSettings();

    Assert.Equal(0, settings.MaxFileChars);
    Assert.Equal(3200, settings.MaxChunkChars);
    Assert.Equal(1400, settings.MaxSummaryChars);
    Assert.True(settings.EnableDocumentIndexing);
    Assert.Equal("DocumentationKnowledge", RagChunkingSettings.SectionName);
  }

  [Fact]
  public void ContextAccessor_StoresUserIdOrEmail()
  {
    IOpenAIConnectionContextAccessor accessor = new OpenAIConnectionContextAccessor();
    Assert.Null(accessor.UserIdOrEmail);

    accessor.UserIdOrEmail = "dev@totvs.com.br";

    Assert.Equal("dev@totvs.com.br", accessor.UserIdOrEmail);
  }

  [Fact]
  public void ResolvedOpenAIConnection_ExposesAllMembers()
  {
    var c = new ResolvedOpenAIConnection("sk-key", "chat", "embed", "src");

    Assert.Equal("sk-key", c.ApiKey);
    Assert.Equal("chat", c.ChatModel);
    Assert.Equal("embed", c.EmbeddingModel);
    Assert.Equal("src", c.Source);
  }

  [Fact]
  public void RagDocumentAndFolderSource_DefaultsAreSafe()
  {
    var doc = new RAGDocument();
    Assert.Empty(doc.Embedding);
    Assert.NotNull(doc.Metadata);

    var source = new RAGFolderSource { Path = "docs", Category = "cat" };
    Assert.NotNull(source.Extensions);
    Assert.Equal("docs", source.Path);
    Assert.False(source.Recursive);
  }
}
