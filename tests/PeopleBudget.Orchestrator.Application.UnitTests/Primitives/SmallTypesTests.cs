using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Primitives;

// Cobre value types/utilitarios pequenos da camada Application (0% de cobertura).

public class MCPToolAccessModeResolverTests
{
  [Theory]
  [InlineData("create_issue", null)]
  [InlineData(null, "update_work_item")]
  [InlineData("skill", "delete_branch")]
  [InlineData("write_file", null)]
  [InlineData(null, "commit_changes")]
  [InlineData("merge_pr", null)]
  [InlineData(null, "approve_pr")]
  [InlineData("push_branch", null)]
  [InlineData(null, "publish_package")]
  public void Resolve_WithMutatingKeyword_ReturnsWrite(string? skillName, string? toolName)
  {
    Assert.Equal("write", MCPToolAccessModeResolver.Resolve(skillName, toolName));
  }

  [Theory]
  [InlineData("find", "search_code")]
  [InlineData(null, null)]
  [InlineData("list_collections", "count")]
  public void Resolve_WithReadOnlyOrEmpty_ReturnsRead(string? skillName, string? toolName)
  {
    Assert.Equal("read", MCPToolAccessModeResolver.Resolve(skillName, toolName));
  }
}

public class PagedResultTests
{
  [Fact]
  public void TotalPages_RoundsUp()
  {
    var page = new PagedResult<string>(new List<string> { "a", "b" }, Total: 21, Page: 1, PageSize: 10);

    Assert.Equal(3, page.TotalPages);
    Assert.Equal(21, page.Total);
    Assert.Equal(2, page.Items.Count);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-1)]
  public void TotalPages_WhenPageSizeNonPositive_IsZero(int pageSize)
  {
    var page = new PagedResult<int>(new List<int>(), Total: 100, Page: 1, PageSize: pageSize);

    Assert.Equal(0, page.TotalPages);
  }
}

public class PasswordPolicyResultTests
{
  [Fact]
  public void Ok_IsValidWithNoErrors()
  {
    var result = PasswordPolicyResult.Ok();

    Assert.True(result.IsValid);
    Assert.Empty(result.Errors);
    Assert.Equal(string.Empty, result.FailedRulesCsv());
  }

  [Fact]
  public void Fail_CarriesErrorsAndBuildsCsv()
  {
    var result = PasswordPolicyResult.Fail(new[] { "too_short", "missing_digit" });

    Assert.False(result.IsValid);
    Assert.Equal(2, result.Errors.Count);
    Assert.Equal("too_short,missing_digit", result.FailedRulesCsv());
  }
}
