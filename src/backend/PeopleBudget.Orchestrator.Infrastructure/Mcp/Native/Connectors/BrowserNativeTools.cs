using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

/// <summary>Automacao de navegador implementada em C# sobre CDP, sem Playwright/Node.</summary>
public sealed class BrowserNativeTools(NativeConnectorServices services, NativeBrowserStore browsers, NativeFileAccess files) : NativeConnectorToolSet("playwright")
{
  public static readonly string[] Names = ["browser_navigate", "browser_snapshot", "browser_click", "browser_type", "browser_take_screenshot", "browser_evaluate", "browser_wait_for", "browser_close", "browser_resize", "browser_console_messages", "browser_handle_dialog", "browser_emulate_media", "browser_file_upload", "browser_drop", "browser_find", "browser_fill_form", "browser_press_key", "browser_navigate_back", "browser_network_requests", "browser_network_request", "browser_drag", "browser_hover", "browser_select_option", "browser_tabs"];
  private IReadOnlyList<NativeMcpTool>? _tools;
  public override IReadOnlyList<NativeMcpTool> Tools => _tools ??= CreateCatalog();
  public static IReadOnlyList<NativeMcpTool> CreateCatalog() => Names.Select(name => new NativeMcpTool(name,
    "Navegador nativo C#/CDP: " + name + ". Use referencias da ultima browser_snapshot. O navegador e exclusivo do usuario/projeto. browser_evaluate executa Javascript da pagina, sem Node ou API Playwright.", Schema, ConnectorKey: "playwright")).ToArray();
  private const string Schema = """
    {"type":"object","properties":{"url":{"type":"string"},"ref":{"type":"string"},"selector":{"type":"string"},"element":{"type":"string"},"text":{"type":"string"},"value":{"type":"string"},"function":{"type":"string"},"expression":{"type":"string"},"key":{"type":"string"},"button":{"type":"string","enum":["left","right","middle"]},"width":{"type":"integer","minimum":200,"maximum":7680},"height":{"type":"integer","minimum":200,"maximum":4320},"accept":{"type":"boolean"},"promptText":{"type":"string"},"colorScheme":{"type":"string","enum":["light","dark","no-preference"]},"media":{"type":"string"},"paths":{"type":"array","items":{"type":"string"}},"fields":{"type":"array","items":{"type":"object","properties":{"ref":{"type":"string"},"selector":{"type":"string"},"value":{}}}},"values":{"type":"array","items":{"type":"string"}},"startRef":{"type":"string"},"endRef":{"type":"string"},"action":{"type":"string","enum":["list","new","select","close"]},"index":{"type":"integer","minimum":0},"targetId":{"type":"string"},"requestId":{"type":"string"},"time":{"type":"number","minimum":0,"maximum":60},"timeout":{"type":"integer","minimum":1,"maximum":60000},"fullPage":{"type":"boolean"},"type":{"type":"string","enum":["png","jpeg"]}}}
    """;

  public override async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    if (!Handles(toolName)) throw new DomainException("Ferramenta de navegador desconhecida.");
    var s = await services.OpenAsync(Key, ct); var a = Arguments(arguments);
    if (toolName == "browser_close") { browsers.Close(s.UserId, s.ProjectId); return "{\"closed\":true}"; }
    var browser = await browsers.GetAsync(s.UserId, s.ProjectId, s.Server.Environment.GetValueOrDefault("NATIVE_BROWSER_EXECUTABLE"), ct);
    await browser.Operation.WaitAsync(ct);
    try
    {
      browser.LastUsed = DateTime.UtcNow;
      object? result;
      switch (toolName)
      {
        case "browser_navigate":
          var url = Required(a, "url");
          if (url != "about:blank" && (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))) throw new DomainException("Navegacao exige URL HTTP/HTTPS.");
          browser.Refs.Clear(); result = await browser.Connection.CallAsync("Page.navigate", new { url }, ct);
          await Ready(browser, ct); break;
        case "browser_navigate_back":
          var history = await browser.Connection.CallAsync("Page.getNavigationHistory", new { }, ct);
          var index = history.GetProperty("currentIndex").GetInt32();
          if (index <= 0) throw new DomainException("Nao ha pagina anterior no historico.");
          result = await browser.Connection.CallAsync("Page.navigateToHistoryEntry", new { entryId = history.GetProperty("entries")[index - 1].GetProperty("id").GetInt32() }, ct);
          browser.Refs.Clear(); await Ready(browser, ct); break;
        case "browser_snapshot": result = await Snapshot(browser, ct); break;
        case "browser_find":
          var expression = "Array.from(document.querySelectorAll(" + JsonSerializer.Serialize(Text(a, "selector") ?? "body *") + ")).filter(e=>" +
            (Text(a, "text") is { } text ? "(e.innerText||e.textContent||'').includes(" + JsonSerializer.Serialize(text) + ")" : "true") + ").slice(0,100).map(e=>({tag:e.tagName,text:(e.innerText||e.textContent||'').slice(0,500),id:e.id,role:e.getAttribute('role')}))";
          result = await browser.EvaluateAsync(expression, ct); break;
        case "browser_evaluate":
          var function = Text(a, "function"); result = await browser.EvaluateAsync(function is null ? Required(a, "expression") : "(" + function + ")()", ct); break;
        case "browser_click": case "browser_hover":
          var point = await Point(browser, a, ct);
          await browser.Connection.CallAsync("Input.dispatchMouseEvent", new { type = "mouseMoved", point.x, point.y }, ct);
          if (toolName == "browser_click")
          {
            var button = Text(a, "button") ?? "left";
            await browser.Connection.CallAsync("Input.dispatchMouseEvent", new { type = "mousePressed", point.x, point.y, button, clickCount = 1 }, ct);
            await browser.Connection.CallAsync("Input.dispatchMouseEvent", new { type = "mouseReleased", point.x, point.y, button, clickCount = 1 }, ct);
          }
          result = new { completed = true }; break;
        case "browser_type": result = await SetValue(browser, a, Required(a, "text", "value"), ct); break;
        case "browser_fill_form":
          var fields = a["fields"]?.AsArray() ?? throw new DomainException("Informe fields.");
          foreach (var field in fields) await SetValue(browser, field!.AsObject(), field["value"]?.ToString() ?? "", ct);
          result = new { completed = true, fields = fields.Count }; break;
        case "browser_select_option":
          var values = a["values"]?.AsArray().Select(v => v!.ToString()).ToArray() ?? [Required(a, "value")];
          result = await ElementCall(browser, a, "function(values){for(const o of this.options)o.selected=values.includes(o.value);this.dispatchEvent(new Event('input',{bubbles:true}));this.dispatchEvent(new Event('change',{bubbles:true}));return Array.from(this.selectedOptions).map(o=>o.value);}", [values], ct); break;
        case "browser_press_key":
          var parts = Required(a, "key").Split('+'); var key = parts[^1];
          var modifiers = parts.Take(parts.Length - 1).Sum(p => p switch { "Alt" => 1, "Control" or "ControlOrMeta" => 2, "Meta" => 4, "Shift" => 8, _ => throw new DomainException("Modificador de teclado desconhecido.") });
          if (Text(a, "ref", "selector") is not null) await ElementCall(browser, a, "function(){this.focus();}", [], ct);
          var code = key switch { "Enter" => 13, "Tab" => 9, "Escape" => 27, "Backspace" => 8, "Delete" => 46, "ArrowDown" => 40, "ArrowUp" => 38, "ArrowLeft" => 37, "ArrowRight" => 39, _ => key.Length == 1 ? (int)char.ToUpperInvariant(key[0]) : 0 };
          if (code == 0) throw new DomainException("Tecla nao suportada.");
          await browser.Connection.CallAsync("Input.dispatchKeyEvent", new { type = "keyDown", key, modifiers, windowsVirtualKeyCode = code, text = (modifiers & 7) != 0 ? "" : key == "Enter" ? "\r" : key.Length == 1 ? key : "" }, ct);
          result = await browser.Connection.CallAsync("Input.dispatchKeyEvent", new { type = "keyUp", key, modifiers, windowsVirtualKeyCode = code }, ct); break;
        case "browser_resize": result = await browser.Connection.CallAsync("Emulation.setDeviceMetricsOverride", new { width = Integer(a, "width", 1280), height = Integer(a, "height", 800), deviceScaleFactor = 1, mobile = false }, ct); break;
        case "browser_emulate_media": result = await browser.Connection.CallAsync("Emulation.setEmulatedMedia", new { media = Text(a, "media") ?? "", features = new[] { new { name = "prefers-color-scheme", value = Text(a, "colorScheme") ?? "no-preference" } } }, ct); break;
        case "browser_handle_dialog": result = await browser.Connection.CallAsync("Page.handleJavaScriptDialog", new { accept = a["accept"]?.GetValue<bool>() ?? false, promptText = Text(a, "promptText") ?? "" }, ct); break;
        case "browser_take_screenshot":
          var format = Text(a, "type") ?? "png";
          var image = await browser.Connection.CallAsync("Page.captureScreenshot", new { format, captureBeyondViewport = a["fullPage"]?.GetValue<bool>() ?? false }, ct);
          result = new { mimeType = format == "png" ? "image/png" : "image/jpeg", encoding = "base64", data = image.GetProperty("data").GetString() }; break;
        case "browser_console_messages": result = browser.Connection.Events.Where(e => e.GetProperty("method").GetString() is "Runtime.consoleAPICalled" or "Runtime.exceptionThrown").Select(e => e.GetProperty("params")).ToArray(); break;
        case "browser_network_requests": result = browser.Connection.Events.Where(e => e.GetProperty("method").GetString() == "Network.requestWillBeSent").Select(e => {
          var p = e.GetProperty("params"); var request = p.GetProperty("request");
          return new { requestId = p.GetProperty("requestId").GetString(), url = request.GetProperty("url").GetString(), method = request.GetProperty("method").GetString() }; }).ToArray(); break;
        case "browser_network_request": result = await browser.Connection.CallAsync("Network.getResponseBody", new { requestId = Required(a, "requestId") }, ct); break;
        case "browser_file_upload": case "browser_drop":
          var input = new List<string>();
          foreach (var path in a["paths"]?.AsArray() ?? throw new DomainException("Informe paths.")) input.Add(await files.AuthorizeAsync(s, path!.ToString(), ct));
          var obj = await ElementObject(browser, a, ct);
          result = await browser.Connection.CallAsync("DOM.setFileInputFiles", new { objectId = obj, files = input }, ct); break;
        case "browser_drag":
          var from = await Point(browser, new JsonObject { ["ref"] = Required(a, "startRef") }, ct);
          var target = await Point(browser, new JsonObject { ["ref"] = Required(a, "endRef") }, ct);
          await browser.Connection.CallAsync("Input.dispatchMouseEvent", new { type = "mouseMoved", from.x, from.y }, ct);
          await browser.Connection.CallAsync("Input.dispatchMouseEvent", new { type = "mousePressed", from.x, from.y, button = "left", clickCount = 1 }, ct);
          await browser.Connection.CallAsync("Input.dispatchMouseEvent", new { type = "mouseMoved", target.x, target.y, button = "left", buttons = 1 }, ct);
          result = await browser.Connection.CallAsync("Input.dispatchMouseEvent", new { type = "mouseReleased", target.x, target.y, button = "left", clickCount = 1 }, ct); break;
        case "browser_wait_for":
          var timeout = Math.Min(Integer(a, "timeout", 30000), 60000); var until = DateTime.UtcNow.AddMilliseconds(timeout);
          if (a["time"] is not null) { await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(a["time"]!.GetValue<double>(), 0, 60)), ct); result = new { completed = true }; break; }
          var condition = Text(a, "text") is { } expected ? "(document.body?.innerText||'').includes(" + JsonSerializer.Serialize(expected) + ")" : "document.querySelector(" + JsonSerializer.Serialize(Required(a, "selector")) + ")!==null";
          while (!(await browser.EvaluateAsync(condition, ct)).GetBoolean())
          { if (DateTime.UtcNow >= until) throw new DomainException("Tempo de espera excedido no navegador."); await Task.Delay(200, ct); }
          result = new { completed = true }; break;
        case "browser_tabs":
          var action = Text(a, "action") ?? "list";
          if (action == "new")
          {
            var created = await browser.Connection.CallAsync("Target.createTarget", new { url = "about:blank" }, ct); await browser.SelectTabAsync(created.GetProperty("targetId").GetString()!, ct);
          }
          else if (action == "select")
          {
            var pages = (await browser.TabsAsync(ct)).Where(t => t?["type"]?.ToString() == "page").ToArray();
            var tab = Text(a, "targetId") ?? (Integer(a, "index", -1) is var tabIndex && tabIndex >= 0 && tabIndex < pages.Length ? pages[tabIndex]!["id"]!.ToString() : throw new DomainException("Informe index ou targetId da aba."));
            await browser.SelectTabAsync(tab, ct);
          }
          else if (action == "close")
          {
            var pages = (await browser.TabsAsync(ct)).Where(t => t?["type"]?.ToString() == "page").ToArray();
            var tab = Text(a, "targetId") ?? (a["index"] is null ? browser.TargetId : Integer(a, "index", -1) is var closeIndex && closeIndex >= 0 && closeIndex < pages.Length ? pages[closeIndex]!["id"]!.ToString() : throw new DomainException("Indice da aba invalido."));
            if (!pages.Any(p => p!["id"]?.ToString() == tab)) throw new DomainException("Aba nao pertence a este navegador.");
            if (pages.Length == 1) { browsers.Close(s.UserId, s.ProjectId); return "{\"closed\":true}"; }
            await browser.Connection.CallAsync("Target.closeTarget", new { targetId = tab }, ct);
            if (tab == browser.TargetId) await browser.SelectTabAsync(pages.First(p => p!["id"]!.ToString() != tab)!["id"]!.ToString(), ct);
          }
          else if (action != "list") throw new DomainException("Acao de aba invalida.");
          result = (await browser.TabsAsync(ct)).Where(t => t?["type"]?.ToString() == "page").Select((t, i) => new { index = i, targetId = t!["id"]?.ToString(), title = t["title"]?.ToString(), url = t["url"]?.ToString(), current = t["id"]?.ToString() == browser.TargetId }).ToArray(); break;
        default: throw new DomainException("Operacao de navegador nao implementada.");
      }
      return JsonSerializer.Serialize(result);
    }
    finally { browser.LastUsed = DateTime.UtcNow; browser.Operation.Release(); }
  }

  private static async Task<object> Snapshot(NativeBrowser browser, CancellationToken ct)
  {
    var tree = await browser.Connection.CallAsync("Accessibility.getFullAXTree", new { }, ct); browser.Refs.Clear();
    var nodes = tree.GetProperty("nodes").EnumerateArray().Where(n => !n.GetProperty("ignored").GetBoolean() && n.TryGetProperty("backendDOMNodeId", out _)).ToArray();
    var output = nodes.Take(2000).Select(n => {
      var reference = "e" + n.GetProperty("backendDOMNodeId").GetInt32(); browser.Refs[reference] = n.GetProperty("backendDOMNodeId").GetInt32();
      return new { @ref = reference, role = n.TryGetProperty("role", out var r) && r.TryGetProperty("value", out var rv) ? rv.ToString() : "", name = n.TryGetProperty("name", out var name) && name.TryGetProperty("value", out var nv) ? nv.ToString() : "" };
    }).ToArray();
    return new { nodes = output, truncated = nodes.Length > 2000 };
  }
  private static async Task<string> ElementObject(NativeBrowser browser, JsonObject a, CancellationToken ct)
  {
    if (Text(a, "ref") is { } reference)
    {
      if (!browser.Refs.TryGetValue(reference, out var backendNodeId)) throw new DomainException("Referencia expirada ou inexistente. Execute browser_snapshot.");
      var node = await browser.Connection.CallAsync("DOM.resolveNode", new { backendNodeId }, ct);
      return node.GetProperty("object").GetProperty("objectId").GetString()!;
    }
    var selector = Required(a, "selector");
    var result = await browser.Connection.CallAsync("Runtime.evaluate", new { expression = "document.querySelector(" + JsonSerializer.Serialize(selector) + ")", returnByValue = false }, ct);
    return result.GetProperty("result").TryGetProperty("objectId", out var id) ? id.GetString()! : throw new DomainException("Elemento nao encontrado.");
  }
  private static async Task<JsonElement> ElementCall(NativeBrowser b, JsonObject a, string function, object[] values, CancellationToken ct)
  {
    var objectId = await ElementObject(b, a, ct);
    var result = await b.Connection.CallAsync("Runtime.callFunctionOn", new { objectId, functionDeclaration = function, arguments = values.Select(value => new { value }), returnByValue = true, awaitPromise = true, userGesture = true }, ct);
    if (result.TryGetProperty("exceptionDetails", out _)) throw new DomainException("Falha ao interagir com elemento. Atualize browser_snapshot.");
    return result.GetProperty("result").TryGetProperty("value", out var value) ? value.Clone() : JsonSerializer.SerializeToElement(new { completed = true });
  }
  private static async Task<object> SetValue(NativeBrowser browser, JsonObject a, string text, CancellationToken ct)
  {
    return await ElementCall(browser, a, "function(value){this.focus();if(this.isContentEditable)this.textContent=value;else {const d=Object.getOwnPropertyDescriptor(Object.getPrototypeOf(this),'value');if(d?.set)d.set.call(this,value);else this.value=value;}this.dispatchEvent(new Event('input',{bubbles:true}));this.dispatchEvent(new Event('change',{bubbles:true}));return true;}", [text], ct);
  }
  private static async Task<(double x, double y)> Point(NativeBrowser browser, JsonObject a, CancellationToken ct)
  {
    var rectangle = await ElementCall(browser, a, "function(){this.scrollIntoView({block:'center'});const r=this.getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2};}", [], ct);
    return (rectangle.GetProperty("x").GetDouble(), rectangle.GetProperty("y").GetDouble());
  }
  private static int Integer(JsonObject a, string name, int fallback) => a[name] is null ? fallback : int.Parse(a[name]!.ToString(), System.Globalization.CultureInfo.InvariantCulture);
  private static async Task Ready(NativeBrowser browser, CancellationToken ct)
  {
    for (var i = 0; i < 50; i++)
    {
      try { if ((await browser.EvaluateAsync("document.readyState", ct)).GetString() is "interactive" or "complete") return; }
      catch (DomainException) { }
      await Task.Delay(100, ct);
    }
    throw new DomainException("Pagina ainda nao ficou pronta; consulte browser_snapshot antes de interagir.");
  }
}
