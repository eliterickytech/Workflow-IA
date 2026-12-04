using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Shared.Text;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// O hook de sessao diz se o AGENTS.md local e a versao do banco (RIC-280). Ele so COMPARA o hash
/// canonico — quem grava e a Sincronizacao do Ambiente. Tres estados, cada um com a acao certa.
/// </summary>
public class SessionContextBootstrapStatusTests
{
  private const string Rendered = "# AGENTS.md 1.0.2\n\nconteudo do banco\n";

  private static SessionContext Context(IReadOnlyList<SessionBootstrapFile>? files, bool withActiveProject = true)
  {
    var active = new SessionProject("p1", "WorkflowAI", "workflowai", "Desenvolvedor", true);
    return new SessionContext(
      "u1", "dev@x.com", "Dev", [], [active],
      withActiveProject ? active : null, [], [], files);
  }

  private static SessionBootstrapFile Banco() => new("AGENTS.md", "1.0.2", CanonicalContent.Hash(Rendered));

  [Fact]
  public void ArquivoLocalIgualAoBanco_EstaEmDia()
  {
    var text = SessionContextHook.FormatBootstrapStatus(Context([Banco()]), _ => Rendered);

    Assert.Contains("AGENTS.md: em dia (versao 1.0.2)", text);
  }

  /// <summary>CRLF e BOM nao contam como diferenca: o hash e canonico nos dois lados.</summary>
  [Fact]
  public void ArquivoLocalComCrlfEBom_AindaEstaEmDia()
  {
    var local = "\uFEFF" + Rendered.Replace("\n", "\r\n");

    var text = SessionContextHook.FormatBootstrapStatus(Context([Banco()]), _ => local);

    Assert.Contains("em dia", text);
  }

  [Fact]
  public void ArquivoLocalDiferente_EstaDesatualizadoEMandaSincronizar()
  {
    var text = SessionContextHook.FormatBootstrapStatus(Context([Banco()]), _ => "# editado a mao");

    Assert.Contains("DESATUALIZADO (banco na versao 1.0.2)", text);
    Assert.Contains("Sincronizacao do Ambiente", text);
    Assert.Contains("sobrescrito", text);
  }

  [Fact]
  public void ArquivoLocalAusente_MandaMaterializarSemCriarAMao()
  {
    var text = SessionContextHook.FormatBootstrapStatus(Context([Banco()]), _ => null);

    Assert.Contains("AUSENTE nesta maquina", text);
    Assert.Contains("NAO crie o arquivo a mao", text);
  }

  [Fact]
  public void ProjetoSemVersaoNoBanco_AvisaQueOArquivoLocalNaoEConfiavel()
  {
    var text = SessionContextHook.FormatBootstrapStatus(Context([]), _ => Rendered);

    Assert.Contains("SEM VERSAO NO BANCO", text);
  }

  [Fact]
  public void SemProjetoAtivo_NaoConfere()
  {
    var text = SessionContextHook.FormatBootstrapStatus(Context([Banco()], withActiveProject: false), _ => Rendered);

    Assert.Contains("sem projeto ativo", text);
  }

  /// <summary>O hook completo, com workspace: o bloco injetado carrega o estado do arquivo.</summary>
  [Fact]
  public void Execute_ComWorkspace_InjetaOEstadoDoArquivo()
  {
    var api = Substitute.For<IOrchestratorApi>();
    api.GetSessionContext().Returns(SessionContextResult.Ok(Context([Banco()])));
    var workspace = Substitute.For<IWorkspace>();
    workspace.ProjectRoot.Returns(@"C:\repo");
    workspace.ReadFile(Arg.Any<string>()).Returns("# outro");

    var decision = new SessionContextHook(api, new RepositoryMessageTemplates(), null, workspace)
      .Execute(new HookPayload(HookEventName: "SessionStart"));

    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Contains("DESATUALIZADO", decision.Message);
    workspace.Received().ReadFile(Arg.Is<string>(p => p.EndsWith("AGENTS.md", StringComparison.Ordinal)));
  }

  /// <summary>Sem workspace (hook antigo, testes legados) o bloco continua igual ao de antes.</summary>
  [Fact]
  public void Execute_SemWorkspace_NaoConfereArquivo()
  {
    var api = Substitute.For<IOrchestratorApi>();
    api.GetSessionContext().Returns(SessionContextResult.Ok(Context([Banco()])));

    var decision = new SessionContextHook(api, new RepositoryMessageTemplates())
      .Execute(new HookPayload(HookEventName: "SessionStart"));

    Assert.DoesNotContain("Arquivos de bootstrap", decision.Message);
  }
}
