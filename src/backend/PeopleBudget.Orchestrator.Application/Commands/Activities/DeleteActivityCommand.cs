using MediatR;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

/// <summary>Hard-delete de uma activity. Usado para limpeza de smokes/testes;
/// nao remove executions associadas. Para uso operacional, soft-delete via
/// IsActive=false e o caminho preferido.</summary>
public record DeleteActivityCommand(string ActivityId) : IRequest<bool>;
