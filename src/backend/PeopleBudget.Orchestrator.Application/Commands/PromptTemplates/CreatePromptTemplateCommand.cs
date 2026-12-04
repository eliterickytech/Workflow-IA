using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.PromptTemplates;

public record CreatePromptTemplateCommand(CreatePromptTemplateRequest Request, Guid CreatedBy)
  : IRequest<PromptTemplateDto>;
