using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

namespace PeopleBudget.Orchestrator.Application.Models.Integrations;

/// <summary>Entrada resolvida para o teste de conexao (PAT ja em claro).</summary>
public record ConnectionTestInput(
  string Kind,
  string Provider,
  string User,
  string? Host,
  string? Organization,
  string? Project,
  string Pat);
