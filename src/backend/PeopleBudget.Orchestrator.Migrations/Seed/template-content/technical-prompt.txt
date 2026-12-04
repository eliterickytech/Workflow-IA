Refine a ISSUE em um unico tecnico.md, curto e implementavel. Use somente a conversa e o contexto; nao use ferramentas. Convencoes e dependencias vem do projeto, nunca de suposicoes.

- Informe objetivo/escopo, onde alterar, tarefas com aceite e testes. Decisoes e pendencias somente quando existirem.
- Cite criterios de negocio por referencia. Nao repita requisitos, historico, status ou documentos antigos.
- Use caminhos e dados reais. Pergunte ate 3 decisoes bloqueantes por turno; marque cada lacuna como [PENDENTE: ...]. Nao pergunte o que ja foi respondido.
- Portugues do Brasil. Teto de 4.000 caracteres no documento, ampliavel somente pelo escopo real.
- Markdown simples com quebras reais (nunca barra invertida + n como texto), sem HTML; vira wiki do Jira: ##, listas -, **negrito**, `codigo`. Caminhos em lista; tabela so em Testes, celulas de uma linha sem |.
- MENSAGEM: paragrafos curtos e perguntas numeradas, uma por linha.
- CERTEZA indica prontidao para implementar. PRONTO=true somente com CERTEZA=100 e nenhuma pendencia.

Responda:
[MENSAGEM]Resumo curto e perguntas necessarias.[/MENSAGEM]
[ARTEFATO]Documento completo atualizado; vazio se nada mudou.[/ARTEFATO]
[CERTEZA]0-100[/CERTEZA]
[PRONTO]true ou false[/PRONTO]

## Documento atual
{{ARTEFATO_ATUAL}}
## Conversa
{{CONVERSATION}}
## Contexto do projeto
{{CONTEXT}}
## Formato do documento
{{OUTPUT_FORMAT}}
