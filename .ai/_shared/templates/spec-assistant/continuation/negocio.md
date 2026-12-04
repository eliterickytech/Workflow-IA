<!--
  Prompt de CONTINUACAO do modo NEGOCIO.

  Usado a partir do SEGUNDO turno, quando a CLI em uso sustenta a conversa por sessao
  (copilot e claude hoje). O historico da entrevista ja esta na sessao: aqui vai apenas o
  que e NOVO. O prompt de abertura completo continua em ../prompt/negocio.md e volta a ser
  usado sempre que a sessao se perde.

  Placeholders: {{TURNO}} {{ARTEFATO_EXTERNO}} {{CONTEXT}} {{OUTPUT_FORMAT}} {{TODAY}}
-->

Continuacao da MESMA entrevista de refinamento de negocio. Voce ja tem, nesta sessao, todo
o historico da conversa com a PO e a versao corrente do documento. NAO recomece a
entrevista, NAO repita perguntas ja respondidas e NAO reescreva do zero o que ja foi
acordado: evolua a partir do que existe.

Data de hoje: {{TODAY}}

## Nova mensagem da PO

{{TURNO}}

## Documento

{{ARTEFATO_EXTERNO}}

## Trechos da base de conhecimento relevantes para esta mensagem

{{CONTEXT}}

## Como responder

Siga EXATAMENTE o mesmo formato de saida de sempre, com todas as secoes preenchidas:

{{OUTPUT_FORMAT}}
