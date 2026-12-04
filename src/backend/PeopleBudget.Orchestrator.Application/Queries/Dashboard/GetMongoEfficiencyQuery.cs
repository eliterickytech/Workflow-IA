using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.Application.Queries.Dashboard;

public sealed record GetMongoEfficiencyQuery(DateTime? From, DateTime? To) : IRequest<MongoEfficiencyDashboard>;
public sealed class GetMongoEfficiencyQueryHandler(IMongoReviewService reviews)
  : IRequestHandler<GetMongoEfficiencyQuery, MongoEfficiencyDashboard>
{
  public Task<MongoEfficiencyDashboard> Handle(GetMongoEfficiencyQuery request, CancellationToken ct)
  {
    var now = DateTime.UtcNow;
    return reviews.DashboardAsync(request.From?.ToUniversalTime() ?? now.AddDays(-30), request.To?.ToUniversalTime() ?? now, ct);
  }
}
