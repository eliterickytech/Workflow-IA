using PeopleBudget.Orchestrator.Application.Interfaces.Catalogs;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Catalogs;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Catalogs;

// Cobre a query de catalogo de status: e um passthrough para o ICatalogReader.
public class CatalogHandlersTests
{
  [Fact]
  public async Task ListExecutionStatuses_DelegatesToReader()
  {
    var reader = Substitute.For<ICatalogReader>();
    var items = new List<CatalogItemDto>
    {
      new("id-1", "running", "Em andamento", "desc", 2, "#3B82F6", "Running")
    };
    reader.ListExecutionStatusesAsync(Arg.Any<CancellationToken>()).Returns(items);
    var handler = new ListExecutionStatusesQueryHandler(reader);

    var res = await handler.Handle(new ListExecutionStatusesQuery(), CancellationToken.None);

    Assert.Same(items, res);
    await reader.Received(1).ListExecutionStatusesAsync(Arg.Any<CancellationToken>());
  }
}
