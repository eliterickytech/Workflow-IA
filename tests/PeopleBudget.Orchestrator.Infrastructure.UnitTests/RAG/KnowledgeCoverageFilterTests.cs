
namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Cobertura por fonte na tela Saude do Indice: o filtro de padroes tem que valer para os
/// DOIS lados da fracao — os arquivos contados como elegiveis (denominador) e os documentos
/// contados como indexados (numerador).
///
/// <para>Aplicar so no denominador foi o que produziu <c>475/62</c> em
/// <c>.ai/hr-peoplebudget/stack</c>: a fonte exclui <c>business-rules/*</c>, entao a contagem
/// de disco caiu para 62, mas o numerador seguia somando por prefixo de caminho e engolia os
/// documentos da fonte vizinha. Nao aplicar em lado nenhum era o defeito anterior — a fonte
/// <c>data/hr-peoplebudget/out</c> aparecia em 41% porque o denominador contava os 662 .md da
/// pasta, quando so o quarteto canonico e alguns nomes fixos eram candidatos.</para>
/// </summary>
public class KnowledgeCoverageFilterTests
{
  private static readonly List<string> Vazio = [];

  [Fact]
  public void SemPadroes_AceitaQualquerArquivo()
  {
    Assert.True(MongoIndexReader.MatchesPatterns("qualquer/coisa.md", Vazio, Vazio));
  }

  [Theory]
  [InlineData("business-rules/documento/regra.md", false)]
  [InlineData("business-rules/regra.md", false)]
  [InlineData("migrations/instructions/x.md", true)]
  [InlineData("README.md", true)]
  public void ExcludeComBarra_CasaContraOCaminhoRelativo(string relativo, bool esperado)
  {
    var exclude = new List<string> { "business-rules/*" };

    Assert.Equal(esperado, MongoIndexReader.MatchesPatterns(relativo, Vazio, exclude));
  }

  [Theory]
  [InlineData("RIC-253/spec.md", true)]
  [InlineData("RIC-253/plan.md", true)]
  [InlineData("RIC-253/tasks.md", true)]
  [InlineData("RIC-253/progress.md", true)]
  [InlineData("DASHBOARD-lessons-learned.md", true)]
  [InlineData("RIC-253/refinamento-tecnico.md", true)]
  [InlineData("RIC-253/rascunho.md", false)]
  [InlineData("RIC-253/anotacoes-da-reuniao.md", false)]
  public void IncludeSemBarra_CasaContraONomeDoArquivo(string relativo, bool esperado)
  {
    var include = new List<string>
    {
      "*lessons-learned*.md", "spec.md", "plan.md", "tasks.md",
      "progress.md", "README.md", "*refinamento*.md", "*finalizacao*.md"
    };

    Assert.Equal(esperado, MongoIndexReader.MatchesPatterns(relativo, include, Vazio));
  }

  [Fact]
  public void ExcludeVenceInclude()
  {
    var include = new List<string> { "spec.md" };
    var exclude = new List<string> { "rascunhos/*" };

    Assert.False(MongoIndexReader.MatchesPatterns("rascunhos/spec.md", include, exclude));
    Assert.True(MongoIndexReader.MatchesPatterns("RIC-1/spec.md", include, exclude));
  }

  [Fact]
  public void Glob_IgnoraCaixa()
  {
    Assert.True(MongoIndexReader.MatchesGlob("readme.md", "README.md", "RIC-1/README.md"));
  }

  [Fact]
  public void Glob_PadraoVazioNaoCasa()
  {
    Assert.False(MongoIndexReader.MatchesGlob("   ", "README.md", "README.md"));
  }
}
