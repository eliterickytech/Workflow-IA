using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using WinFormsApp = System.Windows.Forms;

namespace PeopleBudget.Orchestrator.Desktop;

public partial class MainWindow : System.Windows.Window
{
  #region P/Invoke (dark title bar + remove icon)

  [DllImport("dwmapi.dll", SetLastError = true)]
  private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
  private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

  [DllImport("user32.dll", SetLastError = true)]
  private static extern int GetWindowLong(IntPtr hwnd, int index);
  [DllImport("user32.dll", SetLastError = true)]
  private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);
  [DllImport("user32.dll")]
  private static extern bool SetWindowPos(IntPtr hwnd, IntPtr hwndAfter, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")]
  private static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

  private const int GWL_EXSTYLE = -20;
  private const int WS_EX_DLGMODALFRAME = 0x0001;
  private const uint SWP_NOMOVE = 0x0002;
  private const uint SWP_NOSIZE = 0x0001;
  private const uint SWP_NOZORDER = 0x0004;
  private const uint SWP_FRAMECHANGED = 0x0020;
  private const uint WM_SETICON = 0x0080;
  private const int ICON_SMALL = 0;
  private const int ICON_BIG = 1;

  #endregion

  private WinFormsApp.NotifyIcon? _tray;

  public MainWindow()
  {
    InitializeComponent();

    Loaded += MainWindow_Loaded;
    Closing += MainWindow_Closing;
    StateChanged += MainWindow_StateChanged;

    SourceInitialized += (_, _) =>
    {
      var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;

      // (1) Barra do Windows em dark mode (independente do tema do SO)
      int dark = 1;
      DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

      // (2a) Esconde o icone da titlebar via flag de "dialog frame".
      var ex = GetWindowLong(hwnd, GWL_EXSTYLE);
      SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_DLGMODALFRAME);
      SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
        SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);

      // (2b) Backup: zera os icones SMALL e BIG explicitamente. Windows 11
      //      pode ignorar a flag DLGMODALFRAME em alguns casos.
      SendMessage(hwnd, WM_SETICON, ICON_SMALL, IntPtr.Zero);
      SendMessage(hwnd, WM_SETICON, ICON_BIG, IntPtr.Zero);
    };
  }

  private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
  {
    InitializeTrayIcon();

    // Sequencia de bootstrap: o texto substitui o anterior conforme o
    // sistema avanca (aparece/desaparece, sem log historico).
    void Report(string msg)
    {
      Dispatcher.Invoke(() => SplashStatus.Text = msg);
    }

    var ok = await ApiBootstrap.BootstrapAsync(Report);
    if (!ok)
    {
      Report("A API local nao iniciou. Verifique os logs.");
      SplashProgress.Visibility = System.Windows.Visibility.Collapsed;
      return;
    }

    if (!await EnsureBaseRuntimeAsync(Report))
      return;

    Report("Verificando o WebView2 Runtime...");
    if (!await WebView2Runtime.EnsureInstalledAsync(Report))
    {
      Report("WebView2 Runtime ausente. Instale-o e reabra o app.");
      SplashProgress.Visibility = System.Windows.Visibility.Collapsed;
      return;
    }

    Report("Inicializando navegador embarcado...");
    var userDataDir = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      "MultiAgentes", "Orchestrator", "WebView2");

    var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataDir);
    await WebView.EnsureCoreWebView2Async(env);

    Report("Carregando o Portal Admin...");
    WebView.CoreWebView2.Navigate($"{ApiLifetime.ApiBaseUrl}/onboarding");

    WebView.NavigationCompleted += (_, _) =>
    {
      Splash.Visibility = System.Windows.Visibility.Collapsed;
      WebView.Visibility = System.Windows.Visibility.Visible;
    };
  }

  /// <summary>
  /// Barra a subida quando falta .NET 9 SDK ou Node na maquina: sao eles que as CLIs de
  /// agente e o build dos repositorios do ecossistema usam, e sem isso o Portal abriria
  /// para um ambiente incapaz de executar atividade. Roda antes do WebView2 para o
  /// usuario nao esperar o boot inteiro so para ser barrado no fim.
  ///
  /// True quando pode seguir — inclusive quando a consulta ao preflight foi
  /// inconclusiva, caso em que o gate do Portal ainda tem a palavra.
  /// </summary>
  private async Task<bool> EnsureBaseRuntimeAsync(Action<string> report)
  {
    var verdict = await BaseRuntimePreflight.CheckAsync(report);
    if (verdict.Missing.Count == 0)
      return true;

    report(BaseRuntimePreflight.BlockedMessage(verdict.Missing));
    SplashProgress.Visibility = System.Windows.Visibility.Collapsed;
    return false;
  }

  #region Systray (minimizar para a bandeja)

  private void InitializeTrayIcon()
  {
    // Atribuicoes explicitas em vez de object initializer — o Icon ambiguo
    // entre System.Drawing.Icon e Window.Icon e resolvido pelo nome do alvo
    // da atribuicao no NotifyIcon.
    _tray = new WinFormsApp.NotifyIcon();
    _tray.Visible = false;
    _tray.Text = "Multi Agentes Orchestrator";
    _tray.Icon = BuildTrayIcon();

    _tray.DoubleClick += (_, _) => RestoreFromTray();

    var menu = new WinFormsApp.ContextMenuStrip();
    menu.Items.Add("Abrir", null, (_, _) => RestoreFromTray());
    menu.Items.Add(new WinFormsApp.ToolStripSeparator());
    menu.Items.Add("Sair", null, (_, _) =>
    {
      _tray!.Visible = false;
      System.Windows.Application.Current.Shutdown();
    });
    _tray.ContextMenuStrip = menu;
  }

  /// <summary>Renderiza a marca oficial (DrawingImage BrandLogoImage, a mesma
  /// do splash) para um icone 32x32 usado na bandeja. Fonte unica de verdade,
  /// sem depender de um .ico empacotado.</summary>
  private static System.Drawing.Icon BuildTrayIcon()
  {
    var logo = (System.Windows.Media.DrawingImage)System.Windows.Application.Current
      .FindResource("BrandLogoImage");

    const int size = 32;
    var visual = new System.Windows.Media.DrawingVisual();
    using (var dc = visual.RenderOpen())
    {
      dc.DrawImage(logo, new System.Windows.Rect(0, 0, size, size));
    }

    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
      size, size, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
    rtb.Render(visual);

    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
    using var ms = new MemoryStream();
    encoder.Save(ms);
    ms.Position = 0;

    using var bmp = new System.Drawing.Bitmap(ms);
    return System.Drawing.Icon.FromHandle(bmp.GetHicon());
  }

  private void MainWindow_StateChanged(object? sender, EventArgs e)
  {
    if (WindowState == WindowState.Minimized)
    {
      Hide();
      if (_tray != null) _tray.Visible = true;
    }
  }

  private void RestoreFromTray()
  {
    if (_tray != null) _tray.Visible = false;
    Show();
    WindowState = WindowState.Maximized;
    Activate();
  }

  #endregion

  private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
  {
    // Encerra o backend sidecar. O Program.Main tambem chama KillBackend apos
    // app.Run() retornar, e o Job Object garante o kill mesmo em crash.
    ApiLifetime.KillBackend();
    _tray?.Dispose();
    _tray = null;
  }
}
