using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Rag;

public record IndexDocumentCommand(IndexDocumentRequest Request)
  : IRequest<IndexDocumentResponse>;
