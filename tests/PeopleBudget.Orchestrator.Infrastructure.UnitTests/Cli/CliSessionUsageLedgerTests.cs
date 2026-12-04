using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// O copilot reporta o total da SESSAO: na retomada, so a diferenca e desta invocacao. Numeros
/// das duas invocacoes reais de uma mesma sessao, colhidas em 29/10/2026.
/// </summary>
public class CliSessionUsageLedgerTests
{
  private static readonly Guid Session = Guid.Parse("4749df7b-8d5d-421e-a543-ca2292fce70b");
  private static readonly CliUsage First = new(3, 5, 9827, 4801, 0m, 1, 2104);
  private static readonly CliUsage SecondTotal = new(6, 11, 24455, 4845, 0m, 2, 3645);

  [Fact]
  public void ResumedSession_ReturnsOnlyWhatThisInvocationAdded()
  {
    var ledger = new CliSessionUsageLedger();

    Assert.Equal(First, ledger.Measure(new CliConversation(Session, IsNew: true), First, isSessionTotal: true));

    var second = ledger.Measure(new CliConversation(Session, IsNew: false), SecondTotal, isSessionTotal: true);

    Assert.Equal(new CliUsage(3, 6, 14628, 44, 0m, 1, 1541), second);
  }

  /// <summary>Processo reiniciado entre os turnos: sem o total anterior, melhor estimar do que contar a sessao inteira.</summary>
  [Fact]
  public void ResumedSession_WithoutKnownPreviousTotal_ReturnsNull()
    => Assert.Null(new CliSessionUsageLedger()
      .Measure(new CliConversation(Session, IsNew: false), SecondTotal, isSessionTotal: true));

  [Fact]
  public void UsageOfTheInvocationOnly_PassesThrough()
  {
    var ledger = new CliSessionUsageLedger();

    Assert.Equal(SecondTotal, ledger.Measure(new CliConversation(Session, IsNew: false), SecondTotal, isSessionTotal: false));
    Assert.Equal(SecondTotal, ledger.Measure(null, SecondTotal, isSessionTotal: true));
    Assert.Null(ledger.Measure(new CliConversation(Session, IsNew: true), null, isSessionTotal: true));
  }

  [Fact]
  public void TotalSmallerThanThePrevious_IsTreatedAsARecreatedSession()
    => Assert.Equal(First, CliSessionUsageLedger.Subtract(First, SecondTotal));
}
