using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.API.Controllers.Sync;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Navegador read-only de diretorios do PortalAdmin. Puro filesystem, sem Mongo e sem
// rede. Navega a maquina inteira: a pasta padrao de abertura NAO e um limite — sobe ate
// a raiz de uma unidade e, dali, ate "Este computador" (lista de unidades). Subpastas
// inexistentes retornam 404.
[Collection("Integration")]
public class FileSystemControllerTests
{
  private readonly HttpClient _client;

  public FileSystemControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  private async Task<DirectoryListingDto> Browse(string? path = null)
  {
    var url = path is null ? "/api/filesystem/browse" : "/api/filesystem/browse?path=" + Uri.EscapeDataString(path);
    var response = await _client.GetAsync(url);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var listing = await response.Content.ReadFromJsonAsync<DirectoryListingDto>();
    Assert.NotNull(listing);
    return listing!;
  }

  [Fact]
  public async Task Browse_Default_ReturnsListing()
  {
    var listing = await Browse();

    Assert.False(string.IsNullOrWhiteSpace(listing.Root));
    Assert.False(string.IsNullOrWhiteSpace(listing.Path));
    Assert.NotNull(listing.Entries);
  }

  [Fact]
  public async Task Browse_NonExistentAbsolutePath_ReturnsNotFound()
  {
    var start = await Browse();
    var target = Path.Combine(start.Path, "__pb_dir_inexistente__");

    var response = await _client.GetAsync(
      "/api/filesystem/browse?path=" + Uri.EscapeDataString(target));

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task Browse_AboveDefaultStart_IsNotClamped()
  {
    var start = await Browse();
    Assert.NotNull(start.Parent);

    var parent = await Browse(start.Parent);

    // Antes o backend "grampeava" de volta a raiz; agora navega livremente para cima.
    Assert.Equal(Path.GetFullPath(start.Parent!), parent.Path);
    Assert.NotEqual(start.Path, parent.Path);
  }

  [Fact]
  public async Task Browse_DriveRoot_ParentIsDrivesToken()
  {
    var start = await Browse();
    var driveRoot = Path.GetPathRoot(start.Path);
    Assert.False(string.IsNullOrEmpty(driveRoot));

    var listing = await Browse(driveRoot);

    Assert.Equal(FileSystemController.DrivesToken, listing.Parent);
  }

  [Fact]
  public async Task Browse_DrivesToken_ListsDrivesWithNoParent()
  {
    var listing = await Browse(FileSystemController.DrivesToken);

    Assert.Null(listing.Parent);
    Assert.NotEmpty(listing.Entries);
    Assert.All(listing.Entries, e => Assert.True(Path.IsPathRooted(e.Path)));
  }
}
