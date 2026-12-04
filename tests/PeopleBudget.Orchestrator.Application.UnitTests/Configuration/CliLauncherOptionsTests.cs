using PeopleBudget.Orchestrator.Application.Configuration;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Configuration;

// Cobre o POCO de opcoes do launcher de CLIs: nome da secao, defaults do mapa
// case-insensitive e propriedades atribuiveis.
public class CliLauncherOptionsTests
{
  [Fact]
  public void SectionName_IsCli()
  {
    Assert.Equal("Cli", CliLauncherOptions.SectionName);
  }

  [Fact]
  public void Executables_DefaultsToEmptyCaseInsensitiveMap()
  {
    var options = new CliLauncherOptions();

    Assert.Empty(options.Executables);
    // Mapa case-insensitive: chave gravada em minusculas resolve em maiusculas.
    options.Executables["claude"] = "C:/bin/claude.exe";
    Assert.Equal("C:/bin/claude.exe", options.Executables["CLAUDE"]);
  }

  [Fact]
  public void WorkingDirectory_DefaultsNullAndIsAssignable()
  {
    var options = new CliLauncherOptions();
    Assert.Null(options.WorkingDirectory);

    options.WorkingDirectory = "C:/repo";
    Assert.Equal("C:/repo", options.WorkingDirectory);
  }
}
