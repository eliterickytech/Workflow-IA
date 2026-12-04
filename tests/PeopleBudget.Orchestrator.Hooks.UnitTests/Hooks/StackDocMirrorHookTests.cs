using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// RIC-235: aviso de documento de stack que espelha a estrutura do codigo. O caso real foram 16
/// arquivos batizados com o nome de cada assembly da library — ja divergentes do repositorio (um
/// projeto nunca documentado, outro com o nome errado) e com sete linhas de conteudo proprio cada.
/// </summary>
public class StackDocMirrorHookTests
{
  private readonly IWorkspace _workspace = Substitute.For<IWorkspace>();
  private readonly IMessageTemplates _templates = new RepositoryMessageTemplates();

  public StackDocMirrorHookTests()
  {
    _workspace.ProjectRoot.Returns(@"C:\repo");
    _workspace.Slug.Returns("hr-peoplebudget");
  }

  private StackDocMirrorHook Hook() => new(_workspace, _templates);

  private static HookPayload Payload() => new(HookEventName: "SessionStart");

  private void GivenStackDocs(params string[] fileNames)
    => _workspace.ListFiles(Arg.Any<string>(), "*.md")
      .Returns(fileNames.Select(n => $@"C:\repo\.ai\hr-peoplebudget\stack\library\instructions\{n}").ToList());

  [Fact]
  public void DocComNomeDeAssembly_Avisa()
  {
    GivenStackDocs("HR.PeopleBudget.Library.Domain.md", "HR.PeopleBudget.Library.MongoDb.md");

    var decision = Hook().Execute(Payload());

    Assert.Contains("2 documento(s)", decision.Message);
    Assert.Contains("HR.PeopleBudget.Library.Domain.md", decision.Message);
  }

  /// <summary>Nome legitimo nao pode virar falso positivo: `worker.instructions` tem ponto, mas
  /// comeca minusculo — nao e nome de assembly.</summary>
  [Theory]
  [InlineData("worker.instructions.md")]
  [InlineData("library-convencoes.md")]
  [InlineData("endpoints-inventory.md")]
  [InlineData("README.md")]
  public void DocLegitimo_NaoAvisa(string fileName)
  {
    GivenStackDocs(fileName);

    Assert.Null(Hook().Execute(Payload()).Message);
  }

  [Fact]
  public void SemDocumento_NaoAvisa()
  {
    GivenStackDocs();

    Assert.Null(Hook().Execute(Payload()).Message);
  }

  /// <summary>A mensagem serve para agir: acima do teto ela resume em vez de despejar a lista.</summary>
  [Fact]
  public void MuitosDocumentos_ResumeORestante()
  {
    GivenStackDocs(Enumerable.Range(1, 9).Select(i => $"Ns.Projeto{i}.md").ToArray());

    var decision = Hook().Execute(Payload());

    Assert.Contains("9 documento(s)", decision.Message);
    Assert.Contains("e mais 3", decision.Message);
  }
}
