# Conectores MCP nativos no MAF

## Objetivo

Executar as ferramentas locais em C# no multiagentes, compartilhando a implementacao entre o MAF e o gateway MCP dos harnesses. Remover a inicializacao de servidores MCP por npx, Node, uvx, Python ou outros processos auxiliares. As credenciais continuam individuais e lidas do banco.

## Checklist de implementacao

- [x] Inventariar o catalogo e os caminhos de execucao MAF e harness.
- [x] Criar branch isolada `ricardo-perdigao-mcp-nativo`.
- [x] Separar os conjuntos nativos por conector e testar isolamento no MAF e gateway.
- [x] Implementar Azure DevOps em C#, incluindo consulta de repositorio e criacao de PR.
- [x] Substituir os conectores locais de diagramas, navegador e conversao de documentos.
- [x] Impedir inicializacao de processos externos para transporte MCP.
- [x] Atualizar seeds e migration idempotente, preservando IDs, tokens pessoais e ativacao.
- [x] Atualizar cadastro e documentacao para refletir os transportes suportados.
- [x] Testar paridade entre MAF e harness, isolamento, autenticacao e erros.
- [x] Executar build e testes pertinentes.

## Inventario confirmado

O banco possui Azure DevOps (40 ferramentas), Draw.io (8), Playwright (25) e MarkItDown (1) executados por processos locais. SonarQube esta desativado, sem ferramentas, mas tambem possui comando npx. Jira, bancos, checklists e workflow ja possuem implementacoes C# em processo.

Figma, Microsoft Learn, Datadog, Linear, Notion e Postman usam MCP HTTP hospedado pelo fornecedor. O operador confirmou que TODOS devem ser implementados em C# e expostos pelo HTTP da propria API, inclusive estes. Nao manter fallback para o servidor MCP do fornecedor.

## Registro de andamento

- Criado roteamento por conector no host nativo, no provider MAF, no gateway HTTP e na descoberta de ferramentas.
- Criados conjuntos C# para Azure DevOps, Datadog, Linear, Notion, Postman, Figma, Microsoft Learn, SonarQube, diagramas e conversao de documentos. A existencia de codigo nao representa homologacao: endpoints, contratos e credenciais ainda precisam dos testes abaixo.
- O transporte registrado na injecao de dependencias passa a resolver somente implementacoes em processo. Configuracao externa antiga retorna necessidade de migration; nao inicia processo nem conecta a outro servidor MCP.
- Conversao usa bibliotecas .NET gerenciadas (AngleSharp e PdfPig) e leitura Open XML pelo ZIP/XML da plataforma, sem Python.
- Implementada M104 (`1.103.0`) com o mesmo catalogo compilado usado no runtime. Preserva IDs CSUUID, ferramentas desligadas e referencias pessoais; conectores sem implementacao reconhecida ficam desativados. Retoma uma execucao interrompida entre atualizar o servidor e reconciliar o catalogo de tools.
- O seed inicial tambem aponta para /mcp. Cadastros novos aceitam somente implementacoes publicadas pela API. Validar catalogo nao acessa o fornecedor nem comprova sua credencial.
- Removidos McpClientPool, OfficialMcpTransportClient e exportacao de CA para processos Node. O SDK MCP C# permanece no gateway HTTP e na ponte do harness.
- Navegacao, snapshot, preenchimento, clique, screenshot e isolamento de abas exercitados com Chromium Headless Shell instalado, chamado diretamente por C#/CDP.
- A suite automatizada nao cria PR, issue, monitor ou documento real em contas de fornecedores.

## Diferencas que precisam ficar explicitas

- Figma REST fornece arvore de nos, imagens, variaveis e dev_resources. Os snippets privados produzidos pelo MCP Code Connect do fornecedor nao podem ser apresentados como se viessem dessa API. A ferramenta informa a origem dos dados na descricao.
- Conversao nativa aceita PDF com camada de texto, DOCX, PPTX, XLSX, HTML e texto. OCR e formatos legados binarios exigem capacidade adicional; nunca declarar conversao bem-sucedida sem extrair conteudo.
- Mermaid nativo converte flowchart/graph; para outros tipos a ferramenta exige XML Draw.io e informa o limite antes de criar documento.
- Autenticacao REST pode exigir credencial diferente do token usado no MCP remoto. Datadog aceita OAuth Bearer da API ou JSON cifrado contendo apiKey/applicationKey/site; nao compartilhar chaves entre usuarios.

## Arquitetura final

- Portal/Worker MAF -> NativeMcpAIFunction -> INativeMcpToolHost -> conjunto C# -> API REST do fornecedor ou biblioteca .NET.
- Harness -> ponte ma-hooks -> HTTP /mcp da API .NET -> mesmo INativeMcpToolHost -> mesmo conjunto C#.
- Nao ha loopback HTTP para a propria API durante a invocacao MAF, processo MCP auxiliar ou fallback para MCP do fornecedor.
- O catalogo usa `{ORCHESTRATOR_NATIVE}:<conector>` para selecionar a implementacao. O marcador sem sufixo continua para as ferramentas proprias existentes.

## Ativacao apos publicacao

1. Aplicar M104 no banco do ambiente, depois de revisar o deploy.
2. Reiniciar API/Worker com os assemblies novos e executar Sincronizacao do Ambiente no Portal. O harness continua consumindo apenas /mcp.
3. Conferir credenciais individuais: Azure DevOps usa PAT e configuracao de organizacao/projeto do Portal; Figma usa PAT/OAuth; Postman usa API key; Linear/Notion usam tokens de API.
4. Para Datadog, cadastrar OAuth aceito pela API ou JSON pessoal com `apiKey`, `applicationKey` e `site`. O banco cifra o valor inteiro. Token exclusivo do antigo MCP remoto pode precisar ser substituido.
5. Se necessario, configurar `NATIVE_BROWSER_EXECUTABLE` nas opcoes do conector no Portal, apontando para Chrome/Edge/Chromium/Headless Shell instalado no executor. Nao e variavel da maquina nem credencial. Nesta maquina Chrome/Edge encerraram com exit code 0; o teste integrado passou com Headless Shell.
6. Homologar os fluxos de cada equipe com suas proprias contas. Catalogo e HTTP simulado nao substituem essa homologacao.

## Limites adicionais de compatibilidade

- `browser_run_code_unsafe` fica desativado: dependia do runtime Node/Playwright. `browser_evaluate` executa somente Javascript da pagina. Upload/drop nativo aceita input de arquivo, nao qualquer implementacao HTML5 de drag-and-drop.
- Diagramas retornam XML `.drawio`, sem abrir um editor externo. O documento e isolado por usuario/projeto e permanece em memoria ate reinicio da API.
- Ferramentas analiticas Datadog retornam dados REST para analise do agente MAF; nao reutilizam relatorios proprietarios gerados pelo MCP do fornecedor.
- Busca de exemplos Microsoft Learn retorna referencias de documentacao para leitura; Figma retorna dados REST reais, conforme os limites acima.
- Busca Postman pesquisa por nome nas collections, workspaces e environments acessiveis pela API key pessoal; nao equivale a busca global na rede publica do fornecedor.

## Validacao executada

- Build da solucao .NET: zero erros. Build frontend e ESLint dos arquivos alterados: aprovados.
- 273 testes de infraestrutura/MCP/Datadog, incluindo navegador real via CDP e migration com MongoDB efemero: aprovados.
- 85 testes da aplicacao/MCP, 105 testes MAF/MCP, 23 testes de integracao da API e um teste frontend de cadastro: aprovados. Total: 487 verificacoes automatizadas, sem testes ignorados nas execucoes finais.
- Rodada final focada apos a propagacao explicita de usuario/projeto em jobs: 350 testes aprovados, incluindo chamada Datadog pelo pipeline MCPClient sem sessao HTTP ou CLI. A identidade e o projeto chegam ao conector e o contexto e restaurado ao terminar.
- Migration exercitada duas vezes e com interrupcao simulada entre servidor e catalogo: IDs CSUUID, tokens cifrados e quantidade de registros preservados.
- HTTP dos fornecedores simulado nos testes de contratos, incluindo PR com descricao integral, erro sem repeticao de escrita, isolamento por conector e contagem/paginacao RUM. Nenhum PR real foi criado.
- Os testes da API usam host e banco efemeros; nao aplicam M104 no ambiente do operador. M104 aplicada no workflow-ai em 26/11/2026, com backup verificado. IDs e estados de ativacao dos 14 servidores conferidos; historico com uma aplicacao. Reinicio com codigo novo e homologacao com credenciais dos fornecedores continuam pendentes.
- Perfis temporarios de diagnostico do navegador permaneceram em logs/: a limpeza foi rejeitada pela politica automatica. Nao fazem parte do versionamento.

## Evidencias e limites

- O erro do Sabino acontece na inicializacao do conector externo Azure DevOps. O catalogo usa `npx -y @azure-devops/mcp` sem versao fixa.
- O MAF ja utiliza `NativeMcpAIFunction` para ferramentas proprias; o gateway utiliza `INativeMcpToolHost`.
- As implementacoes novas devem anunciar somente operacoes que realmente executam. Nao substituir uma ferramenta funcional por um stub ou sucesso simulado.
- Esta alteracao nao modifica as CLIs dos provedores LLM nem elimina a necessidade de um navegador instalado para automacao de navegador.
- Nao aplicar migration, reiniciar servicos ou publicar alteracoes antes da validacao do codigo.

## Referencias

- [Ferramentas no Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/agents/tools/?pivots=programming-language-csharp)
- [Pull Requests REST 7.1](https://learn.microsoft.com/rest/api/azure/devops/git/pull-requests/create?view=azure-devops-rest-7.1)
- [SDK oficial MCP C#](https://github.com/modelcontextprotocol/csharp-sdk)

## Arquivos da entrega

- `docs/documentacao-tecnica/plano-mcp-nativo-maf.md`
- `src/backend/PeopleBudget.Orchestrator.API/Controllers/Catalog/McpServersController.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Mcp/HybridAgentToolProvider.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Commands/McpCatalog/McpServerCommandHandlers.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Interfaces/Mcp/IMcpTransportClient.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Mcp/NativeMcpConnector.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Mcp/NativeMcpServerContext.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Mcp/NativeMcpTool.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/Mcp/McpGatewayService.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/DependencyInjection.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Catalog/McpToolDiscovery.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Client/InProcessMcpTransportClient.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Client/MCPClient.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Client/MCPClientFactory.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Client/McpClientPool.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Client/OfficialMcpTransportClient.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Client/SystemCaBundle.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/AzureDevOpsNativeTools.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/BrowserNativeTools.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/DatadogNativeTools.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/DiagramNativeTools.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/MarkdownNativeTools.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/NativeBrowserStore.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/NativeConnectorCatalog.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/NativeConnectorServices.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/NativeFileAccess.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/PublicDocumentDownload.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/Connectors/ServiceApiNativeTools.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/NativeOrchestratorMcpToolHost.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/PeopleBudget.Orchestrator.Infrastructure.csproj`
- `src/backend/PeopleBudget.Orchestrator.Migrations/PeopleBudget.Orchestrator.Migrations.csproj`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Program.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Scripts/M104_NativeMafHttpConnectors.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/mcp_servers.json`
- `src/frontend/src/hooks/useMcpServers.ts`
- `src/frontend/src/pages/Mcp/McpServersPage.test.tsx`
- `src/frontend/src/pages/Mcp/McpServersPage.tsx`
- `tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Mcp/HybridAgentToolProviderTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/Mcp/McpGatewayServiceTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/JiraAndDevOpsToolSetTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/MCPClientFactoryTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/MCPClientTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/McpClientPoolEnvironmentTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/NativeConnectorMigrationTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/NativeConnectorsTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/NativeOrchestratorMcpToolHostTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/NativeToolHostOwnershipTests.cs`
- `tests/PeopleBudget.Orchestrator.IntegrationTests/Controllers/McpServersControllerTests.cs`
- `tests/PeopleBudget.Orchestrator.IntegrationTests/Mcp/McpServerCatalogSmokeTests.cs`
