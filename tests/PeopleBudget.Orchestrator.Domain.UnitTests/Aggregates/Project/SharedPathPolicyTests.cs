using PeopleBudget.Orchestrator.Domain.Aggregates.Project;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

/// <summary>
/// Deteccao de caminho absoluto de maquina (RIC-109). O dado compartilhado nunca guarda caminho
/// que so vale numa maquina; um falso-negativo aqui deixaria um `C:\...` entrar no banco.
/// </summary>
public class SharedPathPolicyTests
{
  [Theory]
  [InlineData(@"C:\Projetos\hr-peoplebudget\hr-peoplebudget-ui")]
  [InlineData("C:/Projetos/hr-peoplebudget")]
  [InlineData(@"\\server\share\repo")]
  [InlineData("//server/share/repo")]
  [InlineData("/home/user/repo")]
  [InlineData(@"\rooted\on\current\drive")]
  public void CaminhoAbsolutoDeMaquina_EhDetectado(string path)
    => Assert.True(SharedPathPolicy.IsAbsoluteMachinePath(path));

  [Theory]
  [InlineData("../hr-peoplebudget/hr-peoplebudget-ui")]
  [InlineData(".ai/hr-peoplebudget/stack/frontend")]
  [InlineData("data/hr-peoplebudget/out")]
  [InlineData("hr-peoplebudget-ui")]
  [InlineData("./relativo")]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void RelativoOuVazio_NaoEhAbsoluto(string? path)
    => Assert.False(SharedPathPolicy.IsAbsoluteMachinePath(path));
}
