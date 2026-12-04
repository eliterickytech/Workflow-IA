using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SpecAssistant;

/// <summary>Salva (upsert) o rascunho de refinamento — Salvar manual e autosave.
/// Resolve o documento existente por id ou por (issueKey, mode) antes de gravar.</summary>
public record SaveSpecRefinementCommand(
  Guid? Id, string? IssueKey, ESpecRefinementMode Mode,
  IReadOnlyList<SpecMessageDto> Conversation, string Artifact,
  int Certainty, bool Ready, string? TrackerDescriptionHash, Guid UserId,
  Guid? CliSessionId = null, string? CliTool = null, string? CliArtifactHash = null)
  : IRequest<SpecRefinementDto>;

public sealed class SaveSpecRefinementCommandHandler
  : IRequestHandler<SaveSpecRefinementCommand, SpecRefinementDto>
{
  private readonly ISpecRefinementRepository _refinements;
  private readonly IUserRepository _users;
  private readonly ICurrentUserService _currentUser;

  public SaveSpecRefinementCommandHandler(
    ISpecRefinementRepository refinements,
    IUserRepository users,
    ICurrentUserService currentUser)
  {
    _refinements = refinements;
    _users = users;
    _currentUser = currentUser;
  }

  public async Task<SpecRefinementDto> Handle(SaveSpecRefinementCommand request, CancellationToken cancellationToken)
  {
    var issueKey = string.IsNullOrWhiteSpace(request.IssueKey)
      ? null
      : request.IssueKey.Trim().ToUpperInvariant();

    var spec = request.Id is { } id ? await _refinements.GetByIdAsync(id, cancellationToken) : null;
    spec ??= issueKey is not null
      ? await _refinements.GetByIssueAsync(issueKey, request.Mode, cancellationToken)
      : null;
    var isNew = spec is null;
    spec ??= new SpecRefinement { CreatedBy = request.UserId };

    if (isNew)
      spec.SquadId = await ResolveAuthorSquadAsync(request.UserId, cancellationToken);

    spec.IssueKey = issueKey;
    spec.Mode = request.Mode;
    spec.Certainty = Math.Clamp(request.Certainty, 0, 100);
    spec.Ready = request.Ready;
    spec.Artifact = request.Artifact ?? string.Empty;
    spec.Conversation = request.Conversation
      .Select(m => new SpecMessage { Role = m.Role, Content = m.Content, At = m.At })
      .ToList();
    spec.Documents = spec.Mode == ESpecRefinementMode.Technical
      ? SplitDocuments(spec.Artifact)
      : SplitBusinessSections(spec.Artifact);
    if (!string.IsNullOrWhiteSpace(request.TrackerDescriptionHash))
    {
      spec.TrackerDescriptionHash = request.TrackerDescriptionHash;
      spec.TrackerSyncedAt = DateTime.UtcNow;
    }
    if (request.CliSessionId is { } cliSessionId)
    {
      spec.CliSessionId = cliSessionId;
      spec.CliTool = request.CliTool;
      spec.CliArtifactHash = request.CliArtifactHash;
    }
    spec.UpdatedBy = request.UserId;

    await _refinements.UpsertAsync(spec, cancellationToken);
    return spec.ToDto();
  }

  /// <summary>
  /// Equipe do autor no projeto ativo da sessao (RIC-235), atribuida SO no nascimento do
  /// documento. Um refinamento nao troca de dona porque outra pessoa da equipe salvou um
  /// turno — isso mudaria o dono da sessao no meio da conversa.
  ///
  /// <para>Usa o projeto ATIVO do token, e nao <c>spec.ProjectId</c>, porque este ultimo
  /// nunca chega a ser preenchido pelo fluxo de gravacao. Sem membership no projeto ativo,
  /// cai no primeiro membership com squad; sem squad alguma, devolve null e o refinamento
  /// nasce sem equipe (visivel apenas a quem nao tem corte de visao).</para>
  /// </summary>
  private async Task<Guid?> ResolveAuthorSquadAsync(Guid userId, CancellationToken ct)
  {
    if (userId == Guid.Empty) return null;

    var author = await _users.GetByIdAsync(new UserId(userId), ct);
    if (author is null) return null;

    var membership = _currentUser.ActiveProjectId is Guid projectId
      ? author.MembershipByProject(new ProjectId(projectId))
      : null;

    membership ??= author.Projects.FirstOrDefault(p => p.SquadIds.Count > 0);

    return membership?.SquadIds.FirstOrDefault()?.Value;
  }

  /// <summary>
  /// Extrai do refinamento de NEGOCIO os dois documentos que viram arquivo: os cenarios
  /// de teste e os criterios de aceite (RIC-233).
  ///
  /// <para>O artefato de negocio e um documento unico com secoes — ao contrario do
  /// tecnico, que ja vem com marcadores <c>&lt;!-- arquivo: X --&gt;</c>. Fatiar por
  /// secao aqui preserva o artefato inteiro para a publicacao no tracker, que continua
  /// mandando a descricao completa.</para>
  ///
  /// <para>O casamento ignora emoji, acento e caixa porque o titulo e escrito pela IA a
  /// partir do template (<c>## ✅ Critérios de Aceite</c>), e exigir a forma exata
  /// deixaria de achar a secao ao primeiro ajuste de template.</para>
  /// </summary>
  private static SpecDocuments? SplitBusinessSections(string artifact)
  {
    if (string.IsNullOrWhiteSpace(artifact))
      return null;

    var acceptance = ExtractSection(artifact, "criterios de aceite");
    var scenarios = ExtractSection(artifact, "cenarios de teste");

    if (acceptance is null && scenarios is null)
      return null;

    return new SpecDocuments { AcceptanceCriteria = acceptance, RequirementsBdd = scenarios };
  }

  /// <summary>
  /// Devolve o corpo da secao de titulo equivalente, ate o proximo titulo de mesmo nivel
  /// ou o fim do documento. Null quando a secao nao existe ou esta vazia.
  /// </summary>
  private static string? ExtractSection(string artifact, string title)
  {
    var lines = artifact.Split('\n');
    var start = -1;

    for (var i = 0; i < lines.Length; i++)
    {
      if (!lines[i].TrimStart().StartsWith("##", StringComparison.Ordinal))
        continue;

      if (start < 0 && Normalize(lines[i]).Contains(title, StringComparison.Ordinal))
      {
        start = i + 1;
        continue;
      }

      if (start >= 0)
      {
        var body = string.Join('\n', lines[start..i]).Trim();
        return body.Length > 0 ? body : null;
      }
    }

    if (start < 0)
      return null;

    var tail = string.Join('\n', lines[start..]).Trim();
    return tail.Length > 0 ? tail : null;
  }

  /// <summary>Minusculas sem acento e sem caracteres fora do alfabeto, para o titulo
  /// casar mesmo com emoji e formatacao.</summary>
  private static string Normalize(string value)
  {
    var decomposed = value.Normalize(NormalizationForm.FormD);
    var builder = new StringBuilder(decomposed.Length);

    foreach (var c in decomposed)
    {
      if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
        continue;
      if (char.IsLetter(c) || char.IsWhiteSpace(c))
        builder.Append(char.ToLowerInvariant(c));
    }

    return builder.ToString();
  }

  /// <summary>
  /// Marcador de documento do pacote SDD, nas DUAS formas.
  ///
  /// <para>O template pede <c>&lt;!-- arquivo: X --&gt;</c>, mas a IA escreve
  /// <c>&lt;!-- file: X --&gt;</c> — levantado em 09/08/2026: dos 8 refinamentos
  /// tecnicos no banco, ZERO usam a forma em portugues e todos usam a inglesa. O
  /// resultado era `documents` com os quatro campos nulos, sem ninguem perceber,
  /// porque nada consumia a separacao ate a RIC-233.</para>
  ///
  /// <para>Aceitar as duas resolve os refinamentos ja gravados sem exigir republicacao,
  /// e nao depende de a IA passar a obedecer o template.</para>
  /// </summary>
  internal const string DocumentMarkerPattern = @"(?i)<!--\s*(?:arquivo|file):\s*(.+?)\s*-->";

  /// <summary>
  /// Titulo de abertura de cada documento do pacote — <c>#&#32;Spec - ISSUE: ...</c>.
  ///
  /// <para>E o corte que funciona no dado REAL. Levantado em 09/08/2026 sobre os 8
  /// refinamentos do banco: o titulo esta em todos, o marcador nem sempre.</para>
  ///
  /// <para><b>Nao exige inicio de linha.</b> O primeiro documento costuma vir grudado no
  /// marcador — <c>&lt;!-- FILE: spec.md --&gt;# Spec - ISSUE: ...</c> — e ancorar em
  /// <c>^</c> perdia justamente a `spec`, deixando 6 dos 7 refinamentos com plan/tasks/
  /// progress e sem o primeiro documento.</para>
  /// </summary>
  internal const string DocumentTitlePattern = @"(?im)^\s*(?:<!--.*?-->)?\s*#\s+(T[eé]cnico|Refinamento T[eé]cnico|Spec|Plan|Tasks?|Progress)\b";

  /// <summary>
  /// Separa o pacote SDD em documentos.
  ///
  /// <para>Tenta primeiro pelo MARCADOR, que e explicito e nao depende de o texto do
  /// titulo bater. Sem marcador, cai no TITULO de abertura.</para>
  ///
  /// <para>A ordem importa: o marcador e a intencao declarada e vale mais que a inferencia
  /// pelo texto. O titulo existe porque a IA ignora o marcador na maior parte das vezes —
  /// depender so dele deixaria 7 de 8 refinamentos sem separacao, que era o estado ate
  /// aqui.</para>
  /// </summary>
  private static SpecDocuments? SplitDocuments(string artifact)
  {
    if (string.IsNullOrWhiteSpace(artifact))
      return null;

    var byMarker = SplitBy(artifact, Regex.Matches(artifact, DocumentMarkerPattern));
    if (byMarker is not null)
      return byMarker;

    return SplitBy(artifact, Regex.Matches(artifact, DocumentTitlePattern), keepHeading: true);
  }

  /// <summary>
  /// Fatia o artefato nas posicoes casadas, mapeando cada trecho para o campo do
  /// documento. Devolve null quando nenhum trecho foi reconhecido — o chamador entao
  /// tenta a outra estrategia.
  /// </summary>
  /// <param name="keepHeading">Quando true, o proprio titulo entra no conteudo: ele
  /// abre o documento e some-lo fora deixaria o arquivo materializado sem cabecalho.</param>
  private static SpecDocuments? SplitBy(string artifact, MatchCollection matches, bool keepHeading = false)
  {
    if (matches.Count == 0)
      return null;

    var docs = new SpecDocuments();
    var found = false;

    for (var i = 0; i < matches.Count; i++)
    {
      var start = keepHeading ? matches[i].Index : matches[i].Index + matches[i].Length;
      var end = i + 1 < matches.Count ? matches[i + 1].Index : artifact.Length;
      var content = artifact[start..end].Trim();

      if (content.Length == 0)
        continue;

      var name = matches[i].Groups[1].Value.ToLowerInvariant();

      if (name.Contains("tecnico") || name.Contains("técnico")) { docs.Technical = content; found = true; }
      else if (name.Contains("plan")) { docs.Plan = content; found = true; }
      else if (name.Contains("task")) { docs.Tasks = content; found = true; }
      else if (name.Contains("progress")) { docs.Progress = content; found = true; }
      else if (name.Contains("spec")) { docs.Spec = content; found = true; }
    }

    return found ? docs : null;
  }
}
