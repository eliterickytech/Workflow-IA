using System.Security.Cryptography;
using System.Text;

namespace PeopleBudget.Orchestrator.Shared.Text;

/// <summary>
/// Forma canonica de um texto para comparacao por hash (RIC-63, RIC-280): sem BOM, fim de
/// linha LF e sem quebras sobrando no final. E a UNICA definicao de "mesmo conteudo" que o
/// sincronizador de catalogos, o renderizador do AGENTS.md e o hook de sessao usam.
///
/// <para>Vive no Shared porque e consumida por tres processos distintos: a API (familias de
/// sync e renderizador), os hooks (<c>ma-hooks.dll</c>, que compara o AGENTS.md local com a
/// versao do banco) e os testes. Antes a regra morava so na Infrastructure, e o hook teria
/// que copia-la — duas implementacoes do mesmo hash e a divergencia aparece como
/// "arquivo desatualizado" sem ninguem ter mudado nada.</para>
/// </summary>
public static class CanonicalContent
{
  private const char Bom = '﻿';

  /// <summary>Normaliza o texto (BOM, fim de linha e quebras finais) sem calcular hash.</summary>
  public static string Canonicalize(string? content)
  {
    if (string.IsNullOrEmpty(content))
      return string.Empty;

    var text = content;

    if (text.Length > 0 && text[0] == Bom)
      text = text[1..];

    text = text.Replace("\r\n", "\n").Replace("\r", "\n");

    return text.TrimEnd('\n');
  }

  /// <summary>SHA-256 em hexadecimal minusculo do conteudo canonicalizado.</summary>
  public static string Hash(string? content)
  {
    var bytes = Encoding.UTF8.GetBytes(Canonicalize(content));
    return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
  }
}
