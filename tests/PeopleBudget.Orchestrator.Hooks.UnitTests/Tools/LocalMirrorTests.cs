using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// RIC-240: o espelho passou a viver na home do usuario para ter o MESMO escopo do estado da
/// execucao ativa. Enquanto ele era por raiz de repositorio, atividade iniciada no repo
/// principal e continuada num worktree perdia o espelho no caminho.
/// </summary>
public class LocalMirrorTests
{
  /// <summary>
  /// O bug original, reproduzido: duas raizes diferentes, mesmo usuario, mesma ISSUE. Antes
  /// da RIC-240 o segundo <c>Load</c> devolvia documento vazio e o <c>start-step</c> recusava
  /// com "atividade nao iniciada".
  /// </summary>
  [Fact]
  public void DuasRaizes_MesmaHome_EnxergamOMesmoEspelho()
  {
    var home = NewDir();
    var raizA = NewDir();
    var raizB = NewDir();
    try
    {
      var naRaizA = new LocalMirror(new StubPaths(raizA), home);
      var naRaizB = new LocalMirror(new StubPaths(raizB), home);

      naRaizA.Save("RIC-240", new JsonObject { ["execution_id"] = "exec-1" });

      Assert.Equal("exec-1", naRaizB.Load("RIC-240")["execution_id"]?.GetValue<string>());
      Assert.Equal(naRaizA.PathFor("RIC-240"), naRaizB.PathFor("RIC-240"));
    }
    finally
    {
      Drop(home); Drop(raizA); Drop(raizB);
    }
  }

  [Fact]
  public void EspelhoLegado_EAdotadoNaLeitura()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      SeedLegacy(raiz, "RIC-240", "{\"execution_id\":\"exec-legado\"}");
      var mirror = new LocalMirror(new StubPaths(raiz), home);

      Assert.Equal("exec-legado", mirror.Load("RIC-240")["execution_id"]?.GetValue<string>());
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  /// <summary>Adocao e SO leitura: o arquivo antigo nao e apagado nem sincronizado.</summary>
  [Fact]
  public void AposSalvar_LegadoPermaneceIntocadoEOTNovoPassaAValer()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      var legado = SeedLegacy(raiz, "RIC-240", "{\"execution_id\":\"exec-legado\"}");
      var mirror = new LocalMirror(new StubPaths(raiz), home);

      mirror.Save("RIC-240", new JsonObject { ["execution_id"] = "exec-novo" });

      Assert.Equal("exec-novo", mirror.Load("RIC-240")["execution_id"]?.GetValue<string>());
      Assert.Contains("exec-legado", File.ReadAllText(legado));
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  [Fact]
  public void ExistindoOsDois_ONovoVence()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      SeedLegacy(raiz, "RIC-240", "{\"execution_id\":\"exec-legado\"}");
      var mirror = new LocalMirror(new StubPaths(raiz), home);
      mirror.Save("RIC-240", new JsonObject { ["execution_id"] = "exec-novo" });

      Assert.Equal("exec-novo", mirror.Load("RIC-240")["execution_id"]?.GetValue<string>());
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  [Fact]
  public void SemNenhumDosDois_DevolveDocumentoVazio()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      Assert.Empty(new LocalMirror(new StubPaths(raiz), home).Load("RIC-240"));
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  [Fact]
  public void ArquivoCorrompido_DegradaParaVazio()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      var mirror = new LocalMirror(new StubPaths(raiz), home);
      var path = mirror.PathFor("RIC-240");
      Directory.CreateDirectory(Path.GetDirectoryName(path)!);
      File.WriteAllText(path, "nao e json");

      Assert.Empty(mirror.Load("RIC-240"));
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  [Fact]
  public void Save_CriaODiretorioQuandoFalta()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      var mirror = new LocalMirror(new StubPaths(raiz), home);

      mirror.Save("RIC-240", new JsonObject { ["issue"] = "RIC-240" });

      Assert.True(File.Exists(mirror.PathFor("RIC-240")));
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  [Fact]
  public void PathFor_UsaAHomeENaoARaizDoRepositorio()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      var path = new LocalMirror(new StubPaths(raiz), home).PathFor("RIC-240");

      Assert.StartsWith(home, path, StringComparison.Ordinal);
      Assert.DoesNotContain(raiz, path, StringComparison.Ordinal);
      Assert.EndsWith("RIC-240.json", path, StringComparison.Ordinal);
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  /// <summary>
  /// RIC-260: com sessao resolvida, o espelho desce para <c>users/{userId}</c> — o mesmo
  /// escopo que o <c>active-execution.json</c> ja tinha. Enquanto ficou na raiz da home, o
  /// tracking de uma conta era visivel e sobrescrivivel pelas outras contas da maquina.
  /// </summary>
  [Fact]
  public void ComSessao_OEspelhoFicaSobAPastaDoUsuario()
  {
    var home = NewDir();
    var raiz = NewDir();
    var userId = Guid.NewGuid();
    try
    {
      var path = new LocalMirror(new StubPaths(raiz), home, new StubSessions(userId)).PathFor("RIC-260");

      Assert.Contains(Path.Combine("users", userId.ToString("D")), path, StringComparison.Ordinal);
      Assert.EndsWith("RIC-260.json", path, StringComparison.Ordinal);
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  /// <summary>
  /// Duas contas na mesma maquina nao compartilham espelho. Este e o vazamento que a
  /// segregacao fecha.
  /// </summary>
  [Fact]
  public void DuasContas_NaoEnxergamOEspelhoUmaDaOutra()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      var daAna = new LocalMirror(new StubPaths(raiz), home, new StubSessions(Guid.NewGuid()));
      var doBento = new LocalMirror(new StubPaths(raiz), home, new StubSessions(Guid.NewGuid()));

      daAna.Save("RIC-260", new JsonObject { ["execution_id"] = "exec-da-ana" });

      Assert.Empty(doBento.Load("RIC-260"));
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  /// <summary>
  /// Encerrada a atividade, o rastro local sai do disco — o historico dela passa a viver na
  /// API.
  /// </summary>
  [Fact]
  public void Delete_RemoveOEspelhoDoUsuario()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      var mirror = new LocalMirror(new StubPaths(raiz), home, new StubSessions(Guid.NewGuid()));
      mirror.Save("RIC-260", new JsonObject { ["execution_id"] = "exec-1" });

      mirror.Delete("RIC-260");

      Assert.Empty(mirror.Load("RIC-260"));
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  /// <summary>
  /// O <c>Delete</c> varre TODOS os caminhos conhecidos. Deixar o legado para tras faria o
  /// <c>Load</c> seguinte adota-lo e ressuscitar como ativa uma atividade ja encerrada.
  /// </summary>
  [Fact]
  public void Delete_TambemApagaOEspelhoLegado()
  {
    var home = NewDir();
    var raiz = NewDir();
    try
    {
      var legado = SeedLegacy(raiz, "RIC-260", "{\"execution_id\":\"exec-legado\"}");
      var mirror = new LocalMirror(new StubPaths(raiz), home, new StubSessions(Guid.NewGuid()));

      mirror.Delete("RIC-260");

      Assert.False(File.Exists(legado));
      Assert.Empty(mirror.Load("RIC-260"));
    }
    finally
    {
      Drop(home); Drop(raiz);
    }
  }

  private static string SeedLegacy(string raiz, string issue, string json)
  {
    var path = Path.Combine(raiz, "data", "hr-peoplebudget", "out", issue, "tracking.json");
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, json);
    return path;
  }

  private static string NewDir()
  {
    var dir = Path.Combine(Path.GetTempPath(), $"pb-ric240-{Guid.NewGuid():N}");
    Directory.CreateDirectory(dir);
    return dir;
  }

  private static void Drop(string dir)
  {
    try { Directory.Delete(dir, recursive: true); } catch (Exception) { }
  }

  private sealed class StubPaths(string root) : IProjectPaths
  {
    public string Root => root;
    public string Slug => "hr-peoplebudget";
  }

  /// <summary>Sessao resolvida para um usuario fixo, sem tocar o ambiente nem o disco.</summary>
  /// <param name="userId">Dono da sessao.</param>
  private sealed class StubSessions(Guid userId) : IUserSessionReader
  {
    public UserSessionResolution Resolve()
      => new(new UserSession(userId, "jwt", null, null, "mem://sessao"), "sessao de teste");

    public string? GetValidToken() => "jwt";
  }
}
