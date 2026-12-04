using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.AskAi;

/// <summary>"Pergunte para IA" (RIC-20): retrieval por palavra-chave na base ->
/// geracao da resposta via CLI -> resposta + fontes citadas. Se nao houver
/// contexto, retorna estado "sem resposta" (nao alucina).</summary>
public record AskKnowledgeCommand(AskKnowledgeRequest Request) : IRequest<AskKnowledgeResponse>;
