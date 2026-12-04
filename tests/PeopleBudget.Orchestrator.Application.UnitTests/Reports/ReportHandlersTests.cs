using PeopleBudget.Orchestrator.Application.Queries.Reports;
using PeopleBudget.Orchestrator.Domain.Aggregates.Webhook;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Reports;

// Cobre o relatorio de entregas de webhook: guarda de lista vazia e as
// agregacoes (por status, por endpoint, falhas recentes, media de tentativas).
public class ReportHandlersTests
{
  private readonly IWebhookDeliveryHistoryRepository _repo =
    Substitute.For<IWebhookDeliveryHistoryRepository>();

  private static WebhookDeliveryHistory Delivered(string url, DateTime at)
  {
    var h = WebhookDeliveryHistory.Create("exec-1", "wf-1", "DRH-1", url, new List<string> { "hr" });
    h.RegisterAttempt(1, true, 200, null, null, at.AddSeconds(-1), at);
    return h;
  }

  private static WebhookDeliveryHistory Failed(string url, DateTime at, int attempts)
  {
    var h = WebhookDeliveryHistory.Create("exec-2", "wf-2", "DRH-2", url, new List<string> { "hr", "fin" });
    for (var i = 1; i <= attempts; i++)
      h.RegisterAttempt(i, false, 500, "erro", null, at.AddSeconds(-1), at);
    return h;
  }

  private void SetupQuery(List<WebhookDeliveryHistory> deliveries)
    => _repo.QueryAsync(Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<string?>(),
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(deliveries);

  [Fact]
  public async Task Report_EmptyDeliveries_ReturnsZeroed()
  {
    SetupQuery(new List<WebhookDeliveryHistory>());
    var handler = new GetWebhookDeliveryReportQueryHandler(_repo);

    var res = await handler.Handle(new GetWebhookDeliveryReportQuery(null, null), CancellationToken.None);

    Assert.Equal(0, res.TotalDeliveries);
    Assert.Equal(0, res.Delivered);
    Assert.Equal(0, res.Failed);
    Assert.Equal(0m, res.AverageAttempts);
    Assert.Empty(res.ByStatus);
    Assert.Empty(res.ByEndpoint);
    Assert.Empty(res.RecentFailures);
  }

  [Fact]
  public async Task Report_MixedDeliveries_AggregatesByStatusEndpointAndFailures()
  {
    var now = DateTime.UtcNow;
    var deliveries = new List<WebhookDeliveryHistory>
    {
      Delivered("http://a", now.AddMinutes(-3)),
      Delivered("http://a", now.AddMinutes(-2)),
      Failed("http://b", now.AddMinutes(-1), attempts: 2),
    };
    SetupQuery(deliveries);
    var handler = new GetWebhookDeliveryReportQueryHandler(_repo);

    var res = await handler.Handle(new GetWebhookDeliveryReportQuery(now.AddDays(-1), now), CancellationToken.None);

    Assert.Equal(3, res.TotalDeliveries);
    Assert.Equal(2, res.Delivered);
    Assert.Equal(1, res.Failed);
    // (1 + 1 + 2) / 3 = 1.33
    Assert.Equal(1.33m, res.AverageAttempts);

    // ByStatus ordenado por contagem desc: Delivered(2) antes de Failed(1).
    Assert.Equal("Delivered", res.ByStatus[0].Status);
    Assert.Equal(2, res.ByStatus[0].Count);
    Assert.Equal("Failed", res.ByStatus[1].Status);
    Assert.Equal(1, res.ByStatus[1].Count);

    var endpointA = res.ByEndpoint.First(e => e.WebhookUrl == "http://a");
    Assert.Equal(2, endpointA.Deliveries);
    Assert.Equal(2, endpointA.Delivered);
    Assert.Equal(0, endpointA.Failed);
    var endpointB = res.ByEndpoint.First(e => e.WebhookUrl == "http://b");
    Assert.Equal(1, endpointB.Failed);
    Assert.Equal(2m, endpointB.AverageAttempts);

    var failure = Assert.Single(res.RecentFailures);
    Assert.Equal("http://b", failure.WebhookUrl);
    Assert.Equal(2, failure.TotalAttempts);
    Assert.Equal(500, failure.LastStatusCode);
    Assert.Equal(2, failure.Projects.Count);
  }
}
