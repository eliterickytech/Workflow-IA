<!--
  Template de mensagem do hook 'verify_with_git_diff' (chave: context-diff).
  Contexto com git diff --stat pos-subagente.
  Variaveis: {{ISSUE}}, {{REPO_NAME}}, {{DIFF}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
VERIFICACAO POS-SUBAGENTE [{{ISSUE}}] em {{REPO_NAME}}: o que o working tree mostra agora.
Compare com o que o subagente RELATOU. Se divergir, o relato esta errado.

```
{{DIFF}}
```
