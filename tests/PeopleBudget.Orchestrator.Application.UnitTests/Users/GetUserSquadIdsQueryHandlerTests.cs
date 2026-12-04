using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using Xunit;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

/// <summary>RIC-181: squads do usuario (uniao dos memberships) para o escopo de dados
/// por squad. Vazio = usuario inexistente ou sem squad (nao ve nada).</summary>
public class GetUserSquadIdsQueryHandlerTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  private GetUserSquadIdsQueryHandler NewHandler() => new(_users);

  [Fact]
  public async Task Handle_ReturnsDistinctSquadsAcrossMemberships()
  {
    var squadA = Guid.NewGuid();
    var squadB = Guid.NewGuid();
    var m1 = UserProjectMembership.Create(new ProjectId(Guid.NewGuid()), "u@totvs.com.br", null, null, "U");
    m1.SetSquads(new[] { new SquadId(squadA) });
    var user = UserAggregate.CreateWithMembership(m1);
    var m2 = UserProjectMembership.Create(new ProjectId(Guid.NewGuid()), "u@totvs.com.br", null, null, "U");
    m2.SetSquads(new[] { new SquadId(squadA), new SquadId(squadB) });
    user.AddMembership(m2);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var result = await NewHandler().Handle(new GetUserSquadIdsQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(2, result.Count);
    Assert.Contains(squadA, result);
    Assert.Contains(squadB, result);
  }

  [Fact]
  public async Task Handle_WhenUserHasNoSquads_ReturnsEmpty()
  {
    var membership = UserProjectMembership.Create(new ProjectId(Guid.NewGuid()), "u@totvs.com.br", null, null, "U");
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .Returns(UserAggregate.CreateWithMembership(membership));

    var result = await NewHandler().Handle(new GetUserSquadIdsQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Empty(result);
  }

  [Fact]
  public async Task Handle_WhenUserMissing_ReturnsEmpty()
  {
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);

    var result = await NewHandler().Handle(new GetUserSquadIdsQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Empty(result);
  }
}
