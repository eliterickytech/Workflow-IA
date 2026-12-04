using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

/// <summary>
/// O gate de atividade tambem ve escrita feita pelo shell (RIC-254), e nao se aplica
/// quando a sessao esta mantendo o proprio orquestrador.
/// </summary>
public class ActivityRegistrationBashTests
{
  private static string? Action(string command)
    => ActivityRegistrationRule.ActionRequiringRegistration("Bash", null, command);

  [Theory]
  [InlineData("cat > src/App.tsx")]
  [InlineData("echo x >> docs/nota.md")]
  [InlineData("dotnet build | tee saida.log")]
  [InlineData("cp a/x.ts b/x.ts")]
  [InlineData("sed -i 's/a/b/' src/App.tsx")]
  public void EscritaPeloShell_ExigeRegistro(string command)
    => Assert.NotNull(Action(command));

  [Theory]
  [InlineData("cat src/App.tsx")]
  [InlineData("grep -rn TODO src/")]
  [InlineData("dotnet build 2>&1")]
  [InlineData("git status")]
  public void LeituraPeloShell_NaoExigeRegistro(string command)
    => Assert.Null(Action(command));

  [Fact]
  public void MutacaoGit_ContinuaExigindoRegistro()
    => Assert.NotNull(Action("git commit -m x"));

  /// <summary>RIC-272: memoria e configuracao pessoal da CLI, no perfil do usuario, nao sao
  /// trabalho de atividade.</summary>
  [Theory]
  [InlineData("echo x > ~/.claude/notas.md")]
  [InlineData("cat > C:/Users/ricky/.claude/projects/p/memory/fato.md")]
  [InlineData("echo x > /home/ricky/.codex/config.toml")]
  [InlineData("echo x > \"C:\\Users\\ricky\\.gemini\\settings.json\"")]
  public void EstadoPrivadoDoHarnessNoPerfil_NaoExigeRegistro(string command)
    => Assert.Null(Action(command));

  /// <summary>O recorte e o perfil, nao "fora do repo": a config de harness DO PROJETO e os
  /// repositorios irmaos continuam exigindo atividade.</summary>
  [Theory]
  [InlineData("echo x > .claude/settings.json")]
  [InlineData("echo x > ../hr-peoplebudget-management/src/App.cs")]
  [InlineData("echo x > C:/Projetos/hr-peoplebudget-management/.claude/settings.json")]
  public void ConfigDoProjetoERepositorioIrmao_ContinuamExigindoRegistro(string command)
    => Assert.NotNull(Action(command));

  /// <summary>RIC-272: o <c>dotnet</c> que reescreve solution ou projeto passava pelo gate.</summary>
  [Theory]
  [InlineData("dotnet sln PeopleBudget.Orchestrator.sln remove src/desktop/x.csproj")]
  [InlineData("dotnet add src/x/x.csproj package Foo")]
  [InlineData("dotnet build && dotnet sln add src/y/y.csproj")]
  public void DotnetQueReescreveProjeto_ExigeRegistro(string command)
    => Assert.NotNull(Action(command));

  [Theory]
  [InlineData("dotnet build PeopleBudget.Orchestrator.sln")]
  [InlineData("dotnet test --no-build")]
  [InlineData("dotnet --list-sdks")]
  public void DotnetQueSoLeOuCompila_NaoExigeRegistro(string command)
    => Assert.Null(Action(command));

  [Fact]
  public void FerramentaDeEscritaNoPerfilDoHarness_NaoExigeRegistro()
    => Assert.Null(ActivityRegistrationRule.ActionRequiringRegistration(
      "Write", @"C:\Users\ricky\.claude\projects\p\memory\MEMORY.md", null));

  [Theory]
  [InlineData("workflowai")]
  [InlineData("WorkflowAI")]
  [InlineData("  workflowai  ")]
  public void ProjetoDoOrquestrador_EhManutencao(string slug)
    => Assert.True(ActivityRegistrationRule.IsOrchestratorMaintenance(slug));

  [Theory]
  [InlineData("hr-peoplebudget")]
  [InlineData("appmeurh")]
  [InlineData("")]
  [InlineData(null)]
  public void OutroProjeto_NaoEhManutencao(string? slug)
    => Assert.False(ActivityRegistrationRule.IsOrchestratorMaintenance(slug));
}
