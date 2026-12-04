using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// Anexos da issue para analise: a lista vem no <c>jira_get_issue</c> e o download grava na pasta da
/// atividade. O token do usuario so vai para o host do cadastro, nunca para a URL que o JSON traz.
/// </summary>
public class JiraAttachmentsTests : IDisposable
{
  private const string Host = "https://jira.example.com";

  private readonly string _repoRoot =
    Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"pb-jira-att-{Guid.NewGuid():N}")).FullName;

  public void Dispose()
  {
    try { Directory.Delete(_repoRoot, recursive: true); }
    catch (IOException) { }
  }

  private static JiraIssueService Service(Func<HttpRequestMessage, HttpResponseMessage> responder)
  {
    var caller = Substitute.For<ICallerJiraTrackerCredentials>();
    caller.GetForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(new CallerJiraTrackerCredential(Host, "pat"));
    return new JiraIssueService(
      Substitute.For<IMcpServerRepository>(), new HttpClient(new StubHandler(responder)),
      Substitute.For<IConfiguration>(), Substitute.For<ISecretProtector>(),
      Substitute.For<ILogger<JiraIssueService>>(), caller);
  }

  private static HttpResponseMessage Bytes(byte[] content)
    => new(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };

  private static JiraAttachmentDto Attachment(string id = "10500", string name = "tela erro.png", long size = 4, string mime = "image/png")
    => new(id, name, mime, size, "2026-10-01", "Ana");

  [Fact]
  public async Task GetIssue_ListaOsAnexos()
  {
    var service = Service(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent("""
        { "key": "RIC-1", "fields": { "summary": "S", "attachment": [
          { "id": "10500", "filename": "tela.png", "mimeType": "image/png", "size": 2048, "created": "2026-10-01", "author": { "displayName": "Ana" },
            "content": "https://outro-host.example/secure/attachment/10500/tela.png" } ] } }
        """, Encoding.UTF8, "application/json")
    });

    var issue = await service.GetIssueAsync("RIC-1");

    Assert.Equal(new JiraAttachmentDto("10500", "tela.png", "image/png", 2048, "2026-10-01", "Ana"), Assert.Single(issue.Attachments!));
  }

  [Fact]
  public async Task Download_UsaOHostDoCadastroEOIdDoAnexo()
  {
    HttpRequestMessage? captured = null;
    var service = Service(req => { captured = req; return Bytes([1, 2, 3, 4]); });

    var content = await service.DownloadAttachmentAsync(Attachment(), 1024);

    Assert.Equal($"{Host}/secure/attachment/10500/tela%20erro.png", captured!.RequestUri!.AbsoluteUri);
    Assert.Equal("Bearer", captured.Headers.Authorization!.Scheme);
    Assert.Equal([1, 2, 3, 4], content.Content);
  }

  [Fact]
  public async Task Download_AnexoAcimaDoLimitePeloCadastro_NemComeca()
  {
    var called = false;
    var service = Service(_ => { called = true; return Bytes([1]); });

    await Assert.ThrowsAsync<DomainException>(() => service.DownloadAttachmentAsync(Attachment(size: 5000), 1024));
    Assert.False(called);
  }

  [Fact]
  public async Task Download_ConteudoMaiorQueOLimite_ParaNoMeio()
  {
    var service = Service(_ => Bytes(new byte[2048]));

    await Assert.ThrowsAsync<DomainException>(() => service.DownloadAttachmentAsync(Attachment(size: 10), 1024));
  }

  [Fact]
  public async Task Download_IdQueNaoEhNumero_EhRecusado()
    => await Assert.ThrowsAsync<DomainException>(() =>
      Service(_ => Bytes([1])).DownloadAttachmentAsync(Attachment(id: "../../admin"), 1024));

  [Theory]
  [InlineData("relatorio.pdf", "relatorio.pdf")]
  [InlineData("..\\..\\.ai\\hooks\\x.dll", "x.dll")]
  [InlineData("../segredo.txt", "segredo.txt")]
  [InlineData("a:b*c?.png", "a_b_c_.png")]
  [InlineData("...", "anexo")]
  public void NomeDoArquivo_NuncaEscolheODiretorio(string original, string expected)
    => Assert.Equal(expected, JiraAttachmentStore.SafeFileName(original));

  [Fact]
  public async Task Store_GravaNaPastaDaAtividadeDoProjetoAtivo()
  {
    var projectId = Guid.NewGuid();
    var repoRoot = Substitute.For<IRepoRootResolver>();
    repoRoot.Resolve().Returns(_repoRoot);
    var currentUser = Substitute.For<ICurrentUserService>();
    currentUser.ActiveProjectId.Returns(projectId);
    var projects = Substitute.For<IProjectRepository>();
    projects.GetByIdAsync(new ProjectId(projectId), Arg.Any<CancellationToken>())
      .Returns(Project.Create("HR", "hr-peoplebudget", "", Guid.NewGuid()));

    var (relative, absolute) = await new JiraAttachmentStore(repoRoot, currentUser, projects)
      .SaveAsync("RIC-1", "10500", "tela.png", [9, 9], CancellationToken.None);

    Assert.Equal("data/hr-peoplebudget/out/RIC-1/anexos/10500-tela.png", relative);
    Assert.Equal([9, 9], await File.ReadAllBytesAsync(absolute));
  }

  [Fact]
  public async Task Tool_BaixaSoAsImagensPedidasEDizOQueFicouDeFora()
  {
    var jira = Substitute.For<IJiraIssueService>();
    jira.GetIssueAsync("RIC-1", Arg.Any<CancellationToken>()).Returns(new JiraIssueDto(
      "RIC-1", "S", null, null, null,
      Attachments:
      [
        Attachment("1", "tela.png", 10),
        Attachment("2", "planilha.xlsx", 10, "application/vnd.ms-excel"),
        Attachment("3", "video.png", JiraTools.MaxAttachmentBytes + 1),
      ]));
    jira.DownloadAttachmentAsync(default!, default, default).ReturnsForAnyArgs(ci =>
      new JiraAttachmentContent(ci.Arg<JiraAttachmentDto>(), [1, 2]));
    var store = Substitute.For<IJiraAttachmentStore>();
    store.SaveAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(ci =>
      ($"data/x/out/RIC-1/anexos/{ci.ArgAt<string>(1)}", $"C:/repo/{ci.ArgAt<string>(1)}"));

    var json = await new JiraTools(jira, store).DownloadAttachmentsAsync("RIC-1", "1,3,99", imagesOnly: true);

    using var document = JsonDocument.Parse(json);
    var root = document.RootElement;
    Assert.Equal(1, root.GetProperty("downloaded").GetInt32());
    Assert.Equal("1", root.GetProperty("files")[0].GetProperty("id").GetString());
    var skipped = root.GetProperty("skipped").EnumerateArray().Select(s => s.GetProperty("id").GetString()).ToList();
    Assert.Equal(["99", "3"], skipped);
    await jira.Received(1).DownloadAttachmentAsync(Arg.Is<JiraAttachmentDto>(a => a.Id == "1"), Arg.Any<long>(), Arg.Any<CancellationToken>());
  }

  private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
      => Task.FromResult(responder(request));
  }
}
