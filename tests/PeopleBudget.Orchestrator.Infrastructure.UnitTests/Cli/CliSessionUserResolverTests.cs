using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Quem e o dono da sessao de CLI (RIC-136). O worker declara explicitamente de quem e a
/// execucao reivindicada; a API responde pelo usuario da requisicao. Se essa resposta vier
/// errada, o hook age com a identidade de outra pessoa.
/// </summary>
public class CliSessionUserResolverTests
{
  [Fact]
  public void ExecutionProjectScopeIsRestoredWithTheUserIdentity()
  {
    var resolver = new CliSessionUserResolver();
    var project = Guid.NewGuid();
    using (CliSessionUserScope.Begin(Guid.NewGuid(), project))
    {
      Assert.Equal(project, resolver.ResolveProjectId());
      using (CliSessionUserScope.Begin(Guid.NewGuid(), Guid.NewGuid()))
        Assert.NotEqual(project, resolver.ResolveProjectId());
      Assert.Equal(project, resolver.ResolveProjectId());
    }
    Assert.Null(resolver.ResolveProjectId());
  }

  private static IHttpContextAccessor AccessorFor(Guid? userId)
  {
    var context = new DefaultHttpContext();
    if (userId is { } id)
      context.User = new ClaimsPrincipal(
        new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString("D"))], "test"));
    return new HttpContextAccessor { HttpContext = context };
  }

  [Fact]
  public void Without_context_resolves_to_null()
    => Assert.Null(new CliSessionUserResolver().Resolve());

  [Fact]
  public void Resolves_from_http_claims()
  {
    var userId = Guid.NewGuid();

    Assert.Equal(userId, new CliSessionUserResolver(AccessorFor(userId)).Resolve());
  }

  [Fact]
  public void Ambient_scope_resolves_without_http_context()
  {
    var userId = Guid.NewGuid();

    using (CliSessionUserScope.Begin(userId))
      Assert.Equal(userId, new CliSessionUserResolver().Resolve());
  }

  /// <summary>
  /// O escopo do worker e mais especifico que qualquer contexto de requisicao: quando ele
  /// declarou o dono da execucao, essa resposta prevalece.
  /// </summary>
  [Fact]
  public void Ambient_scope_wins_over_http_claims()
  {
    var owner = Guid.NewGuid();
    var resolver = new CliSessionUserResolver(AccessorFor(Guid.NewGuid()));

    using (CliSessionUserScope.Begin(owner))
      Assert.Equal(owner, resolver.Resolve());
  }

  [Fact]
  public void Scope_restores_previous_value_on_dispose()
  {
    var outer = Guid.NewGuid();
    var inner = Guid.NewGuid();

    using (CliSessionUserScope.Begin(outer))
    {
      using (CliSessionUserScope.Begin(inner))
        Assert.Equal(inner, CliSessionUserScope.CurrentUserId);

      Assert.Equal(outer, CliSessionUserScope.CurrentUserId);
    }

    Assert.Null(CliSessionUserScope.CurrentUserId);
  }
}
