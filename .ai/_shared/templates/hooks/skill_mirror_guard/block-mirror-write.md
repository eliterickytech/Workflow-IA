<!--
  Template de mensagem do hook 'skill_mirror_guard' (chave: block-mirror-write).
  Bloqueio de escrita de SKILL.md em pasta materializada de harness.
  Variaveis: {{FILE_PATH}}, {{MIRROR}}, {{SKILL}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[skill_mirror_guard] '{{FILE_PATH}}' esta em '{{MIRROR}}', que e pasta MATERIALIZADA.
Skill se edita em um lugar so: .ai/<slug>/skills/{{SKILL}}/SKILL.md (e o cadastro no Portal).
O que voce escrever aqui se perde no proximo sync de ambiente — e se a copia for
commitada, um merge futuro devolve a versao velha por cima do canon.
