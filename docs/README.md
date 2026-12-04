# Documentacao do HR Workflow AI

Revisao: 30/10/2026. Os manuais descrevem o codigo deste checkout. Cadastros de agentes, habilidades, templates e fontes de conhecimento tem como fonte o banco; a Sincronizacao do Ambiente materializa suas projecoes locais.

| Publico | Entrada | Conteudo |
| --- | --- | --- |
| Operador | [Guia passo a passo em HTML](manual/index.html) | 35 modulos e jornadas, campos, imagens, passos, verificacoes e diagnostico. |
| Desenvolvimento | [Documentacao tecnica em HTML](documentacao-tecnica/index.html) | Arquitetura, processos, projetos, componentes e backend classe a classe. |
| Arquitetura e fluxos | [Arquitetura, orquestrador e fluxo dos agentes](manual/11-agentes.html#arquitetura) | Componentes, caminho da atividade pelo Portal (MAF) e pelo harness, gate de entrega e encadeamento dos agentes, com diagramas. |
| Integracao | [Catalogo de endpoints em HTML](documentacao-tecnica/endpoints.html) | Rotas declaradas nos controllers e respectivas fontes. |
| Skills, agentes e tools | [Guia de skills, agentes e tools](documentacao-tecnica/guia-skills-agentes-tools.html) | Como chamar cada skill e cada agente, no Portal e no harness, e como a skill chama as tools do gateway, com exemplos. |
| Estudo assistido | [Guias NotebookLM](notebooklm/01-visao-geral-e-arquitetura.md) | Roteiro de leitura por tema, com referencias aos manuais. |
| Produto HR PeopleBudget | [Dicionario do banco](peoplebudget/database/README.md) | Entidades, campos, indices declarados e enumeradores. |

## Manutencao

Ao adicionar tela, ajuste o manual e confira a rota em `src/frontend/src/App.tsx`. Ao alterar fluxo ou contrato, ajuste a documentacao tecnica e execute `dotnet run --project src/scripts-utils/documentation-audit` para regenerar catalogos auditados. Confira o diff gerado antes de publicar: sintaxe identifica declaracoes, sem provar comportamento em execucao.

Os dois guias principais sao HTML, abrem diretamente no navegador e sao exibidos pela Ajuda do Portal. O plugin `src/frontend/build/documentation.ts` serve os mesmos arquivos em desenvolvimento e os copia para `dist/manuals` no build. Busca, fontes, diagramas e capturas sao locais. Os antigos arquivos Markdown dos dois manuais apenas encaminham ao HTML.

O conteudo editorial dos modulos e processos fica em `src/scripts-utils/documentation-audit/html/modules.mjs` e `technical-content.mjs`. Atualize essas fontes antes de regenerar; evite editar uma ficha gerada isoladamente. As imagens dos guias foram capturadas no Portal autenticado e ficam em `docs/manual/assets/capturas/atuais`. O manifesto `figures.json`, junto ao gerador, registra modulo, passo, rota, data, dimensoes e hash SHA-256 de cada captura. Nao grave senha, token ou estado de autenticacao para regenerar a documentacao.

Para atualizar o inventario, gerar os guias e conferir links e cobertura, execute na raiz, nesta ordem:

```powershell
dotnet run --project src/scripts-utils/documentation-audit -- --backend-inventory
node src/scripts-utils/documentation-audit/html/generate.mjs
node src/scripts-utils/documentation-audit/html/validate.mjs
```

O inventario sintatico inclui interfaces, records, enums, tipos internos e classes aninhadas. Assinaturas, condicoes e chamadas explicam a estrutura implementada; nao comprovam execucao de todos os ramos. O relatorio de cobertura acompanha o HTML em `docs/documentacao-tecnica/coverage.json`.

Depois de atualizar os documentos, reindexe cada projeto cadastrado separadamente. Material funcional e banco do produto pertencem a `hr-peoplebudget`. Por decisao do operador, o acervo `workflowai` fica fora desta rodada, sem criar um projeto novo. Confirme fontes retornadas, cobertura, vetores e caminho de busca antes de considerar a atualizacao concluida.

O slug precisa existir no cadastro de Projetos e ter fontes vinculadas. Uma pasta chamada `data/workflowai` nao cria esse projeto no banco. Sem correspondencia cadastrada, o acervo permanece isolado ate sua classificacao.

## Evidencias e limites

Catalogos gerados mostram o estado dos checkouts locais, incluindo alteracoes ainda sem commit. Indice declarado em codigo nao comprova indice aplicado no cliente. Rota declarada nao comprova autorizacao ou criterio de aceite. Percentual de ganho exige medicao comparavel de antes e depois.

Arquivos extraidos da TDN preservam o texto original e seus metadados. Nova extracao deve consultar as duas raizes cadastradas, manter anexos locais e validar completude antes de substituir a versao pesquisavel.
