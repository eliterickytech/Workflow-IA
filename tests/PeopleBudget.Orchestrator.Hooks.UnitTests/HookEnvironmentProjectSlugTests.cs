using PeopleBudget.Orchestrator.Hooks.Infrastructure;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Sem env, repositorio do orquestrador nem projeto ativo, o projeto vem do disco - e nunca de
/// um nome fixo (RIC-277). Ate aqui o ultimo recurso era <c>hr-peoplebudget</c>, e quem trabalha
/// so no TAF ou na Folha tinha a sessao apontada para o produto de outra pessoa.
/// </summary>
public sealed class HookEnvironmentProjectSlugTests : IDisposable
{
  private readonly string _root = Directory.CreateTempSubdirectory().FullName;

  public void Dispose() => Directory.Delete(_root, recursive: true);

  private void Project(string slug, bool withProjectDocument = true)
  {
    var dir = Path.Combine(_root, ".ai", slug);
    Directory.CreateDirectory(dir);
    if (withProjectDocument) File.WriteAllText(Path.Combine(dir, "PROJECT.md"), "# Projeto");
  }

  [Fact]
  public void UmProjetoSo_EEle()
  {
    Project("_shared");
    Project("taf");

    Assert.Equal("taf", HookEnvironment.SingleProjectOnDisk(_root));
  }

  [Fact]
  public void VariosProjetos_NaoChuta()
  {
    Project("taf");
    Project("folha");

    Assert.Null(HookEnvironment.SingleProjectOnDisk(_root));
  }

  [Fact]
  public void PastaSemConfig_NaoContaComoProjeto()
  {
    Project("taf");
    Project("rascunho", withProjectDocument: false);

    Assert.Equal("taf", HookEnvironment.SingleProjectOnDisk(_root));
  }

  [Fact]
  public void SemPastaAi_Nulo()
    => Assert.Null(HookEnvironment.SingleProjectOnDisk(Path.Combine(_root, "nao-existe")));
}
