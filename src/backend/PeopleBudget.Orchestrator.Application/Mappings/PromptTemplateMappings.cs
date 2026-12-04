using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class PromptTemplateMappings
{
  public static PromptTemplateDto ToDto(this PromptTemplate template) => new(
    template.Id.Value.ToString(),
    template.Name,
    template.DisplayName,
    template.Content,
    template.Version,
    template.Description,
    template.GroupBy,
    template.Tooltip,
    template.CreatedBy.ToString(),
    template.UpdatedBy?.ToString(),
    template.IsActive,
    template.CreatedAt,
    template.UpdatedAt)
  { ProjectId = template.ProjectId };
}
