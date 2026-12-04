namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Listagem de diretorios para o seletor de pasta do PortalAdmin.
/// `Root` e a raiz virtual navegavel ("Este computador" / lista de unidades,
/// sentinela `FileSystemController.DrivesToken`) — o topo para onde o botao "Subir"
/// leva a partir da raiz de uma unidade. `RelativePath` e relativo a raiz do repo de
/// instrucoes (forward slashes), no mesmo formato usado em SubProject.RepoPath
/// (ex.: ../hr-peoplebudget-ui).</summary>
public record DirectoryListingDto(
  string Root,
  string Path,
  string RelativePath,
  string? Parent,
  List<DirectoryEntryDto> Entries);

public record DirectoryEntryDto(
  string Name,
  string Path,
  string RelativePath);
