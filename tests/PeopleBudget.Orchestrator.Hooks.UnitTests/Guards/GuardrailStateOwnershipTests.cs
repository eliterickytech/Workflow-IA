using PeopleBudget.Orchestrator.Hooks.Domain.Guards;
using PeopleBudget.Orchestrator.Hooks.Infrastructure;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

/// <summary>
/// O guardrail de atividade e o estado do qual ele depende (RIC-253).
///
/// <para>Estes testes cobrem tres defeitos que travaram a sessao de 07/09/2026 e que pareciam
/// nao ter relacao entre si — todos nasciam de o guardrail confiar em PREFERENCIA onde havia
/// FATO disponivel, ou de se proteger da propria cura.</para>
/// </summary>
public class GuardrailStateOwnershipTests
{
  /// <summary>
  /// O impasse: o gate exige execucao registrada, a execucao so existe quando o estado e
  /// gravado, e a gravacao era barrada pelo gate. Sem esta liberacao nao ha saida sem
  /// intervencao humana.
  /// </summary>
  [Theory]
  [InlineData("C:/Users/dev/.peoplebudget/active-execution.json")]
  [InlineData(@"C:\Users\dev\.peoplebudget\active-execution.json")]
  [InlineData("/home/dev/.peoplebudget/active-project.json")]
  public void EscritaDoProprioEstado_NaoEBloqueada(string caminho)
  {
    Assert.Null(ActivityRegistrationRule.ActionRequiringRegistration("Write", caminho, null));
  }

  /// <summary>A liberacao vale para o estado do guardrail, nao para qualquer JSON de mesmo nome
  /// em outro lugar do disco.</summary>
  [Theory]
  [InlineData("C:/Projetos/app/config/active-execution.json")]
  [InlineData("/tmp/active-project.json")]
  public void ArquivoDeMesmoNomeForaDoEstado_ContinuaBloqueado(string caminho)
  {
    Assert.NotNull(ActivityRegistrationRule.ActionRequiringRegistration("Write", caminho, null));
  }

  /// <summary>A liberacao tambem vale por shell — o impasse de 07/09 foi encontrado
  /// primeiro por Bash, depois por PowerShell, depois pela ferramenta de escrita.</summary>
  [Fact]
  public void EscritaDoProprioEstadoPorShell_NaoEBloqueada()
  {
    Assert.Null(ActivityRegistrationRule.ActionRequiringRegistration(
      "Bash", null, "cp backup.json ~/.peoplebudget/active-execution.json"));
  }

  /// <summary>Escrita comum segue exigindo atividade: a excecao e estreita de proposito.</summary>
  [Fact]
  public void EscritaComum_ContinuaExigindoAtividade()
  {
    Assert.NotNull(ActivityRegistrationRule.ActionRequiringRegistration(
      "Write", "src/backend/Program.cs", null));
    Assert.NotNull(ActivityRegistrationRule.ActionRequiringRegistration(
      "Bash", null, "git commit -m x"));
  }

  /// <summary>
  /// Estar NO repositorio do orquestrador e um fato; o projeto ativo do Portal e uma
  /// preferencia que envelhece. Quando divergem, o fato vence — senao a excecao de manutencao
  /// (RIC-254) nao dispara e a sessao fica bloqueada trabalhando no proprio orquestrador.
  /// </summary>
  [Fact]
  public void RepositorioDoOrquestrador_EReconhecidoPeloMarcadorEmDisco()
  {
    var raiz = Path.Combine(Path.GetTempPath(), "orq-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(raiz, ".ai", ActivityRegistrationRule.OrchestratorSlug));
    File.WriteAllText(
      Path.Combine(raiz, ".ai", ActivityRegistrationRule.OrchestratorSlug, "PROJECT.md"), "# Workflow AI");

    try
    {
      Assert.True(HookEnvironment.IsOrchestratorRepository(raiz));
      Assert.True(ActivityRegistrationRule.IsOrchestratorMaintenance(
        ActivityRegistrationRule.OrchestratorSlug));
    }
    finally
    {
      Directory.Delete(raiz, recursive: true);
    }
  }

  /// <summary>Repo comum nao vira orquestrador por engano; o marcador e a config do slug.</summary>
  [Fact]
  public void RepositorioComum_NaoEConfundidoComOOrquestrador()
  {
    var raiz = Path.Combine(Path.GetTempPath(), "app-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(raiz, ".ai", "hr-peoplebudget"));
    File.WriteAllText(Path.Combine(raiz, ".ai", "hr-peoplebudget", "PROJECT.md"), "# PeopleBudget");

    try
    {
      Assert.False(HookEnvironment.IsOrchestratorRepository(raiz));
    }
    finally
    {
      Directory.Delete(raiz, recursive: true);
    }
  }

  /// <summary>Raiz ausente ou vazia nao pode virar "e o orquestrador" nem derrubar o hook.</summary>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("C:/caminho/que/nao/existe")]
  public void RaizInvalida_NaoEOrquestradorENaoQuebra(string? raiz)
  {
    Assert.False(HookEnvironment.IsOrchestratorRepository(raiz));
  }
}
