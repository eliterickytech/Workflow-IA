using PeopleBudget.Orchestrator.API.Middleware;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Violacao de indice unico vira 409 com o campo em conflito (RIC-254), em vez do
/// <c>500 InternalError</c> que obrigava a abrir o banco para saber o motivo.
/// </summary>
public class DuplicateKeyTranslatorTests
{
  private const string SlugDuplicado =
    "E11000 duplicate key error collection: workflow-ai.projects "
    + "index: idx_projects_slug dup key: { slug: \"workflowai\" }";

  private const string CodeDuplicado =
    "E11000 duplicate key error collection: workflow-ai.activities "
    + "index: ix_code dup key: { code: \"RIC-250\" }";

  [Fact]
  public void SlugDeProjetoRepetido_ViraConflitoDeProjeto()
  {
    var ex = DuplicateKeyTranslator.Translate(SlugDuplicado);

    Assert.NotNull(ex);
    Assert.Equal("projeto", ex!.Resource);
    Assert.Equal("slug", ex.Field);
    Assert.Contains("workflowai", ex.Message);
  }

  [Fact]
  public void CodeDeAtividadeRepetido_ViraConflitoDeAtividade()
  {
    var ex = DuplicateKeyTranslator.Translate(CodeDuplicado);

    Assert.NotNull(ex);
    Assert.Equal("atividade", ex!.Resource);
    Assert.Equal("code", ex.Field);
    Assert.Contains("RIC-250", ex.Message);
  }

  [Fact]
  public void IndiceDesconhecido_AindaViraConflitoGenerico()
  {
    var ex = DuplicateKeyTranslator.Translate(
      "E11000 duplicate key error collection: workflow-ai.outra index: ix_qualquer dup key: { x: \"y\" }");

    Assert.NotNull(ex);
    Assert.Equal("recurso", ex!.Resource);
    Assert.Contains("ix_qualquer", ex.Message);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("Timeout connecting to server")]
  [InlineData("Object reference not set to an instance of an object.")]
  public void ErroQueNaoEUnicidade_NaoEhTraduzido(string? message)
    => Assert.Null(DuplicateKeyTranslator.Translate(message));
}
