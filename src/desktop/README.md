# PeopleBudget Orchestrator - shell desktop (WPF + WebView2)

Aplicacao desktop Windows que empacota o Portal Admin (frontend) + a API
(.NET 9) num executavel. O Desktop.exe e um **launcher fino**: ele sobe o
backend como **processo separado (sidecar)** carregado de `backend/build/`, e
exibe o Portal (servido pelo proprio backend a partir de `frontend/wwwroot/`)
dentro de uma janela WebView2.

Nem o repositorio do backend nem o do frontend precisam estar rodando: os dois
artefatos ja vao **compilados** ao lado do exe.

## Layout distribuido

```
<pasta do app>/
+-- PeopleBudget.Orchestrator.Desktop.exe   <- launcher (WPF + WebView2)
+-- backend/
|   +-- build/                              <- API publicada (self-contained)
|       +-- PeopleBudget.Orchestrator.API.exe
|       +-- *.dll + appsettings*.json + runtime .NET
+-- frontend/
    +-- wwwroot/                            <- build do frontend (index.html, assets)
```

- `backend/build/` e **self-contained**: traz o proprio runtime .NET 9. A
  maquina do usuario NAO precisa ter .NET instalado.
- `frontend/wwwroot/` fica como pasta ao lado do exe (nao e embutido dentro do
  binario), pra o backend servir como static files.

## Por que sidecar (processo separado)

- Backend e frontend viram artefatos compilados **independentes**, cada um na
  sua pasta - trocavel/atualizavel sem rebuildar o launcher.
- O launcher nao precisa referenciar os assemblies da API.
- Ciclo de vida controlado: um **Job Object** do Windows amarra o backend ao
  processo do desktop. Se o desktop fechar - inclusive por crash - o Windows
  mata o backend junto. Zero processo orfao segurando a porta 6678.

## Como funciona em runtime

1. Usuario abre o atalho **PeopleBudget Orchestrator**
2. WPF abre a janela com splash "Iniciando..."
3. `Program.Main` cria o Job Object; `MainWindow.Loaded` mata qualquer
   processo preso na porta 6678 e faz `Process.Start` de
   `backend/build/PeopleBudget.Orchestrator.API.exe` com:
   - `PEOPLEBUDGET_BUNDLED=true`
   - `PEOPLEBUDGET_WWWROOT=<app>/frontend/wwwroot`
   - `ASPNETCORE_URLS=http://127.0.0.1:6678`
   - `ASPNETCORE_ENVIRONMENT=Development`
4. Splash faz probe em `/health` ate responder 200 (timeout 20s)
5. Com a API no ar, sobe o **worker de execucao** de
   `backend/worker/PeopleBudget.Orchestrator.Worker.exe` com
   `PEOPLEBUDGET_BUNDLED=true` e `DOTNET_ENVIRONMENT=Development`, tambem
   amarrado ao Job Object. Worker preexistente e encerrado antes (roda codigo de
   outra sessao e disputaria a mesma fila). Falha aqui NAO aborta o bootstrap: o
   Portal continua navegavel, mas o splash avisa que as atividades ficarao na
   fila — desde a RIC-119 a API apenas ENFILEIRA
6. O splash consulta `GET /api/preflight` (Fase 0, anonima no bundle) e **barra a subida**
   se faltar **.NET 9 SDK** ou **Node 20+**: mostra os requisitos ausentes e nao navega
   para o Portal. A regra de deteccao vive na collection `prerequisites`, nao no launcher.
   O `webview2` fica fora desse gate — quem decide sobre ele e o `WebView2Runtime` no passo
   seguinte, que le a API do proprio runtime e sabe instalar. Consulta que falha nao barra:
   sem resposta nao ha prova de ausencia, e o `PreflightBootGate` do Portal ainda tem a
   palavra
7. WebView2 navega pra `http://127.0.0.1:6678/` - o backend serve o
   `index.html` do Portal via `UseStaticFiles + MapFallbackToFile`
8. Usuario ve o Portal Admin dentro da janela nativa
9. Ao fechar, `KillBackend()` encerra worker e API (e o Job Object garante o kill
   mesmo se o desktop crashar)

### Paridade com o `start-workflow-ai`

O pacote sobe o mesmo CONJUNTO que o utilitario de dev
[`src/scripts-utils/start-workflow-ai`](../scripts-utils/start-workflow-ai/); muda
so a forma, porque os modos sao diferentes:

| Componente | Desktop | start-workflow-ai |
|---|---|---|
| API | sidecar publicado, `backend/build` | `dotnet run` a partir dos fontes |
| Worker | sidecar publicado, `backend/worker` | `dotnet run` a partir dos fontes |
| Portal | estatico em `frontend/wwwroot`, servido pela API | vite dev na 5173 |
| ma-hooks | publish Native AOT, `hooks/` | publish Native AOT, `.ai/hooks/bin` |

Em dev a API e o worker rodam por `dotnet run` de proposito: o que vale ali e o
codigo editado, nao um binario publicado. Ja o ma-hooks e publicado nos
dois, porque em ambos os modos quem o consome sao processos externos, que leem o
binario do disco.

O pb-mcp saiu na RIC-253: as tools do servidor `orchestrator` sao atendidas dentro
da propria API, entao nao ha binario de MCP a publicar.

## Pre-requisitos

- **.NET 9 SDK** - `winget install Microsoft.DotNet.SDK.9` (build/dev)
- **Node 20+** - para buildar o frontend. O `.csproj` chama `npm run build`
  automaticamente quando `frontend/dist/` nao existe.
- **WebView2 Runtime** - pre-instalado no Windows 10 1809+/11. Em maquinas
  antigas: `winget install Microsoft.EdgeWebView2Runtime`

> Na maquina do usuario final, so o **WebView2 Runtime** e necessario. O
> backend e self-contained (traz o proprio .NET) e o launcher tambem pode ser
> publicado self-contained.

## Como rodar em dev

```powershell
# Da raiz do repo
dotnet run --project src/desktop/PeopleBudget.Orchestrator.Desktop.csproj
```

Ele:
1. Rebuilda o frontend (`npm run build`) automaticamente quando os fontes do
   front mudam (incremental por Inputs/Outputs) e copia o `dist/` para
   `frontend/wwwroot/`
2. Publica os sidecars self-contained, todos incrementais (so quando o backend
   muda): API em `backend/build/`, worker em `backend/worker/` e ma-hooks
   (Native AOT) em `hooks/`
3. Builda o launcher Desktop
4. Sobe API e worker e abre a janela com o Portal

> O primeiro build e mais lento (publica o runtime .NET junto do backend).
> Builds seguintes reaproveitam o sidecar/front se nada mudou.
>
> A copia do front para `frontend/wwwroot/` e feita em target (glob resolvido
> em tempo de execucao), NAO via `<None>` — assim o cache de avaliacao do
> build-server do .NET nunca deixa arquivo de fora do pacote. Em caso de
> duvida sobre frescor, use `--disable-build-servers` no publish.

## Como gerar o exe distribuivel

```powershell
# Launcher self-contained single-file + sidecar e frontend nas pastas ao lado:
dotnet publish src/desktop/PeopleBudget.Orchestrator.Desktop.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o src/desktop/publish

# Resultado em src/desktop/publish/:
#   PeopleBudget.Orchestrator.Desktop.exe
#   backend/build/...
#   frontend/wwwroot/...
# Distribuir = copiar a pasta src/desktop/publish inteira.
```

RID de referencia: **win-x64** (o sidecar e publicado pro mesmo RID do
launcher). Pra instalador, usar [Inno Setup](https://jrsoftware.org/isinfo.php)
ou [WiX Toolset](https://wixtoolset.org/) empacotando a pasta inteira.

## Estrutura do projeto

```
src/desktop/
+-- PeopleBudget.Orchestrator.Desktop.csproj  <- launcher + targets de empacotamento
+-- Program.cs              <- entry point: Job Object + sobe o backend sidecar
+-- App.xaml + App.xaml.cs  <- bootstrap WPF
+-- MainWindow.xaml         <- splash + WebView2 fullscreen
+-- MainWindow.xaml.cs      <- probe /health -> navigate; Closing mata o sidecar
+-- BaseRuntimePreflight.cs <- gate de .NET 9 SDK / Node no splash (Fase 0 do preflight)
+-- WebView2Runtime.cs      <- deteccao/instalacao per-user do WebView2 Runtime
+-- AssemblyInfo.cs         <- ThemeInfo do WPF
+-- README.md
```

## Como o backend serve o frontend

O `Program.cs` da API (em `src/backend/PeopleBudget.Orchestrator.API/`) ja
detecta a env var `PEOPLEBUDGET_BUNDLED=true` e, quando setada, serve o
`PEOPLEBUDGET_WWWROOT` como static files:

```csharp
if (Environment.GetEnvironmentVariable("PEOPLEBUDGET_BUNDLED") == "true")
{
  var wwwroot = Environment.GetEnvironmentVariable("PEOPLEBUDGET_WWWROOT")
                ?? Path.Combine(AppContext.BaseDirectory, "wwwroot");
  var fileProvider = new PhysicalFileProvider(wwwroot);
  app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
  app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
  app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = fileProvider });
}
```

Isso ja esta implementado no backend.
