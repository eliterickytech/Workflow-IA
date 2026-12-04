using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

public class ExecutionGateTests
{
  private static ExecutionGate NewPendingGate()
    => ExecutionGate.Request(Guid.NewGuid(), Guid.NewGuid(), "mesa-redonda", null, "hook");

  [Fact]
  public void Request_Valid_SetsPendingAndAllFields()
  {
    var execId = Guid.NewGuid();
    var actId = Guid.NewGuid();

    var sut = ExecutionGate.Request(execId, actId, "mesa-redonda", "{\"votes\":3}", "hook", 3);

    Assert.NotEqual(Guid.Empty, sut.Id);
    Assert.Equal(execId, sut.ExecutionId);
    Assert.Equal(actId, sut.ActivityId);
    Assert.Equal("mesa-redonda", sut.GateName);
    Assert.Equal(EGateStatus.Pending, sut.Status);
    Assert.Equal("{\"votes\":3}", sut.Details);
    Assert.Equal("hook", sut.RequestedBy);
    Assert.Equal(3, sut.StepOrder);
    Assert.NotEqual(default(DateTime), sut.RequestedAt);
    Assert.Null(sut.DecidedAt);
    Assert.Null(sut.Verdict);
  }

  [Fact]
  public void Request_TrimsGateName()
  {
    var sut = ExecutionGate.Request(Guid.NewGuid(), null, "  po-final  ", null, null);

    Assert.Equal("po-final", sut.GateName);
    Assert.Null(sut.ActivityId);
    Assert.Null(sut.StepOrder);
  }

  [Fact]
  public void Request_EmptyExecutionId_Throws()
  {
    Assert.Throws<ArgumentException>(
      () => ExecutionGate.Request(Guid.Empty, null, "gate", null, null));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Request_EmptyGateName_Throws(string gateName)
  {
    Assert.Throws<ArgumentException>(
      () => ExecutionGate.Request(Guid.NewGuid(), null, gateName, null, null));
  }

  [Fact]
  public void Decide_WhenPending_SetsDecidedAndVerdict()
  {
    var sut = NewPendingGate();
    var by = Guid.NewGuid();

    sut.Decide("  approved  ", "  looks good  ", by);

    Assert.Equal(EGateStatus.Decided, sut.Status);
    Assert.Equal("approved", sut.Verdict);
    Assert.Equal("looks good", sut.Comment);
    Assert.Equal(by, sut.DecidedBy);
    Assert.NotNull(sut.DecidedAt);
  }

  [Fact]
  public void Decide_WhitespaceComment_StoresNull()
  {
    var sut = NewPendingGate();

    sut.Decide("rejected", "   ", Guid.NewGuid());

    Assert.Null(sut.Comment);
  }

  [Fact]
  public void Decide_WhenNotPending_Throws()
  {
    var sut = NewPendingGate();
    sut.Decide("approved", null, Guid.NewGuid());

    Assert.Throws<InvalidOperationException>(
      () => sut.Decide("approved", null, Guid.NewGuid()));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Decide_EmptyVerdict_Throws(string verdict)
  {
    var sut = NewPendingGate();

    Assert.Throws<ArgumentException>(() => sut.Decide(verdict, null, Guid.NewGuid()));
  }

  [Fact]
  public void Cancel_WhenPending_SetsCancelled()
  {
    var sut = NewPendingGate();

    sut.Cancel();

    Assert.Equal(EGateStatus.Cancelled, sut.Status);
    Assert.NotNull(sut.DecidedAt);
  }

  [Fact]
  public void Cancel_WhenNotPending_IsNoOp()
  {
    var sut = NewPendingGate();
    sut.Decide("approved", null, Guid.NewGuid());

    sut.Cancel();

    Assert.Equal(EGateStatus.Decided, sut.Status);
  }

  [Fact]
  public void TimeOut_WhenPending_SetsTimedOut()
  {
    var sut = NewPendingGate();

    sut.TimeOut();

    Assert.Equal(EGateStatus.TimedOut, sut.Status);
    Assert.NotNull(sut.DecidedAt);
  }

  [Fact]
  public void TimeOut_WhenNotPending_IsNoOp()
  {
    var sut = NewPendingGate();
    sut.Cancel();

    sut.TimeOut();

    Assert.Equal(EGateStatus.Cancelled, sut.Status);
  }
}
