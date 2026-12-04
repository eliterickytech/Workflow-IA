using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Tool;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class ToolMappings
{
  public static ToolDto ToDto(this Tool tool) => new(
    tool.Id.Value.ToString(),
    tool.Name,
    tool.DisplayName,
    tool.Content,
    tool.CreatedBy.ToString(),
    tool.UpdatedBy?.ToString(),
    tool.IsActive,
    tool.CreatedAt,
    tool.UpdatedAt)
  {
    ProjectId = tool.ProjectId,
    WhenToUse = tool.WhenToUse ?? string.Empty,
    Example = tool.Example ?? string.Empty,
  };
}
