using PeopleBudget.Orchestrator.Domain.Aggregates.Project;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

/// <summary>
/// Substituicao dos placeholders de materializacao do template de satelite (RIC-109). O ponto
/// sensivel: <c>{ISSUE}</c> (chaves simples, de runtime) NUNCA pode ser trocado — so os duplos.
/// </summary>
public class SatelliteTemplateRendererTests
{
  private const string Template =
    "# {{REPO}} do projeto {{SLUG}}\nStack em .ai/{{SLUG}}/stack/{{STACK_DIR}}\nSaida em data/{{SLUG}}/out/{ISSUE}";

  [Fact]
  public void SubstituiSlugRepoStackDir_EMantemIssueLiteral()
  {
    var result = SatelliteTemplateRenderer.Render(
      Template, "hr-peoplebudget", "hr-peoplebudget-ui", "frontend");

    Assert.Contains("# hr-peoplebudget-ui do projeto hr-peoplebudget", result);
    Assert.Contains(".ai/hr-peoplebudget/stack/frontend", result);
    Assert.Contains("data/hr-peoplebudget/out/{ISSUE}", result);
    Assert.DoesNotContain("{{", result);
  }

  [Fact]
  public void Render_TrocaTodasAsOcorrencias()
    => Assert.Equal("a-a-a",
      SatelliteTemplateRenderer.Render("{{SLUG}}-{{SLUG}}-{{SLUG}}", "a", "r", "s"));

  [Fact]
  public void UnresolvedPlaceholders_VazioAposRenderCompleto()
  {
    var rendered = SatelliteTemplateRenderer.Render(Template, "s", "r", "d");
    Assert.Empty(SatelliteTemplateRenderer.UnresolvedPlaceholders(rendered));
  }

  /// <summary>Template cru (sem render) deve acusar os 3 placeholders de materializacao.</summary>
  [Fact]
  public void UnresolvedPlaceholders_AcusaOsTresNoTemplateCru()
    => Assert.Equal(3,
      SatelliteTemplateRenderer.UnresolvedPlaceholders("{{SLUG}} {{REPO}} {{STACK_DIR}}").Count);

  [Fact]
  public void Render_TemplateNulo_RetornaVazio()
    => Assert.Equal(string.Empty, SatelliteTemplateRenderer.Render(null!, "s", "r", "d"));
}
