using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class SpecRefinementMappings
{
  /// <summary>Projeta o aggregate SpecRefinement no DTO de leitura da tela.</summary>
  public static SpecRefinementDto ToDto(this SpecRefinement s) => new(
    s.Id, s.IssueKey, (int)s.Mode, (int)s.Status, s.Certainty, s.Ready,
    s.Conversation.Select(m => new SpecMessageDto(m.Role, m.Content, m.At)).ToList(),
    s.Artifact,
    s.Version.ToString(),
    s.Publications.Count,
    s.Publications.Select(p => new SpecPublicationDto(
      p.Version.ToString(), p.PublishedAt, p.PublishedByName, p.Certainty, p.PendingCount)).ToList(),
    s.Publications.LastOrDefault()?.TrackerUrl,
    s.TrackerDescriptionHash,
    s.UpdatedAt,
    s.CliSessionId,
    s.CliTool,
    s.CliArtifactHash);
}
