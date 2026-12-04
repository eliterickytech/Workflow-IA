using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

public class ExecutionStatusCatalogTests
{
  [Fact]
  public void GetId_MapsEachStatusToItsCatalogGuid()
  {
    Assert.Equal(ExecutionStatusCatalog.PendingId, ExecutionStatusCatalog.GetId(EExecutionStatus.Pending));
    Assert.Equal(ExecutionStatusCatalog.RunningId, ExecutionStatusCatalog.GetId(EExecutionStatus.Running));
    Assert.Equal(ExecutionStatusCatalog.CompletedId, ExecutionStatusCatalog.GetId(EExecutionStatus.Completed));
    Assert.Equal(ExecutionStatusCatalog.FailedId, ExecutionStatusCatalog.GetId(EExecutionStatus.Failed));
    Assert.Equal(ExecutionStatusCatalog.CancelledId, ExecutionStatusCatalog.GetId(EExecutionStatus.Cancelled));
    Assert.Equal(ExecutionStatusCatalog.AwaitingApprovalId, ExecutionStatusCatalog.GetId(EExecutionStatus.AwaitingApproval));
    Assert.Equal(ExecutionStatusCatalog.RejectedId, ExecutionStatusCatalog.GetId(EExecutionStatus.Rejected));
  }

  [Fact]
  public void GetId_UnknownStatus_Throws()
  {
    Assert.Throws<ArgumentOutOfRangeException>(
      () => ExecutionStatusCatalog.GetId((EExecutionStatus)999));
  }

  [Fact]
  public void GetEnum_MapsEachGuidBackToStatus()
  {
    Assert.Equal(EExecutionStatus.Pending, ExecutionStatusCatalog.GetEnum(ExecutionStatusCatalog.PendingId));
    Assert.Equal(EExecutionStatus.Running, ExecutionStatusCatalog.GetEnum(ExecutionStatusCatalog.RunningId));
    Assert.Equal(EExecutionStatus.Completed, ExecutionStatusCatalog.GetEnum(ExecutionStatusCatalog.CompletedId));
    Assert.Equal(EExecutionStatus.Failed, ExecutionStatusCatalog.GetEnum(ExecutionStatusCatalog.FailedId));
    Assert.Equal(EExecutionStatus.Cancelled, ExecutionStatusCatalog.GetEnum(ExecutionStatusCatalog.CancelledId));
    Assert.Equal(EExecutionStatus.AwaitingApproval, ExecutionStatusCatalog.GetEnum(ExecutionStatusCatalog.AwaitingApprovalId));
    Assert.Equal(EExecutionStatus.Rejected, ExecutionStatusCatalog.GetEnum(ExecutionStatusCatalog.RejectedId));
  }

  [Fact]
  public void GetEnum_UnknownGuid_Throws()
  {
    Assert.Throws<ArgumentOutOfRangeException>(
      () => ExecutionStatusCatalog.GetEnum(Guid.NewGuid()));
  }

  [Fact]
  public void GetEnumNameOrNull_Null_ReturnsNull()
  {
    Assert.Null(ExecutionStatusCatalog.GetEnumNameOrNull(null));
  }

  [Fact]
  public void GetEnumNameOrNull_KnownGuids_ReturnEnumName()
  {
    Assert.Equal("Pending", ExecutionStatusCatalog.GetEnumNameOrNull(ExecutionStatusCatalog.PendingId));
    Assert.Equal("Running", ExecutionStatusCatalog.GetEnumNameOrNull(ExecutionStatusCatalog.RunningId));
    Assert.Equal("Completed", ExecutionStatusCatalog.GetEnumNameOrNull(ExecutionStatusCatalog.CompletedId));
    Assert.Equal("Failed", ExecutionStatusCatalog.GetEnumNameOrNull(ExecutionStatusCatalog.FailedId));
    Assert.Equal("Cancelled", ExecutionStatusCatalog.GetEnumNameOrNull(ExecutionStatusCatalog.CancelledId));
    Assert.Equal("AwaitingApproval", ExecutionStatusCatalog.GetEnumNameOrNull(ExecutionStatusCatalog.AwaitingApprovalId));
    Assert.Equal("Rejected", ExecutionStatusCatalog.GetEnumNameOrNull(ExecutionStatusCatalog.RejectedId));
  }

  [Fact]
  public void GetEnumNameOrNull_UnknownGuid_ReturnsNull()
  {
    Assert.Null(ExecutionStatusCatalog.GetEnumNameOrNull(Guid.NewGuid()));
  }

  [Theory]
  [InlineData(EExecutionStatus.Pending, "Pendente")]
  [InlineData(EExecutionStatus.Running, "Em andamento")]
  [InlineData(EExecutionStatus.Completed, "Concluida")]
  [InlineData(EExecutionStatus.Failed, "Falhou")]
  [InlineData(EExecutionStatus.Cancelled, "Cancelada")]
  [InlineData(EExecutionStatus.AwaitingApproval, "Aguardando aprovacao")]
  [InlineData(EExecutionStatus.Rejected, "Rejeitada")]
  public void GetName_ReturnsFriendlyPtBrLabel(EExecutionStatus status, string expected)
  {
    Assert.Equal(expected, ExecutionStatusCatalog.GetName(status));
  }

  [Fact]
  public void GetName_UnknownStatus_FallsBackToToString()
  {
    var unknown = (EExecutionStatus)999;

    Assert.Equal(unknown.ToString(), ExecutionStatusCatalog.GetName(unknown));
  }

  [Fact]
  public void AllForSeed_ReturnsSevenStatusesWithMetadata()
  {
    var seed = ExecutionStatusCatalog.AllForSeed();

    Assert.Equal(7, seed.Count);
    // Ids unicos e casados com o catalogo.
    Assert.Equal(7, seed.Select(s => s.Id).Distinct().Count());

    var pending = seed.Single(s => s.Enum == EExecutionStatus.Pending);
    Assert.Equal(ExecutionStatusCatalog.PendingId, pending.Id);
    Assert.Equal("pending", pending.Code);
    Assert.Equal("Pendente", pending.Name);
    Assert.Equal(1, pending.Order);
    Assert.Equal("#9CA3AF", pending.Color);

    var rejected = seed.Single(s => s.Enum == EExecutionStatus.Rejected);
    Assert.Equal(ExecutionStatusCatalog.RejectedId, rejected.Id);
    Assert.Equal("rejected", rejected.Code);
    Assert.Equal(7, rejected.Order);
  }
}
