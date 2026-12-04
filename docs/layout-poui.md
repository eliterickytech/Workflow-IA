# Componentes e tipografia do PO UI no Portal

A base oficial `@po-ui/style` e a biblioteca compartilhada de componentes React
estao descritas em [Base PO Style](po-style.md), com exemplos de uso e novas evidencias.

O Portal continua em React. A estrutura do PeopleBudget (cabecalho, menu lateral,
conteudo e acoes) e a linguagem visual do PO UI orientam os componentes existentes.
Os componentes Angular do PO UI nao foram instalados no Portal.
Os componentes React equivalentes estao em `src/frontend/src/components/po/`.
O [inventario de cobertura](assets/layout-poui/component-coverage.json) registra
os componentes incorporados em 87 arquivos do sistema, incluindo 42 tabelas,
57 seletores e 44 breadcrumbs. Sao ocorrencias no codigo, nao contagens de
elementos renderizados ao mesmo tempo.

## Implementacao

- [poui.css](../src/frontend/src/styles/poui.css) centraliza a camada visual:
  superficies, temas claro e escuro, navegacao, breadcrumb, paineis, indicadores,
  botoes, grupos de acoes, campos nativos, tabelas e badges.
- [po-components.css](../src/frontend/src/styles/po-components.css) aplica a
  tipografia e a aparencia dos componentes interativos.
- [Controls.tsx](../src/frontend/src/components/po/Controls.tsx) implementa botoes,
  campos, seletores com pesquisa, badges, breadcrumbs, grupos, abas e datas.
- [Table.tsx](../src/frontend/src/components/po/Table.tsx) implementa ordenacao,
  filtro de linhas, gerenciamento de colunas e densidade das tabelas.
- [Dialog.tsx](../src/frontend/src/components/po/Dialog.tsx) implementa foco
  contido, Escape e devolucao do foco nos modais e paineis laterais.
- [Actions.tsx](../src/frontend/src/components/po/Actions.tsx) preserva as acoes
  das linhas e as apresenta em menu no celular.
- [Widgets.tsx](../src/frontend/src/components/widgets/Widgets.tsx) concentra
  `KpiCard` e `StatCard`, ambos com icone obrigatorio. Os indicadores que contem
  graficos usam a mesma estrutura. O Painel Jira tambem usa `KpiCard`.
- Auditoria, comparacao de conhecimento, eficiencia MongoDB e detalhes de execucao
  recebem icones nos seus indicadores especificos.
- [useTweaks.ts](../src/frontend/src/hooks/useTweaks.ts) preserva a preferencia de
  tema e cor no armazenamento local. Os gradientes dos quatro presets foram
  escurecidos para melhorar a leitura dos textos brancos.
- [AppShell.tsx](../src/frontend/src/components/layout/AppShell.tsx) inicia com
  menu recolhido em telas pequenas. No celular, o menu abre sobre o conteudo,
  possui fundo clicavel para fechar e fecha ao selecionar uma pagina.

Azul/ciano identifica a aplicacao; verde, ambar e vermelho representam estados;
violeta destaca indicadores de automacao. A cor sempre acompanha texto e icone.
Os graficos existentes foram preservados. Roboto Regular, Light e Bold sao
carregadas localmente, com licenca Apache-2.0 junto dos arquivos. A escala do
PO UI usa corpo 14/24 px, texto pequeno 12/16 px, texto grande 16/24 px,
subtitulo 24/32 px, titulo leve 34/48 px e display 50/64 px. Identificadores e
editores de codigo preservam a fonte monoespacada.

## Correspondencia com o PO UI

| Referencia | Aplicacao no Portal |
| --- | --- |
| Header e menu | Pesquisa no menu; busca global encaminha para Atividades; atalho /; dropdowns fecham com Escape ou clique fora |
| Breadcrumb | Semantica de navegacao, pagina atual e link dos ancestrais conhecidos |
| Container | Paineis e cartoes com superficie, borda e espacamento |
| Badge | Situacao com texto, icone e cor; limite de contador com valor completo; suporte a remocao |
| Button e button group | Estados desabilitado e carregando, nomes acessiveis e navegacao por setas |
| Tabs | Selecao acessivel e navegacao por setas, Home e End |
| Checkbox e checkbox group | Campos nativos com cor, foco e estados preservados |
| Combo | Pesquisa sem diferenca de acento, opcoes agrupadas/desabilitadas, teclado, Escape e selecao no controle original |
| Datepicker e range | Selecao nativa, limites entre inicio/fim, atalhos de 7/30 dias e limpeza no Painel |
| Grid/table | Ordenacao numerica, textual e de datas; filtro de linhas; colunas visiveis; linhas alternadas e densidade |
| Modal | Nome acessivel, foco contido, Escape, botao de fechar e devolucao de foco |
| Menu de acoes | Acoes existentes preservadas; menu compacto no celular |
| Notification | Notificacoes e confirmacoes existentes usam os mesmos botoes, tipografia e temas |

As tabelas ordenam e filtram as linhas recebidas na pagina atual. Os filtros e
a paginacao do servidor continuam nas telas; nao se transforma uma pagina em
uma falsa consulta do conjunto completo. Tabelas com cabecalhos agrupados,
celulas mescladas ou linhas de detalhes preservam essa estrutura sem aplicar
uma ordenacao que separaria o detalhe do registro.

A busca dos seletores atua sobre as opcoes que a tela ja carregou. Requisicoes,
valores, validacoes, referencias e eventos existentes foram preservados. Nao se
adiciona uma busca remota sem contrato de API. Recursos exclusivos de Angular ou
sem correspondente no Portal nao foram introduzidos como funcionalidades novas.

`po-context-menu` e navegacao lateral contextual. Nao foi introduzido um segundo
menu lateral. `po-grid` e uma grade de dados; o layout responsivo usa CSS Grid.
Os icones continuam usando a biblioteca Font Awesome ja presente no Portal.

## Validacao

Na pasta `src/frontend`, executar `npm run build`, `npm run test` e `npm run lint`.
A validacao visual usa respostas locais simuladas, sem chamar a API do
orquestrador: Painel e Atividades nos dois temas, fonte Roboto carregada, ordenacao,
filtro de tabela, pesquisa de opcoes, Escape em modal, persistencia do tema e menu
mobile em viewport de 390 pixels. A suite inclui nove testes de interacao dos
componentes. Dados de demonstracao nao comprovam integracao
com backend ou com Jira.

Capturas com dados de demonstracao:

- [Painel claro](assets/layout-poui/dashboard-light.png)
- [Painel escuro](assets/layout-poui/dashboard-dark.png)
- [Atividades claro](assets/layout-poui/activities-light.png)
- [Atividades escuro](assets/layout-poui/activities-dark.png)
- [Celular](assets/layout-poui/mobile-light.png)
- [Controles da tabela](assets/layout-poui/table-controls.png)
- [Pesquisa do combo](assets/layout-poui/combo-search.png)
- [Modal de atividade](assets/layout-poui/activity-modal.png)
- [Acoes no celular](assets/layout-poui/mobile-actions.png)

## Referencias

- [Documentacao PO UI](https://po-ui.io/documentation)
- [Icones PO UI](https://po-ui.io/icons)
- [Codigo oficial dos componentes](https://github.com/po-ui/po-angular/tree/master/projects/ui/src/lib/components)
- [Tipografia oficial](https://github.com/po-ui/po-style/blob/master/src/css/commons/po-font/po-font.css)
- [Tema e fontes oficiais](https://github.com/po-ui/po-style/blob/master/src/css/themes/po-theme-default.css)
- PeopleBudget local: `src/app/app.component.html` e `src/styles/reset/` no
  repositorio `hr-peoplebudget-ui`.
