using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Roles;

public record GetRoleByIdQuery(string Id) : IRequest<RoleDto>;
