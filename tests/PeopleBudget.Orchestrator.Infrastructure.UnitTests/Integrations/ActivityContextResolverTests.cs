using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

/// <summary>
/// O contexto da atividade e lido com o PAT **do usuario dono da execucao**. Antes vinha de uma
/// credencial de nivel integracao (`mcp_servers.apiKey`) — uma unica para todos: a acao de
/// qualquer pessoa sairia no nome do dono do PAT e o historico da issue mentiria sobre quem fez
/// o que (RIC-133).
/// </summary>
public class ActivityContextResolverTests
{
  private readonly IJiraIssueReader _issues = Substitute.For<IJiraIssueReader>();

  private ActivityContextResolver Sut()
    => new(_issues, NullLogger<ActivityContextResolver>.Instance);

  private static JiraIssueContext Issue(string key = "DRH-1")
    => new(key, "Titulo da issue", "Task", "Em andamento", "Descricao da issue",
      new List<JiraCommentItem>
      {
        new("Maria", "primeiro comentario", DateTime.UtcNow),
        new("Joao", "segundo comentario", DateTime.UtcNow),
      });

  /// <summary>
  /// RIC-227: contexto informado deixou de SUBSTITUIR a leitura da issue e passou a
  /// COMPLEMENTA-la. O disparo pelo Portal sempre manda a descricao da atividade, e o metodo
  /// saia ali mesmo — os comentarios nunca chegavam ao agente. So que o refinamento de
  /// negocio e publicado na descricao da issue e o SDD nos COMENTARIOS: sem eles, o Arquiteto
  /// nao reconhece uma especificacao que ja existe e reescreve tudo.
  /// </summary>
  [Fact]
  public async Task ResolveAsync_ComContextoInformado_AnexaOsComentariosDaIssue()
  {
    _issues.GetIssueAsync("user-1", "DRH-1", Arg.Any<CancellationToken>()).Returns(Issue());

    var result = await Sut().ResolveAsync("DRH-1 - titulo", "  contexto manual  ", "user-1");

    Assert.StartsWith("contexto manual", result);
    Assert.Contains("primeiro comentario", result);
    Assert.Contains("Maria", result);
  }

  /// <summary>Sem usuario dono nao ha PAT para ler a issue: segue so com o informado.</summary>
  [Fact]
  public async Task ResolveAsync_ComContextoInformadoESemUsuario_NaoConsultaOTracker()
  {
    var result = await Sut().ResolveAsync("DRH-1 - titulo", "contexto manual", null);

    Assert.Equal("contexto manual", result);
    await _issues.DidNotReceiveWithAnyArgs().GetIssueAsync(default!, default!);
  }

  /// <summary>Tracker fora do ar nao pode impedir a atividade de rodar — apenas desliga o
  /// aproveitamento do que ja foi publicado.</summary>
  [Fact]
  public async Task ResolveAsync_QuandoOTrackerFalha_SegueComOContextoInformado()
  {
    _issues.GetIssueAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns<JiraIssueContext?>(_ => throw new InvalidOperationException("tracker fora do ar"));

    var result = await Sut().ResolveAsync("DRH-1 - titulo", "contexto manual", "user-1");

    Assert.Equal("contexto manual", result);
  }

  /// <summary>Issue sem comentario nao pode acrescentar seccao vazia ao prompt.</summary>
  [Fact]
  public async Task ResolveAsync_ComIssueSemComentarios_MantemApenasOContextoInformado()
  {
    _issues.GetIssueAsync("user-1", "DRH-1", Arg.Any<CancellationToken>())
      .Returns(new JiraIssueContext("DRH-1", "t", "Task", "Aberta", "d", new List<JiraCommentItem>()));

    var result = await Sut().ResolveAsync("DRH-1 - titulo", "contexto manual", "user-1");

    Assert.Equal("contexto manual", result);
  }

  /// <summary>O PAT usado precisa ser o do dono da execucao, nao de outro usuario.</summary>
  [Fact]
  public async Task ResolveAsync_UsaOTrackerDoDonoDaExecucao()
  {
    _issues.GetIssueAsync("user-42", "DRH-1", Arg.Any<CancellationToken>()).Returns(Issue());

    var context = await Sut().ResolveAsync("DRH-1 - titulo", null, "user-42");

    Assert.Contains("Issue: DRH-1", context);
    Assert.Contains("Titulo da issue", context);
    Assert.Contains("Descricao da issue", context);
    Assert.Contains("Maria: primeiro comentario", context);
    await _issues.Received(1).GetIssueAsync("user-42", "DRH-1", Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// Sem usuario nao ha credencial legitima. Falhar aqui e obrigatorio: cair em qualquer
  /// credencial compartilhada e exatamente o que esta issue elimina.
  /// </summary>
  [Fact]
  public async Task ResolveAsync_SemDonoDaExecucao_FalhaEmVezDeUsarOutraCredencial()
  {
    var ex = await Assert.ThrowsAsync<DomainException>(
      () => Sut().ResolveAsync("DRH-1 - titulo", null, ownerUserId: null));

    Assert.Contains("usuario", ex.Message, StringComparison.OrdinalIgnoreCase);
    await _issues.DidNotReceiveWithAnyArgs().GetIssueAsync(default!, default!);
  }

  [Fact]
  public async Task ResolveAsync_SemChaveDeIssueNaAtividade_Falha()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => Sut().ResolveAsync("atividade sem chave", null, "user-1"));
  }

  /// <summary>
  /// Tracker nao configurado ou issue inacessivel: a mensagem tem que mandar o usuario para a
  /// Configuracao pessoal, e nao sugerir credencial de outro lugar.
  /// </summary>
  [Fact]
  public async Task ResolveAsync_QuandoOTrackerNaoRespondeIssue_FalhaApontandoAConfiguracao()
  {
    _issues.GetIssueAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((JiraIssueContext?)null);

    var ex = await Assert.ThrowsAsync<DomainException>(
      () => Sut().ResolveAsync("DRH-1 - titulo", null, "user-1"));

    Assert.Contains("Configuracao pessoal", ex.Message);
  }

  [Fact]
  public async Task ResolveAsync_ExtraiAChaveDaIssueDeQualquerPosicao()
  {
    _issues.GetIssueAsync("user-1", "DRHOPERACAO-548", Arg.Any<CancellationToken>())
      .Returns(Issue("DRHOPERACAO-548"));

    var context = await Sut().ResolveAsync("Ajuste na DRHOPERACAO-548 do painel", null, "user-1");

    Assert.Contains("Issue: DRHOPERACAO-548", context);
  }

  [Fact]
  public async Task ResolveAsync_LimitaOsComentariosIncluidos()
  {
    var muitos = new List<JiraCommentItem>();
    for (var i = 0; i < 10; i++) muitos.Add(new($"Autor{i}", $"comentario {i}", DateTime.UtcNow));
    _issues.GetIssueAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new JiraIssueContext("DRH-1", "T", null, null, "D", muitos));

    var context = await Sut().ResolveAsync("DRH-1 - titulo", null, "user-1");

    Assert.Contains("comentario 0", context);
    Assert.DoesNotContain("comentario 5", context);
  }
}
