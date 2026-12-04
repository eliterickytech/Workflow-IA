<!--
  Template de mensagem do hook 'no_inline_comments' (chave: block-inline-comment).
  Bloqueia comentario inline (// ou /* */) em codigo C#. So /// (XML doc) e permitido.
  Variaveis: {{FILE_PATH}}, {{COUNT}}, {{LINES}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe (NoInlineCommentRule).
-->
[no_inline_comments] '{{FILE_PATH}}': o trecho escrito tem {{COUNT}} comentario(s) inline (linha(s) do trecho: {{LINES}}).
Convencao do projeto: nenhum comentario inline. So `///` (XML doc) e permitido.
Remova os `//` e `/* */` — se o codigo precisa de explicacao, documente o membro com `///` ou reescreva para ficar auto-explicativo.
