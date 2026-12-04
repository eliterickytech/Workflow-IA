# Harness, execucao, gates e auditoria

Revisao: 18/10/2026. Guia de leitura da implementacao atual.

A sessao pergunta se o operador deseja usar o harness. A resposta Nao desliga os hooks do harness, chamadas a API do orquestrador, registro de atividade e MCP do harness nesta sessao. Nao solicite ISSUE nem execute ma-hooks nesse modo.

Com Sim, o bootstrap orienta a subida dos servicos, token, sincronizacao e contexto do projeto. A sessao CLI assume uma atividade com workflow Harness, conduzida pela propria sessao. A atividade nao deve ser simultaneamente executada no servidor como se fosse outro workflow.

Pelo Portal, o operador seleciona a atividade e o workflow e inicia a execucao no servidor. O Worker registra etapas, transicoes e gates. Acompanhe a atividade ao vivo, abra o artefato e decida o gate. Pedido enviado, processo vivo ou etapa iniciada nao equivalem a conclusao.

A auditoria HTTP e de dominio registra operacoes com as informacoes disponiveis de usuario, projeto e atividade. Handoff apresenta entregas, tokens, custo informado e esperas. Telemetria ausente nao e zero. Consulte Harness, Executar uma atividade, Auditoria e Handoff nos manuais para os passos completos.

## Fontes principais

- [Manual do usuario](../manual/index.html)
- [Documentacao tecnica](../documentacao-tecnica/index.html)
- [Endpoints auditados](../documentacao-tecnica/catalogo-de-endpoints.md)
- [Dicionario do produto](../peoplebudget/database/README.md)

Os manuais concentram os procedimentos e contratos. Este guia nao deve introduzir regra diferente da fonte principal.
