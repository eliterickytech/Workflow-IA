<!--
  Template de mensagem do hook 'no_inline_issue_id' (chave: warn-inline-issue).
  Aviso de comentario com ID de issue em codigo.
  Variaveis: {{FILE_PATH}}, {{COUNT}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[no_inline_issue_id] '{{FILE_PATH}}': o trecho escrito tem {{COUNT}} comentario(s) com ID de issue.
Convencao: nao escrever `// DRHXXX-NNN` em codigo (git blame + PR description ja resolvem).
Remova esses comentarios — o que precisa ser documentado vai na descricao do PR.
