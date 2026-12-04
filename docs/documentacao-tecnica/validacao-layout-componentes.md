# Compatibilidade do layout com os controles compartilhados

## Causa identificada

Depois da adocao dos controles PO em React, `po-theme.css` aplicava borda,
padding e altura minima de input independente tambem aos inputs internos das
buscas compostas. As caixas antigas tinham 32-38px e os inputs passaram a
exigir 44px. Nas buscas com lupa absoluta, o padding global substituia o
espaco reservado ao icone. Isso explica a borda dupla e o texto sobreposto
do exemplo da pagina de atividades.

## Varredura e correcoes

| Area | Ajuste compartilhado |
| --- | --- |
| Cabecalho e menu lateral | Uma borda por busca; input interno sem padding, borda ou altura minima independente; foco na caixa completa. |
| Atividades, agentes, usuarios, tools, MCP, provedores LLM, scripts de banco, auditoria, handoffs e pastas/documentos de conhecimento | Mesma correcao nas buscas `crud-search`; filtros podem quebrar linha e ocupar toda a largura em telas estreitas. |
| Templates, equipes e workflows | Espaco reservado a lupa antes do texto nos campos de busca. |
| Formularios e modais | Combo com `form-input` ocupa a largura do campo; colunas podem encolher e viram uma coluna em telas estreitas. |
| Selecao multipla e listas com `size` | Sem reserva lateral de espaco para um botao de pesquisa inexistente. |
| Titulos, barras de acoes e filtros do painel Jira | Quebra de linha e largura minima ajustadas para nao invadir os controles vizinhos. |
| Auditoria e eficiencia MongoDB | Painel lateral acima do cabecalho fixo, preservando o bloqueio do fundo. |
| Cabecalho em telas pequenas | Marca compacta ate 480px para manter os controles do cabecalho acessiveis. |

As regras usam os tokens de cor e densidade existentes, incluindo tema escuro.
Nao foram alterados dados, fluxos de execucao ou configuracoes pessoais.

## Validacao e limites

- Revisao dos usos e das regras CSS nos componentes e paginas do frontend.
- Suite automatizada do frontend e build de producao executados na entrega.
- Os testes de componentes usam jsdom e nao comprovam ausencia de sobreposicao
  em pixels. Uma tentativa de verificar a cascata nesse ambiente foi descartada
  porque seu parser nao suporta integralmente os estilos usados pelo Portal.
- A validacao visual automatizada ficou pendente: nao havia backend IAB e a
  ferramenta de computador encerrou a inspecao por nao conseguir confirmar a
  URL do navegador. Nenhuma nova acao de interface foi feita apos esse bloqueio.
- Conferencia visual recomendada: atividades, templates, equipes, formulario de
  cadastro e painel de auditoria, em 1440px, 1024px e 390px, nos dois temas.
