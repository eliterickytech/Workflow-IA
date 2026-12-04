namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Recursos explicitos do agente atual, sem descoberta de pastas ou credenciais.</summary>
public sealed record CliAgentResources(
  string Instructions,
  IReadOnlyList<CliSkillResource> Skills,
  IReadOnlyCollection<string>? AllowedTools = null);

/// <summary>Conteudo atual do Portal de uma skill autorizada, independente de copias no disco.</summary>
public sealed record CliSkillResource(string Name, string Description, string Content, IReadOnlyList<CliSkillAttachment> Attachments);

public sealed record CliSkillAttachment(string Path, string Content);

/// <summary>Identidade e caminhos do snapshot preparado para uma invocacao da CLI.</summary>
public sealed record CliPreparedContext(string Fingerprint, string ResourceManifest);
