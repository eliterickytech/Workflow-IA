using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;
using PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Harness;

/// <summary>
/// <c>ma-hooks harness on|off|status</c>: o comando que as quatro CLIs rodam com a resposta da
/// pergunta. A subida do ambiente nao e dele: no "Sim" o <c>start-workflow-ai.exe</c> roda antes,
/// como comando proprio, e o <c>on</c> so grava a resposta e reimprime o contexto.
/// </summary>
[Collection(ConsoleCaptureCollection.Name)]
public class HarnessCommandTests
{
  private readonly HarnessModeResolverTests.FakeHarnessModeStore _store = new();
  private readonly IHook _context = Substitute.For<IHook>();

  public HarnessCommandTests()
  {
    _context.Execute(Arg.Any<HookPayload>()).Returns(HookDecision.Context("CONTEXTO DA SESSAO", "SessionStart"));
  }

  private (int Exit, string Out, string Err) Run(params string[] args)
  {
    var originalOut = Console.Out;
    var originalErr = Console.Error;
    var output = new StringWriter();
    var error = new StringWriter();
    Console.SetOut(output);
    Console.SetError(error);
    try
    {
      var exit = HarnessCommand.Run(args, _store, () => _context);
      return (exit, output.ToString(), error.ToString());
    }
    finally
    {
      Console.SetOut(originalOut);
      Console.SetError(originalErr);
    }
  }

  [Fact]
  public void Off_GravaDesligadoSemLerOContexto()
  {
    var (exit, output, _) = Run("off", "--session", "sessao-a");

    Assert.Equal(0, exit);
    Assert.Equal(EHarnessMode.Off, _store.Mode);
    Assert.Equal("sessao-a", _store.LastSession);
    Assert.Contains("DESLIGADO", output);
    Assert.Contains("nao peca ISSUE nem workflow", output);
    _context.DidNotReceive().Execute(Arg.Any<HookPayload>());
  }

  [Fact]
  public void On_GravaLigadoEReimprimeOContextoDaSessao()
  {
    var (exit, output, _) = Run("on", "--session", "sessao-a");

    Assert.Equal(0, exit);
    Assert.Equal(EHarnessMode.On, _store.Mode);
    Assert.Contains("LIGADO", output);
    Assert.Contains("CONTEXTO DA SESSAO", output);
    Assert.Contains("harness ligado nao confirma tools disponiveis", output);
    Assert.Contains("chamada de leitura da ISSUE", output);
    _context.Received(1).Execute(Arg.Is<HookPayload>(p => p.SessionId == "sessao-a" && p.HookEventName == "SessionStart"));
  }

  [Theory]
  [InlineData(EHarnessMode.Undecided, "sem resposta ainda")]
  [InlineData(EHarnessMode.On, "ligado")]
  [InlineData(EHarnessMode.Off, "desligado")]
  public void Status_DescreveOModoGravado(EHarnessMode mode, string expected)
  {
    _store.Mode = mode;

    var (exit, output, _) = Run("status", "--session", "sessao-a");

    Assert.Equal(0, exit);
    Assert.Contains(expected, output);
    Assert.Equal(mode, _store.Mode);
  }

  [Theory]
  [InlineData("talvez")]
  [InlineData("")]
  public void AcaoDesconhecida_MostraUsoESaiComErro(string action)
  {
    var (exit, _, error) = Run(action, "--session", "sessao-a");

    Assert.Equal(1, exit);
    Assert.Contains("uso: ma-hooks harness", error);
    Assert.Equal(EHarnessMode.Undecided, _store.Mode);
  }

  [Fact]
  public void SemAcao_MostraUsoESaiComErro()
  {
    var (exit, _, error) = Run();

    Assert.Equal(1, exit);
    Assert.Contains("uso: ma-hooks harness", error);
  }

  [Theory]
  [InlineData("on")]
  [InlineData("off")]
  [InlineData("status")]
  public void SemSessao_NaoGravaChaveDefaultNemExecutaContexto(string action)
  {
    var (exit, output, error) = Run(action);

    Assert.Equal(1, exit);
    Assert.Null(_store.LastSession);
    Assert.Equal(EHarnessMode.Undecided, _store.Mode);
    Assert.Equal(string.Empty, output);
    Assert.Contains("ID original da sessao ausente", error);
    _context.DidNotReceive().Execute(Arg.Any<HookPayload>());
  }
}
