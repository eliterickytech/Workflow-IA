using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using MessageBox = System.Windows.MessageBox;

namespace PeopleBudget.Orchestrator.Desktop;

/// <summary>
/// Garante o WebView2 Runtime ANTES de criar o WebView. Sem ele o
/// <see cref="CoreWebView2Environment"/> falha e nada renderiza (nem a Fase 0 do
/// preflight, que vive no SPA), entao a deteccao/instalacao e nativa (WPF), com o
/// bootstrapper evergreen empacotado ao lado do exe. A instalacao e per-user (sem admin).
/// </summary>
internal static class WebView2Runtime
{
  private const string SetupFileName = "MicrosoftEdgeWebView2Setup.exe";

  /// <summary>True quando o runtime esta pronto (ja instalado, ou instalado agora com
  /// a permissao do usuario). False quando ausente e nao foi possivel instalar.</summary>
  public static async Task<bool> EnsureInstalledAsync(Action<string> report)
  {
    if (IsInstalled())
      return true;

    var setup = Path.Combine(AppContext.BaseDirectory, SetupFileName);
    if (!File.Exists(setup))
    {
      ShowManualInstructions();
      return false;
    }

    var consent = MessageBox.Show(
      "O componente WebView2 Runtime, necessario para abrir o Multi Agentes, nao esta "
      + "instalado nesta maquina.\n\nInstalar agora? (nao requer administrador)",
      "WebView2 Runtime",
      MessageBoxButton.YesNo,
      MessageBoxImage.Question);

    if (consent != MessageBoxResult.Yes)
      return false;

    report("Instalando o WebView2 Runtime...");
    try
    {
      var psi = new ProcessStartInfo(setup, "/silent /install") { UseShellExecute = true };
      using var proc = Process.Start(psi);
      if (proc is null)
        return false;

      await proc.WaitForExitAsync();
    }
    catch (Exception ex)
    {
      MessageBox.Show(
        $"Falha ao instalar o WebView2 Runtime: {ex.Message}",
        "WebView2 Runtime", MessageBoxButton.OK, MessageBoxImage.Error);
      return false;
    }

    return IsInstalled();
  }

  /// <summary>Consulta a versao do runtime disponivel; a ausencia lanca
  /// <see cref="WebView2RuntimeNotFoundException"/>.</summary>
  private static bool IsInstalled()
  {
    try
    {
      return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString());
    }
    catch (WebView2RuntimeNotFoundException)
    {
      return false;
    }
    catch (Exception)
    {
      return false;
    }
  }

  private static void ShowManualInstructions()
  {
    MessageBox.Show(
      "O WebView2 Runtime nao esta instalado e o instalador nao foi encontrado no pacote. "
      + "Instale o 'Microsoft Edge WebView2 Runtime' (evergreen) e reabra o Multi Agentes.",
      "WebView2 Runtime", MessageBoxButton.OK, MessageBoxImage.Warning);
  }
}
