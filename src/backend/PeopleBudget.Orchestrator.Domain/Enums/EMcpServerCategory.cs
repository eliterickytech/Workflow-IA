namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Catalog category of an MCP server (RIC-189). Shared servers are global
/// utilities visible to every project; ProjectSpecialist servers are meant to be
/// bound per project (credential and scope owned by the project). Independent from
/// the optional project assignment (ProjectId, RIC-87), which remains the binding.</summary>
public enum EMcpServerCategory
{
  Shared = 1,
  ProjectSpecialist = 2,

  /// <summary>Each user calls the server with their own token (PAT/API key) from
  /// Configuracao pessoal &gt; MCPs: nothing about it is shared between users.</summary>
  Personal = 3
}
