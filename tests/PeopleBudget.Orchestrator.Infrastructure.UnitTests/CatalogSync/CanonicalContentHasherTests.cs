using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

// RIC-63 T08: o hash canonico ignora BOM/EOL/newline-final para que diferencas
// de encoding entre arquivo e DB nao gerem drift falso, mas distingue conteudo real.
public class CanonicalContentHasherTests
{
  private readonly CanonicalContentHasher _hasher = new();

  [Fact]
  public void Bom_DoesNotChangeHash()
  {
    var noBom = "# Skill\ncontent";
    var withBom = "﻿" + noBom;
    Assert.Equal(_hasher.ComputeHash(noBom), _hasher.ComputeHash(withBom));
  }

  [Fact]
  public void CrlfAndLf_HashTheSame()
  {
    Assert.Equal(_hasher.ComputeHash("a\r\nb\r\nc"), _hasher.ComputeHash("a\nb\nc"));
  }

  [Fact]
  public void LoneCr_HashesAsLf()
  {
    Assert.Equal(_hasher.ComputeHash("a\rb"), _hasher.ComputeHash("a\nb"));
  }

  [Fact]
  public void TrailingNewlines_AreIgnored()
  {
    Assert.Equal(_hasher.ComputeHash("body"), _hasher.ComputeHash("body\n\n"));
  }

  [Fact]
  public void DifferentContent_ProducesDifferentHash()
  {
    Assert.NotEqual(_hasher.ComputeHash("a"), _hasher.ComputeHash("b"));
  }

  [Fact]
  public void NonAscii_IsPreservedAndDeterministic()
  {
    var accented = "café ção descrição";
    Assert.Equal(_hasher.ComputeHash(accented), _hasher.ComputeHash(accented));
    Assert.NotEqual(_hasher.ComputeHash(accented), _hasher.ComputeHash("cafe cao descricao"));
  }

  [Fact]
  public void NullAndEmpty_HashConsistently()
  {
    var empty = _hasher.ComputeHash("");
    Assert.Equal(empty, _hasher.ComputeHash(null));
    Assert.Equal(64, empty.Length);
  }
}
