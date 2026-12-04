namespace PeopleBudget.Orchestrator.Application.DTOs;

public sealed record SpecMessageDto(string Role, string Content, DateTime At);

public sealed record SpecPublicationDto(
  string Version, DateTime PublishedAt, string? PublishedByName, int Certainty, int PendingCount);

public sealed record SpecRefinementDto(
  Guid Id, string? IssueKey, int Mode, int Status, int Certainty, bool Ready,
  List<SpecMessageDto> Conversation, string Artifact,
  string Version, int PublicationCount, List<SpecPublicationDto> Publications, string? TrackerUrl,
  string? TrackerDescriptionHash,
  DateTime UpdatedAt,
  Guid? CliSessionId = null, string? CliTool = null, string? CliArtifactHash = null);

/// <summary>Item da sidebar da tela Refinamento: status (Draft=1/Published=2),
/// isActive=false = cancelada, e sprint da issue para agrupamento.
///
/// <para><c>CreatedBy</c>/<c>CreatedByName</c> (RIC-235): desde que a lista passou a ser da
/// EQUIPE, ela contem trabalho de outras pessoas — e uma sessao sem autor visivel nao diz a
/// quem pertence.</para></summary>
public sealed record SpecSidebarItemDto(
  Guid Id, string? IssueKey, int Mode, int Status, int Certainty, bool Ready,
  bool IsActive, DateTime UpdatedAt, long? SprintId, string? SprintName, string? SprintState,
  Guid? CreatedBy = null, string? CreatedByName = null);
