using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Skills;

public record CreateSkillCommand(CreateSkillRequest Request, Guid ActorUserId) : IRequest<SkillDto>;
