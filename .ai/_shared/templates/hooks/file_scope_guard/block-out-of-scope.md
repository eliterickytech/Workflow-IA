<!--
  Template de mensagem do hook 'file_scope_guard' (chave: block-out-of-scope).
  Bloqueio de edit fora do escopo da ISSUE.
  Variaveis: {{FILE_PATH}}, {{ISSUE}}, {{OUT_DIR}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[file_scope_guard] Bloqueado: '{{FILE_PATH}}' nao esta no escopo da ISSUE {{ISSUE}}.
Arquivos permitidos sao apenas os citados em {{OUT_DIR}}/{{ISSUE}}/`tecnico.md` (path com >= 2 segmentos, ex.: src/app/x.ts).
Para incluir este arquivo, atualize a documentacao do workflow primeiro.
