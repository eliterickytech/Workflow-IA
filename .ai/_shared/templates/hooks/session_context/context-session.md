<!--
  Template de mensagem do hook 'session_context' (chave: context-session).
  Contexto de bootstrap da sessao, resolvido do banco em GET /api/users/me/session-context.
  Variaveis: {{CONTEXT}}
  A familia 'templates' e DbToFile: edite no Portal (Modelos de Prompt), nao so neste arquivo.
  Este comentario e removido antes do uso.
-->
CONTEXTO DA SESSAO - resolvido do banco, nao de lista fixa:
{{CONTEXT}}
Este bloco e a verdade da sessao: o projeto e o da linha "Projeto ativo" e a conta e individual
por projeto, entao NAO pergunte projeto nem modo de trabalho. Ofereca apenas os workflows listados
acima, sem assumir padrao. Se o AGENTS.md ou o PROJECT.md aparecer como DESATUALIZADO ou AUSENTE,
avise e peca a Sincronizacao do Ambiente no Portal antes de seguir. O que e do projeto ativo
(subprojetos, workflows, agentes, MCP) esta em .ai/<slug>/PROJECT.md, com o slug da linha
"Projeto ativo".
