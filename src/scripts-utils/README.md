# scripts-utils

Tres utilitarios de linha de comando: dois sobem e derrubam o ambiente local do orquestrador e
o terceiro extrai paginas do TDN para Markdown. Os tres estao na solution (start e close desde a
RIC-275, o extrator desde a RIC-276): o `dotnet build PeopleBudget.Orchestrator.sln` e o CI passam a compila-los, e uma
quebra aqui aparece no build em vez de aparecer na maquina de alguem.

start-workflow-ai e close-workflow-ai sao Windows (`win-x64`): sobem cada servico numa janela de
console propria via `cmd`.

## start-workflow-ai

Reinicia o ambiente a partir do codigo atual, nesta ordem:

1. Atualiza a si mesmo, se o fonte mudou.
2. Derruba os servicos selecionados que estiverem de pe: primeiro as janelas que ele mesmo abriu
   na subida anterior (registradas em `~/.peoplebudget/start-workflow-ai/windows.txt`), depois,
   para o que veio de outro lugar, quem escuta nas portas e o Worker pelo nome. Nada fica de pe
   por "ja estava no ar": um servico antigo preservado e codigo velho testado sem ninguem saber.
   Derrubar o Worker interrompe a execucao que ele estiver processando.
3. Publica o `ma-hooks.dll` em `.ai/hooks/bin/` (os guardrails que os quatro harnesses chamam
   como `dotnet ma-hooks.dll <evento>`, e a ponte MCP `ma-hooks mcp-proxy`). Se falhar, avisa que
   nao ha binario publicado.
4. Sobe os servicos, cada um na sua janela:

| Chave | Servico | Porta |
|---|---|---|
| `api` | PeopleBudget.Orchestrator.API (inclui o gateway MCP em `/mcp`) | 6678 |
| `rag` | PeopleBudget.Orchestrator.RAG.Api | 6679 |
| `front` | Portal Admin (vite) | 5173 |
| `worker` | PeopleBudget.Orchestrator.Worker (consome a fila de execucoes) | sem porta |

5. Com a API no ar, roda `dotnet ma-hooks.dll sync-workspace` para os guardrails saberem onde
   esta o subprojeto padrao nesta maquina.

A resposta "Sim" a pergunta do harness roda este utilitario sempre, mesmo com a API
respondendo, e so depois o `ma-hooks harness on`, que grava a resposta e le o contexto da API
nova.

Uso:

```powershell
start-workflow-ai.exe                 # reinicia tudo
start-workflow-ai.exe api rag         # reinicia so os servicos citados
start-workflow-ai.exe --no-publish    # reinicia sem republicar o ma-hooks
```

O codigo de parada e o do close-workflow-ai, compilado no start por link (`Stop/` no csproj).

## close-workflow-ai

Encerra os processos que escutam nas portas do ambiente (padrao: 5173, 6678, 6679) e varre
os processos sem porta (Worker, ma-hooks).

```powershell
close-workflow-ai.exe                 # portas padrao
close-workflow-ai.exe 6678            # so a porta citada
close-workflow-ai.exe --no-sweep      # sem a varredura de processos sem porta
```

## tdn-extractor

Extrai recursivamente paginas e anexos do TDN (Confluence) e grava `.md` no padrao v2, para a
skill `tdn-business-rules-extractor`. Substituiu os scripts Python da skill na RIC-276. Roda
por `dotnet run` (framework-dependent, qualquer sistema) e nao precisa ser publicado.

```powershell
dotnet run --project src/scripts-utils/tdn-extractor -- --page-id 745751561 --output .ai/<slug>/stack/business-rules
dotnet run --project src/scripts-utils/tdn-extractor -- --help
```

Cookie de sessao, User-Agent e demais flags: `.ai/<slug>/skills/tdn-business-rules-extractor/SKILL.md`.

## Publicar (start e close)

```powershell
dotnet publish -c Release -o bin\publish   # dentro da pasta de cada utilitario
```

Sai um binario unico autocontido: nao exige .NET instalado para rodar o utilitario em si
(os servicos que ele sobe exigem).
