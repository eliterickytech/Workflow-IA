using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Rag;

public record ReindexDocumentKnowledgeCommand(ReindexDocumentKnowledgeRequest Request)
  : IRequest<ReindexDocumentKnowledgeResponse>;

