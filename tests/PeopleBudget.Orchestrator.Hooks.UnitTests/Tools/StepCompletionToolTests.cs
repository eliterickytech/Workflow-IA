using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

public sealed class StepCompletionToolTests : IDisposable
{
  private readonly IProjectPaths _paths = Substitute.For<IProjectPaths>();
  private readonly IOrchestratorApi _api = Substitute.For<IOrchestratorApi>();
  private readonly string _root;

  public StepCompletionToolTests()
  {
    _root = Path.Combine(Path.GetTempPath(), $"pbhooks-step-{Guid.NewGuid():N}");
    Directory.CreateDirectory(Path.Combine(_root, "out"));
    _paths.Root.Returns(_root);
    _paths.Slug.Returns("hr-peoplebudget");
  }

  public void Dispose()
  {
    try { Directory.Delete(_root, recursive: true); } catch (Exception) { }
  }

  private StepCompletionTool Tool() => new(_paths, _api);

  private string OutDir => Path.Combine(_root, "out");

  private void WriteArtifact(string name, int size = 400)
    => File.WriteAllText(Path.Combine(OutDir, name), new string('x', size));

  private static string[] Args(params string[] extra)
    => ["--agent-id", "product_owner_basic", "--issue", "RIC-1", "--output-dir", "out", .. extra];

  [Fact]
  public void ApiOutputs_AllArtifactsPresent_ReturnsOk()
  {
    _api.GetAgentOutputs("product_owner_basic", Arg.Any<string?>()).Returns(
      [new AgentOutputSpec("00-business-context.md", "documentation", true)]);
    WriteArtifact("00-business-context.md");

    Assert.Equal(0, Tool().Run(Args()));
  }

  [Fact]
  public void ApiOutputs_RequiredArtifactMissing_ReturnsFail()
  {
    _api.GetAgentOutputs("product_owner_basic", Arg.Any<string?>()).Returns(
      [new AgentOutputSpec("00-business-context.md", "documentation", true)]);

    Assert.Equal(1, Tool().Run(Args()));
  }

  [Fact]
  public void ApiUnavailable_ReturnsFail_SemFallbackDeConfig()
  {
    _api.GetAgentOutputs(Arg.Any<string>(), Arg.Any<string?>()).Returns((IReadOnlyList<AgentOutputSpec>?)null);
    Directory.CreateDirectory(Path.Combine(_root, ".ai", "hr-peoplebudget"));
    File.WriteAllText(Path.Combine(_root, ".ai", "hr-peoplebudget", "config.json"),
      """{"agent_outputs":{"product_owner_basic":{"artifacts":[{"name":"00-business-context.md","type":"documentation","required":true}]}}}""");
    WriteArtifact("00-business-context.md");

    Assert.Equal(1, Tool().Run(Args()));
  }

  /// <summary>
  /// RIC-227: as tres causas de nao obter o contrato caiam na mesma frase, que mandava
  /// reiniciar a API e refazer login. Na execucao de 02/08 a causa era 403 — a validacao de
  /// conclusao ficou desligada e o operador foi mandado consertar o que nao estava quebrado.
  /// </summary>
  [Theory]
  [InlineData(AgentOutputsFailure.Forbidden, "403", "PERMISSAO")]
  [InlineData(AgentOutputsFailure.Unauthorized, "401", "sessao expirou")]
  [InlineData(AgentOutputsFailure.NoSession, "sessao carregada", "Portal")]
  [InlineData(AgentOutputsFailure.NoOutputsDeclared, "nao declara outputs", "Cadastre")]
  [InlineData(AgentOutputsFailure.Unreachable, "nao respondeu", "6678")]
  public void SemOutputs_MensagemApontaACausaReal(AgentOutputsFailure failure, string trecho, string acao)
  {
    _api.GetAgentOutputs(Arg.Any<string>(), Arg.Any<string?>()).Returns((IReadOnlyList<AgentOutputSpec>?)null);
    _api.LastAgentOutputsFailure.Returns(failure);

    var saida = new StringWriter();
    var anterior = Console.Error;
    Console.SetError(saida);

    try
    {
      Assert.Equal(1, Tool().Run(Args()));
    }
    finally
    {
      Console.SetError(anterior);
    }

    var texto = saida.ToString();
    Assert.Contains(trecho, texto, StringComparison.OrdinalIgnoreCase);
    Assert.Contains(acao, texto, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>O 403 nao pode mandar reiniciar a API nem refazer login: nenhum dos dois
  /// resolve permissao, e foi o que aconteceu na pratica.</summary>
  [Fact]
  public void SemOutputsPor403_NaoMandaReiniciarApiNemRelogar()
  {
    _api.GetAgentOutputs(Arg.Any<string>(), Arg.Any<string?>()).Returns((IReadOnlyList<AgentOutputSpec>?)null);
    _api.LastAgentOutputsFailure.Returns(AgentOutputsFailure.Forbidden);

    var saida = new StringWriter();
    var anterior = Console.Error;
    Console.SetError(saida);

    try
    {
      Tool().Run(Args());
    }
    finally
    {
      Console.SetError(anterior);
    }

    var texto = saida.ToString();
    Assert.Contains("nao resolve", texto, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("Garanta a API no ar", texto, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public void PassaVarianteDoWorkflowNoLookup()
  {
    _api.GetAgentOutputs("product_owner_basic", "basic").Returns(
      [new AgentOutputSpec("spec.md", "documentation", true)]);
    WriteArtifact("spec.md");

    Assert.Equal(0, Tool().Run(Args("--workflow", "basic")));
    _api.Received().GetAgentOutputs("product_owner_basic", "basic");
  }

  [Fact]
  public void NormalizaSddSimpleParaVarianteComUnderscore()
  {
    _api.GetAgentOutputs("product_owner_basic", "sdd_simple").Returns(
      [new AgentOutputSpec("spec.md", "documentation", true)]);
    WriteArtifact("spec.md");

    Assert.Equal(0, Tool().Run(Args("--workflow", "sdd-simple")));
    _api.Received().GetAgentOutputs("product_owner_basic", "sdd_simple");
  }
}
