using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Roles;

public record ListRolesQuery(bool? IsActive = null, Guid? ProjectId = null) : IRequest<IReadOnlyList<RoleDto>>;
